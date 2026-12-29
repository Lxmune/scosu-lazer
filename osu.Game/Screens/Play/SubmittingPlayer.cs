// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JetBrains.Annotations;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Rooms;
using osu.Game.Online.Solo;
using osu.Game.Online.Spectator;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Rulesets.Replays.Types;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Screens.Play
{
    /// <summary>
    /// A player instance which supports submitting scores to an online store.
    /// </summary>
    public abstract partial class SubmittingPlayer : Player
    {
        /// <summary>
        /// The token to be used for the current submission. This is fetched via a request created by <see cref="CreateTokenRequest"/>.
        /// </summary>
        private long? token;

        [Resolved]
        private IAPIProvider api { get; set; }

        [Resolved]
        private SpectatorClient spectatorClient { get; set; }

        [Resolved]
        private SessionStatics statics { get; set; }

        [Resolved(canBeNull: true)]
        [CanBeNull]
        private UserStatisticsWatcher userStatisticsWatcher { get; set; }

        [Resolved(canBeNull: true)]
        [CanBeNull]
        private INotificationOverlay notifications { get; set; }

        [Resolved(canBeNull: true)]
        [CanBeNull]
        private ScoreSubmissionQueue submissionQueue { get; set; }

        private readonly Lock scoreSubmissionLock = new Lock();
        private TaskCompletionSource<MultiplayerScore> scoreSubmissionSource;

        protected Task<MultiplayerScore> PendingSubmission { get; private set; }

        protected SubmittingPlayer(PlayerConfiguration configuration = null)
            : base(configuration)
        {
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            if (DrawableRuleset == null)
            {
                // base load must have failed (e.g. due to an unknown mod); bail.
                return;
            }

            AddInternal(new PlayerTouchInputDetector());

            // We probably want to move this display to something more global.
            // Probably using the OSD somehow.
            AddInternal(new GameplayOffsetControl
            {
                Margin = new MarginPadding(20),
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
            });
        }

        protected override GameplayClockContainer CreateGameplayClockContainer(WorkingBeatmap beatmap, double gameplayStart) => new MasterGameplayClockContainer(beatmap, gameplayStart)
        {
            ShouldValidatePlaybackRate = true,
        };

        protected override void LoadAsyncComplete()
        {
            base.LoadAsyncComplete();
            handleTokenRetrieval();
        }

        private bool handleTokenRetrieval()
        {
            // Token request construction should happen post-load to allow derived classes to potentially prepare DI backings that are used to create the request.
            var tcs = new TaskCompletionSource<bool>();

            if (Mods.Value.Any(m => !m.UserPlayable))
            {
                handleTokenFailure(new InvalidOperationException("Non-user playable mod selected."));
                return false;
            }

            if (!api.IsLoggedIn || api.State.Value == APIState.Failing)
            {
                handleTokenFailure(new InvalidOperationException("Online functionality is not available."), displayNotification: api.State.Value == APIState.Failing);
                return false;
            }

            var req = CreateTokenRequest();

            if (req == null)
            {
                handleTokenFailure(new InvalidOperationException("Request could not be constructed."));
                return false;
            }

            req.Success += r =>
            {
                Logger.Log($"Score submission token retrieved ({r.ID})");
                token = r.ID;

                if (api.Endpoints.RanksByStableScore && r.StableScoreAttributes is StableScoreAttributes attributes)
                    Schedule(() => GameplayState.StableScore.Attributes = attributes);

                tcs.SetResult(true);
            };
            req.Failure += ex => handleTokenFailure(ex, displayNotification: true);

            api.Queue(req);

            // Generally a timeout would not happen here as APIAccess will timeout first.
            if (!tcs.Task.Wait(30000))
                req.TriggerFailure(new InvalidOperationException("Token retrieval timed out (request never run)"));

            return true;

            void handleTokenFailure(Exception exception, bool displayNotification = false)
            {
                tcs.SetResult(false);

                bool shouldExit = ShouldExitOnTokenRetrievalFailure(exception);

                if (displayNotification || shouldExit)
                {
                    LocalisableString whatWillHappen = shouldExit
                        ? NotificationsStrings.CannotStartPlay
                        : NotificationsStrings.ScoreWillNotBeSubmitted;

                    if (string.IsNullOrEmpty(exception.Message))
                        notifications?.Post(new ScoreSubmissionFailureNotification(whatWillHappen, NotificationsStrings.FailedToRetrieveScoreSubmissionToken));
                    else
                        notifications?.Post(new ScoreSubmissionFailureNotification(whatWillHappen, getUserFacingAPIError(exception)));
                }

                if (shouldExit)
                {
                    Schedule(() =>
                    {
                        ValidForResume = false;
                        this.Exit();
                    });
                }
            }
        }

        /// <summary>
        /// Called when a token could not be retrieved for submission.
        /// </summary>
        /// <param name="exception">The error causing the failure.</param>
        /// <returns>Whether gameplay should be immediately exited as a result. Returning false allows the gameplay session to continue. Defaults to true.</returns>
        protected virtual bool ShouldExitOnTokenRetrievalFailure(Exception exception) => true;

        public override bool AllowCriticalSettingsAdjustment
        {
            get
            {
                // General limitations to ensure players don't do anything too weird.
                // These match stable for now.

                // TODO: the blocking conditions should probably display a message.
                if (!IsBreakTime.Value && GameplayClockContainer.CurrentTime - GameplayClockContainer.GameplayStartTime > 10000)
                    return false;

                if (GameplayClockContainer.IsPaused.Value)
                    return false;

                return base.AllowCriticalSettingsAdjustment;
            }
        }

        protected override async Task PrepareScoreForResultsAsync(Score score)
        {
            await base.PrepareScoreForResultsAsync(score).ConfigureAwait(false);

            score.ScoreInfo.Date = DateTimeOffset.Now;

            var submission = submitScore(score);
            // Room and collection sessions consume the authoritative outcome before advancing.
            if (this is SoloPlayer && ScoreReady == null && api.Endpoints.RanksByStableScore &&
                !await SoloSubmission.WaitForResponse(submission).ConfigureAwait(false))
            {
                PendingSubmission = submission;
                spectatorClient.EndPlaying(token, GameplayState);
                return;
            }

            var response = await submission.ConfigureAwait(false);
            if (response != null)
                SoloSubmission.Apply(score.ScoreInfo, response, api.Endpoints.RanksByStableScore);

            spectatorClient.EndPlaying(token, GameplayState);
            userStatisticsWatcher?.RegisterForStatisticsUpdateAfter(score.ScoreInfo);
        }

        protected override async Task ImportScore(Score score)
        {
            await base.ImportScore(score).ConfigureAwait(false);

            if (PendingSubmission == null)
                return;

            // No display has been created yet. Once handed off, only the results screen
            // may mutate the displayed score. Persistence must outlive that screen.
            if (PendingSubmission.IsCompletedSuccessfully)
            {
                var response = await PendingSubmission.ConfigureAwait(false);
                if (response != null)
                    SoloSubmission.Apply(score.ScoreInfo, response);
            }

            finishSubmission(score.ScoreInfo.DeepClone(), PendingSubmission).FireAndForget();
            if (PendingSubmission.IsCompletedSuccessfully && score.ScoreInfo.OnlineID > 0)
                PendingSubmission = null;
        }

        private async Task finishSubmission(ScoreInfo local, Task<MultiplayerScore> submission)
        {
            var response = await submission.ConfigureAwait(false);
            if (response == null)
                return;

            SoloSubmission.Apply(local, response);
            userStatisticsWatcher?.RegisterForStatisticsUpdateAfter(local);
            try
            {
                SoloSubmission.StoreResponse(realm, local.ID, response);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not link the submitted score to its local replay");
            }
        }

        [Resolved]
        private RealmAccess realm { get; set; }

        protected override void StartGameplay()
        {
            base.StartGameplay();

            // User expectation is that last played should be updated when entering the gameplay loop
            // from multiplayer / playlists / solo.
            realm.WriteAsync(r =>
            {
                var realmBeatmap = r.Find<BeatmapInfo>(Beatmap.Value.BeatmapInfo.ID);
                realmBeatmap?.LastPlayed = DateTimeOffset.Now;
            });

            spectatorClient.BeginPlaying(token, GameplayState, Score);
        }

        public override bool Pause()
        {
            bool wasPaused = GameplayClockContainer.IsPaused.Value;

            bool paused = base.Pause();

            if (!wasPaused && paused)
                Score.ScoreInfo.Pauses.Add((int)Math.Round(GameplayClockContainer.CurrentTime));

            return paused;
        }

        protected override void ConcludeFailedScore(Score score)
        {
            base.ConcludeFailedScore(score);
            submitFromFailOrQuit(score);
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            bool exiting = base.OnExiting(e);
            // A passed play already has a submission and has ended spectating. A late
            // callback from this exit must not end the next play after a quick retry.
            if (GameplayState?.HasPassed != true || !Configuration.ShowResults)
                submitFromFailOrQuit(Score);
            statics.SetValue(Static.LastLocalUserScore, Score?.ScoreInfo.DeepClone());
            return exiting;
        }

        private void submitFromFailOrQuit(Score score)
        {
            if (LoadedBeatmapSuccessfully)
            {
                // compare: https://github.com/ppy/osu/blob/ccf1acce56798497edfaf92d3ece933469edcf0a/osu.Game/Screens/Play/Player.cs#L848-L851
                var scoreCopy = score.DeepClone();

                Task.Run(async () =>
                {
                    await submitScore(scoreCopy).ConfigureAwait(false);
                    spectatorClient.EndPlaying(token, GameplayState);
                }).FireAndForget();
            }
        }

        /// <summary>
        /// Construct a request to be used for retrieval of the score token.
        /// Can return null, at which point <see cref="ShouldExitOnTokenRetrievalFailure"/> will be fired.
        /// </summary>
        [CanBeNull]
        protected abstract APIRequest<APIScoreToken> CreateTokenRequest();

        /// <summary>
        /// Construct a request to submit the score.
        /// Will only be invoked if the request constructed via <see cref="CreateTokenRequest"/> was successful.
        /// </summary>
        /// <param name="score">The score to be submitted.</param>
        /// <param name="token">The submission token.</param>
        protected abstract APIRequest<MultiplayerScore> CreateSubmissionRequest(Score score, long token);

        private Task<MultiplayerScore> submitScore(Score score)
        {
            var masterClock = GameplayClockContainer as MasterGameplayClockContainer;

            if (masterClock?.PlaybackRateValid.Value != true)
            {
                Logger.Log("Score submission cancelled due to audio playback rate discrepancy.");
                return Task.FromResult<MultiplayerScore>(null);
            }

            // token may be null if the request failed but gameplay was still allowed (see HandleTokenRetrievalFailure).
            if (token == null)
            {
                Logger.Log("No token, skipping score submission");
                return Task.FromResult<MultiplayerScore>(null);
            }

            // if the user never hit anything, this score should not be counted in any way.
            if (!score.ScoreInfo.Statistics.Any(s => s.Key.IsHit() && s.Value > 0))
            {
                Logger.Log("No hits registered, skipping score submission");
                return Task.FromResult<MultiplayerScore>(null);
            }

            // zero scores should also never be submitted.
            if (score.ScoreInfo.TotalScore == 0)
            {
                Logger.Log("Zero score, skipping score submission");
                return Task.FromResult<MultiplayerScore>(null);
            }

            // mind the timing of this.
            // once `scoreSubmissionSource` is created, it is presumed that submission is taking place in the background,
            // so all exceptional circumstances that would disallow submission must be handled above.
            lock (scoreSubmissionLock)
            {
                if (scoreSubmissionSource != null)
                    return scoreSubmissionSource.Task;

                scoreSubmissionSource = new TaskCompletionSource<MultiplayerScore>(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            var timer = Stopwatch.StartNew();
            Logger.Log($"Beginning score submission (token:{token.Value})...");
            var request = CreateSubmissionRequest(score, token.Value);

            if (request is SubmitScoreRequest submission && GameplayState.StableScore.Attributes != null)
                submission.Score.JudgementOrder = GameplayState.StableScore.JudgementOrder;

            // scosu: solo submissions are saved first, so one that fails for network reasons is retried later.
            long submittedToken = token.Value;
            bool queued = request is SubmitSoloScoreRequest solo && submissionQueue?.Add(createPendingSubmission(solo, score, submittedToken)) == true;

            long saved = timer.ElapsedMilliseconds;
            request.Success += s =>
            {
                if (queued)
                    submissionQueue.Remove(submittedToken);

                scoreSubmissionSource.TrySetResult(s);
                Logger.Log($"Score submission completed! (id:{s.ID}) retry save {saved} ms, request {timer.ElapsedMilliseconds - saved} ms");
            };

            request.Failure += e =>
            {
                LocalisableString reason = getUserFacingAPIError(e);

                if (queued && !ScoreSubmissionQueue.IsPermanentFailure(e))
                {
                    Logger.Log($"Score submission failed, it will be retried (token:{submittedToken}): {e.Message}");
                    LocalisableString retryText = string.IsNullOrWhiteSpace(reason.ToString())
                        ? ScosuNotificationStrings.ScoreSubmissionRetry
                        : ScosuNotificationStrings.ScoreSubmissionRetryWithReason(reason);
                    notifications?.Post(new SimpleErrorNotification
                    {
                        Text = retryText,
                        Icon = FontAwesome.Solid.Unlink,
                        Activated = () =>
                        {
                            submissionQueue?.RetryNow(submittedToken);
                            return true;
                        },
                    });
                }
                else
                {
                    if (queued)
                        submissionQueue.Remove(submittedToken);

                    Logger.Error(e, $"{reason}\n\nScore was not submitted (id: {token.Value})");
                    notifications?.Post(new ScoreSubmissionFailureNotification(NotificationsStrings.ScoreWillNotBeSubmitted, reason));
                }

                scoreSubmissionSource.TrySetResult(null);
                Logger.Log($"Score submission failed after {timer.ElapsedMilliseconds} ms");
            };

            api.Queue(request);
            return scoreSubmissionSource.Task;
        }

        /// <summary>
        /// The most frames scosu keeps in a replay (the server refuses more).
        /// </summary>
        private const int max_replay_frames = 216_000;

        private PendingScoreSubmission createPendingSubmission(SubmitSoloScoreRequest request, Score score, long scoreToken) => new PendingScoreSubmission
        {
            Token = scoreToken,
            UserId = api.LocalUser.Value.OnlineID,
            BeatmapId = score.ScoreInfo.BeatmapInfo.OnlineID,
            BeatmapTitle = score.ScoreInfo.BeatmapInfo.GetDisplayTitle(),
            ScoreJson = request.SerializeScore(),
            ReplayJson = createReplayJson(score),
            CreatedAt = DateTimeOffset.Now,
        };

        /// <summary>
        /// The play's frames as scosu's replay upload takes them: the same legacy frames the spectator server receives.
        /// </summary>
        [CanBeNull]
        private string createReplayJson(Score score)
        {
            try
            {
                var frames = score.Replay.Frames.OfType<IConvertibleReplayFrame>();
                int count = frames.Count();

                if (count == 0 || count > max_replay_frames)
                    return null;

                return PendingScoreSubmission.SerializeReplay(frames.Select(f => f.ToLegacy(GameplayState.Beatmap)));
            }
            catch (Exception e)
            {
                Logger.Error(e, "Could not save the replay for retrying its submission");
                return null;
            }
        }

        private static LocalisableString getUserFacingAPIError(Exception exception)
        {
            switch (exception.Message)
            {
                case @"missing token header":
                case @"invalid client hash":
                case @"invalid verification hash":
                case @"invalid token":
                case @"outdated client":
                    return ScosuNotificationStrings.OutdatedClientSubmission;

                case @"invalid or missing beatmap_hash":
                    return NotificationsStrings.PreventSubmittingWithInvalidBeatmapHash;

                case @"expired token":
                    return NotificationsStrings.PreventSubmittingWithExpiredToken;

                // Exception message, may be actually displayed to user.
                // See https://github.com/ppy/osu/blob/382c3bf717b7736bc74387b82249757ef5b12947/osu.Game/Screens/Play/SubmittingPlayer.cs#L111
                case @"Online functionality is not available.":
                    return NotificationsStrings.OnlineFunctionalityIsNotAvailable;

                default:
                    return exception.Message;
            }
        }
    }
}
