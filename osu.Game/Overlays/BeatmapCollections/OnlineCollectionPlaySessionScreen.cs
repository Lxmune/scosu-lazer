// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Input.Bindings;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens;
using osu.Game.Screens.Play;
using osuTK;
using osuTK.Graphics;
using Realms;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Plays an online collection's installed difficulties one after another (in order or shuffled), using normal solo gameplay
    /// (scores submit as usual). Between maps it shows what's next; after a completed play it carries on by itself.
    /// Stopping, or running out of maps, exits back to where the session was started from.
    /// </summary>
    public partial class OnlineCollectionPlaySessionScreen : ScreenWithBeatmapBackground, IKeyBindingHandler<GlobalAction>
    {
        /// <summary>
        /// How long the interstitial waits after a completed play before starting the next map.
        /// </summary>
        public const double AUTO_CONTINUE_DELAY = 5000;

        public readonly OnlineCollectionPlayQueue Queue;

        /// <summary>
        /// Whether the last map was played to the results screen.
        /// </summary>
        public bool LastPlayCompleted { get; private set; }

        /// <summary>
        /// Whether the session is waiting between maps (as opposed to in gameplay or finished).
        /// </summary>
        public bool AwaitingNext { get; private set; }

        public double? AutoContinueAt { get; private set; }

        /// <summary>
        /// How long to wait after a completed play before starting the next map.
        /// </summary>
        public double AutoContinueDelay { get; init; } = AUTO_CONTINUE_DELAY;

        [Resolved(CanBeNull = true)]
        private BackgroundScreenStack? backgroundStack { get; set; }

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        private RulesetInfo? originalRuleset;
        private IReadOnlyList<Mod>? originalMods;

        private OsuSpriteText positionText = null!;
        private OsuSpriteText headingText = null!;
        private Container nextContainer = null!;
        private OsuSpriteText summaryText = null!;
        private OsuSpriteText countdownText = null!;
        private RoundedButton continueButton = null!;
        private RoundedButton stopButton = null!;

        public override bool DisallowExternalBeatmapRulesetChanges => false;

        public override bool HideOverlaysOnEnter => true;

        public OnlineCollectionPlaySessionScreen(OnlineCollectionPlayQueue queue)
        {
            Queue = queue;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChild = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Width = 460,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 10,
                EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                {
                    Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                    Colour = Color4.Black.Opacity(0.4f),
                    Radius = 20,
                },
                Children = new Drawable[]
                {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colourProvider.Background5.Opacity(0.95f),
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding(18),
                            Spacing = new Vector2(0, 8),
                            Children = new Drawable[]
                            {
                                new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Text = $@"{OnlineCollectionDetailStrings.SessionTitle} · {Queue.CollectionName}",
                                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content2,
                                },
                                headingText = new OsuSpriteText
                                {
                                    Font = OsuFont.GetFont(size: 20, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content1,
                                },
                                nextContainer = new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                },
                                positionText = new OsuSpriteText
                                {
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Highlight1,
                                },
                                summaryText = new OsuSpriteText
                                {
                                    Font = OsuFont.GetFont(size: 12),
                                    Colour = colourProvider.Content2,
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Height = 32,
                                    Margin = new MarginPadding { Top = 4 },
                                    Children = new Drawable[]
                                    {
                                        countdownText = new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                            Colour = colours.Yellow,
                                        },
                                        new FillFlowContainer
                                        {
                                            Anchor = Anchor.CentreRight,
                                            Origin = Anchor.CentreRight,
                                            AutoSizeAxes = Axes.Both,
                                            Direction = FillDirection.Horizontal,
                                            Spacing = new Vector2(8, 0),
                                            Children = new Drawable[]
                                            {
                                                stopButton = new RoundedButton
                                                {
                                                    Width = 90,
                                                    Height = 32,
                                                    BackgroundColour = colourProvider.Background3,
                                                    Text = OnlineCollectionDetailStrings.SessionStop,
                                                    Action = Stop,
                                                },
                                                continueButton = new RoundedButton
                                                {
                                                    Width = 120,
                                                    Height = 32,
                                                    BackgroundColour = colourProvider.Colour3,
                                                    Text = OnlineCollectionDetailStrings.SessionContinue,
                                                    Action = PlayNext,
                                                },
                                            },
                                        },
                                    },
                                },
                            },
                        },
                },
            };
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);

            originalRuleset = Ruleset.Value;
            originalMods = Mods.Value;

            this.FadeInFromZero(250, Easing.OutQuint);

            // Go straight into the first map; the interstitial is for between maps.
            Schedule(PlayNext);
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            base.OnResuming(e);
            this.FadeIn(250, Easing.OutQuint);

            showInterstitial();
        }

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            base.OnSuspending(e);
            this.FadeOut(250, Easing.OutQuint);
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            if (base.OnExiting(e))
                return true;

            AwaitingNext = false;
            AutoContinueAt = null;

            // Leave the user's own ruleset and mods as they were before the session.
            if (originalRuleset != null && originalRuleset.Available)
                Ruleset.Value = originalRuleset;
            if (originalMods != null)
                Mods.Value = originalMods;

            this.FadeOut(200, Easing.OutQuint);
            return false;
        }

        /// <summary>
        /// Starts the next installed map, or finishes the session when there are none left.
        /// </summary>
        public void PlayNext()
        {
            if (!this.IsCurrentScreen())
                return;

            AwaitingNext = false;
            AutoContinueAt = null;
            LastPlayCompleted = false;

            while (true)
            {
                var next = Queue.Advance(isInstalled);

                if (next == null)
                {
                    showFinished();
                    return;
                }

                var beatmapInfo = findLocal(next.Id);

                if (beatmapInfo == null || !trySelect(beatmapInfo))
                {
                    Logger.Log($@"Collection play: skipping beatmap {next.Id}, which couldn't be loaded.");
                    Queue.MarkCurrentUnplayable();
                    continue;
                }

                StartGameplay(beatmapInfo);
                return;
            }
        }

        /// <summary>
        /// Ends the session, returning to where it was started from.
        /// </summary>
        public void Stop()
        {
            if (this.IsCurrentScreen())
                this.Exit();
        }

        /// <summary>
        /// Pushes gameplay for the already-selected <paramref name="beatmapInfo"/>.
        /// </summary>
        protected virtual void StartGameplay(BeatmapInfo beatmapInfo)
        {
            this.Push(new PlayerLoader(() =>
            {
                var player = CreatePlayer();
                player.OnShowingResults += () => Schedule(() => LastPlayCompleted = true);
                return player;
            })
            {
                CountsTowardsRankedScore = true,
            });
        }

        /// <summary>
        /// The player for each map: normal solo gameplay, with score submission.
        /// </summary>
        protected virtual Player CreatePlayer() => new SoloPlayer();

        /// <summary>
        /// Lets the session know the last map was played through, for gameplay pushed by a subclass.
        /// </summary>
        protected void MarkLastPlayCompleted() => LastPlayCompleted = true;

        private bool isInstalled(long beatmapId) => findLocal(beatmapId) != null;

        private BeatmapInfo? findLocal(long beatmapId) => realm.Run(r => r.All<BeatmapInfo>()
                                                                          .Filter($@"{nameof(BeatmapInfo.OnlineID)} == $0 AND {nameof(BeatmapInfo.Hidden)} == false AND {nameof(BeatmapInfo.BeatmapSet)}.{nameof(BeatmapSetInfo.DeletePending)} == false", (int)beatmapId)
                                                                          .AsEnumerable()
                                                                          .FirstOrDefault()?.Detach());

        private bool trySelect(BeatmapInfo beatmapInfo)
        {
            var ruleset = rulesets.GetRuleset(beatmapInfo.Ruleset.ShortName);

            if (ruleset == null || !ruleset.Available)
                return false;

            var working = beatmaps.GetWorkingBeatmap(beatmapInfo);

            if (working is DummyWorkingBeatmap)
                return false;

            // The game converts the selected mods to the new ruleset itself (dropping any it doesn't have).
            if (!Ruleset.Value.Equals(ruleset))
                Ruleset.Value = ruleset;

            Beatmap.Value = working;
            return true;
        }

        private void showInterstitial()
        {
            if (backgroundStack != null)
            {
                ApplyToBackground(b =>
                {
                    b.Beatmap = Beatmap.Value;
                    b.IgnoreUserSettings.Value = true;
                    b.DimWhenUserSettingsIgnored.Value = 0.6f;
                    b.BlurAmount.Value = 15;
                });
            }

            var next = Queue.PeekNext(isInstalled);

            if (next == null)
            {
                // Nothing left to play: run the queue out so trailing missing maps count as skipped.
                Queue.Advance(isInstalled);
                showFinished();
                return;
            }

            AwaitingNext = true;
            headingText.Text = OnlineCollectionDetailStrings.SessionUpNext;
            nextContainer.Child = createBeatmapLine(next);
            positionText.Text = OnlineCollectionDetailStrings.SessionPosition(Queue.Items.ToList().IndexOf(next) + 1, Queue.Items.Count);
            summaryText.Text = OnlineCollectionDetailStrings.SessionSummary(Queue.PlayedCount, Queue.Skipped.Count);
            continueButton.Alpha = 1;
            stopButton.Text = OnlineCollectionDetailStrings.SessionStop;

            AutoContinueAt = LastPlayCompleted ? Time.Current + AutoContinueDelay : null;
            countdownText.Text = string.Empty;
        }

        private void showFinished()
        {
            AwaitingNext = false;
            AutoContinueAt = null;

            headingText.Text = Queue.PlayedCount > 0 ? OnlineCollectionDetailStrings.SessionFinished : OnlineCollectionDetailStrings.SessionFinishedNothing;
            nextContainer.Clear();
            positionText.Text = string.Empty;
            summaryText.Text = OnlineCollectionDetailStrings.SessionSummary(Queue.PlayedCount, Queue.Skipped.Count);
            countdownText.Text = string.Empty;
            continueButton.Alpha = 0;
            stopButton.Text = OnlineCollectionDetailStrings.SessionDone;
        }

        private Drawable createBeatmapLine(APIBeatmapCollectionBeatmap beatmap) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 4),
            Children = new Drawable[]
            {
                new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = $@"{beatmap.Artist} - {beatmap.Title}",
                    Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                    Colour = Color4.White,
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Children = new Drawable[]
                    {
                        new StarRatingDisplay(new StarDifficulty(beatmap.Stars, 0), StarRatingDisplaySize.Small)
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                        },
                        new TruncatingSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = $@"[{beatmap.Difficulty}]",
                            Font = OsuFont.GetFont(size: 13),
                            Colour = colourProvider.Content2,
                            MaxWidth = 340,
                        },
                    },
                },
            },
        };

        protected override void Update()
        {
            base.Update();

            if (AutoContinueAt is double at && AwaitingNext && this.IsCurrentScreen())
            {
                double remaining = at - Time.Current;

                if (remaining <= 0)
                    PlayNext();
                else
                    countdownText.Text = OnlineCollectionDetailStrings.SessionAutoContinue((int)Math.Ceiling(remaining / 1000));
            }
        }

        protected override bool OnClick(ClickEvent e)
        {
            // Any interaction means the user is here; let them take their time.
            cancelAutoContinue();
            return base.OnClick(e);
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat || !this.IsCurrentScreen())
                return false;

            switch (e.Action)
            {
                case GlobalAction.Select:
                    if (AwaitingNext)
                        PlayNext();
                    else
                        Stop();
                    return true;

                case GlobalAction.Back:
                    Stop();
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        private void cancelAutoContinue()
        {
            AutoContinueAt = null;
            countdownText.Text = string.Empty;
        }
    }
}
