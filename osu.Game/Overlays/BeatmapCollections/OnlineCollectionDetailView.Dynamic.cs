// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Threading;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osuTK;

namespace osu.Game.Overlays.BeatmapCollections
{
    public partial class OnlineCollectionDetailView
    {
        private const double dynamic_refresh_cooldown = 1600;

        public bool IsDynamic => DynamicCollection != null;

        internal APIDynamicCollection? DynamicCollection { get; private set; }
        internal APIDynamicCollectionEvaluation? DynamicEvaluation { get; private set; }
        internal Action<OnlineCollectionDetailView>? EditRulesRequested { get; init; }
        internal Action<APIBeatmapCollectionDetail>? FrozenToStatic { get; init; }

        private GetDynamicCollectionRequest? dynamicRequest;
        private CreateBeatmapCollectionRequest? freezeRequest;
        private ScheduledDelegate? dynamicRefreshCooldown;
        private CollectionPillButton? editRulesButton;
        private CollectionPillButton? refreshDynamicButton;
        private CollectionPillButton? freezeDynamicButton;

        internal OnlineCollectionDetailView(APIDynamicCollection collection, Func<long[], HashSet<long>> findLocalIds)
            : this(collection.Id, null, findLocalIds)
        {
            DynamicCollection = collection;
        }

        internal void ApplyUpdatedRules(APIDynamicCollection updated)
        {
            DynamicCollection = updated;
            DynamicEvaluation = null;
            // Keep the last maps visible while the new rules evaluate, but only freeze a current result.
            dynamicRefreshCooldown?.Cancel();
            dynamicRefreshCooldown = null;
            var oldRequest = dynamicRequest;
            dynamicRequest = null;
            oldRequest?.Cancel();
            fetchDynamic();
        }

        private void fetchDynamic()
        {
            if (disposed || DynamicCollection == null || !api.IsLoggedIn || dynamicRequest != null || dynamicRefreshCooldown != null || freezeRequest != null)
                return;

            var request = new GetDynamicCollectionRequest(DynamicCollection.Id);
            dynamicRequest = request;
            CloseFlyout();
            hideStatus();
            updateDynamicActions();

            if (Detail == null)
            {
                Status = DetailStatus.Loading;
                errorContainer.Alpha = 0;
                contentContainer.Child = createLoadingBackButton();
                spinner.Show();
            }

            request.Success += evaluation => Schedule(() =>
            {
                if (disposed || dynamicRequest != request || DynamicCollection == null)
                    return;

                finishDynamicRequest(dynamic_refresh_cooldown);
                DynamicEvaluation = evaluation;
                var detail = new APIBeatmapCollectionDetail
                {
                    Id = DynamicCollection.Id,
                    Name = DynamicCollection.Name,
                    OwnerId = api.LocalUser.Value.OnlineID,
                    OwnerName = api.LocalUser.Value.Username,
                    AccentColour = OnlineDynamicCollectionView.AccentColour,
                    Beatmaps = evaluation.Beatmaps.Cast<APIBeatmapCollectionBeatmap>().ToList(),
                    BeatmapCount = evaluation.Beatmaps.Count,
                    CoverBeatmapSetId = evaluation.Beatmaps.FirstOrDefault(b => b.BeatmapSetId > 0)?.BeatmapSetId ?? 0,
                };

                ApplyUpdatedDetail(detail);
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed || dynamicRequest != request)
                    return;

                var status = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, error);
                double cooldown = status == HttpStatusCode.TooManyRequests
                    ? Math.Max(dynamic_refresh_cooldown, request.RetryAfter?.TotalMilliseconds ?? 5000)
                    : dynamic_refresh_cooldown;
                finishDynamicRequest(cooldown);

                var message = OnlineDynamicCollectionView.DescribeEvaluationFailure(request, error, ScosuCollectionDetailStrings.EvaluationFailed);
                if (Detail == null)
                {
                    Status = DetailStatus.Failed;
                    spinner.Hide();
                    contentContainer.Clear();
                    errorText.Text = message;
                    errorContainer.Alpha = 1;
                }
                else
                    showStatus(message);
            });
            api.Queue(request);
        }

        private void finishDynamicRequest(double cooldown)
        {
            dynamicRequest = null;
            dynamicRefreshCooldown = Scheduler.AddDelayed(() =>
            {
                dynamicRefreshCooldown = null;
                updateDynamicActions();
            }, cooldown);
            updateDynamicActions();
        }

        private Drawable createDynamicActions() => new FillFlowContainer
        {
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(6, 0),
            Margin = new MarginPadding { Left = 10 },
            Children = new Drawable[]
            {
                DrawableOnlineCollectionCard.CreateAutoUpdatingBadge(colourProvider),
                editRulesButton = new CollectionPillButton(ScosuCollectionDetailStrings.EditRules)
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Action = () => EditRulesRequested?.Invoke(this),
                },
                refreshDynamicButton = new CollectionPillButton(ScosuCollectionDetailStrings.Refresh)
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Action = Fetch,
                },
                freezeDynamicButton = new CollectionPillButton(ScosuCollectionDetailStrings.Freeze)
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    TooltipText = ScosuCollectionDetailStrings.FreezeHint,
                    Action = freezeDynamic,
                },
            },
        };

        private void updateDynamicActions()
        {
            if (!IsDynamic)
                return;

            bool canRefresh = dynamicRequest == null && dynamicRefreshCooldown == null && freezeRequest == null;
            retryButton.Enabled.Value = canRefresh;

            if (editRulesButton != null)
                editRulesButton.Enabled.Value = dynamicRequest == null && freezeRequest == null;

            if (refreshDynamicButton != null)
            {
                refreshDynamicButton.SetText(dynamicRequest != null ? ScosuCollectionDetailStrings.Refreshing : ScosuCollectionDetailStrings.Refresh);
                refreshDynamicButton.Enabled.Value = canRefresh;
            }

            if (freezeDynamicButton != null)
            {
                freezeDynamicButton.SetText(freezeRequest != null ? ScosuCollectionDetailStrings.Freezing : ScosuCollectionDetailStrings.Freeze);
                freezeDynamicButton.Enabled.Value = DynamicEvaluation?.Beatmaps.Count > 0 && dynamicRequest == null && freezeRequest == null;
            }
        }

        private void freezeDynamic()
        {
            if (DynamicCollection == null || DynamicEvaluation?.Beatmaps.Count is not > 0 || !api.IsLoggedIn || freezeRequest != null || dynamicRequest != null)
                return;

            var request = OnlineDynamicCollectionView.CreateFreezeRequest(DynamicCollection.Name, DynamicEvaluation.Beatmaps);
            freezeRequest = request;
            hideStatus();
            updateDynamicActions();

            request.Success += result => Schedule(() =>
            {
                if (disposed)
                    return;

                freezeRequest = null;
                FrozenToStatic?.Invoke(result);
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed)
                    return;

                freezeRequest = null;
                updateDynamicActions();
                showStatus(OnlineBeatmapCollectionStrings.DescribeFailure(request, error, ScosuCollectionDetailStrings.FreezeFailed));
            });
            api.Queue(request);
        }
    }
}
