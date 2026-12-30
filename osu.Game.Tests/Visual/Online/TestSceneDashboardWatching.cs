// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Online.Spectator;
using osu.Game.Overlays;
using osu.Game.Tests.Visual.Metadata;
using osu.Game.Tests.Visual.Spectator;
using osu.Game.Users;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// scosu: the dashboard watches whoever plays, for its live cards, only for as long as it is open.
    /// </summary>
    public partial class TestSceneDashboardWatching : OsuTestScene
    {
        private WatchedSpectatorClient spectatorClient = null!;
        private TestMetadataClient metadataClient = null!;
        private DashboardOverlay overlay = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("set up", () =>
            {
                spectatorClient = new WatchedSpectatorClient();
                metadataClient = new TestMetadataClient();

                ((DummyAPIAccess)API).HandleRequest = request =>
                {
                    if (request is not LookupUsersRequest lookup)
                        return false;

                    lookup.TriggerSuccess(new GetUsersResponse { Users = lookup.UserIds.Select(id => new APIUser { Id = id, Username = $"player{id}" }).ToList() });
                    return true;
                };

                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[]
                    {
                        (typeof(SpectatorClient), spectatorClient),
                        (typeof(MetadataClient), metadataClient),
                    },
                    Children = new Drawable[]
                    {
                        spectatorClient,
                        metadataClient,
                        overlay = new DashboardOverlay(),
                    },
                };
            });
        }

        [Test]
        public void TestStopsWatchingWhenClosed()
        {
            play(3001);
            AddStep("open", () => overlay.Show());
            AddUntilStep("watching", () => spectatorClient.Watched, () => Is.EquivalentTo(new[] { 3001 }));

            AddStep("close", () => overlay.Hide());
            AddUntilStep("closed", () => overlay.IsPresent, () => Is.False);
            AddAssert("no longer watching", () => spectatorClient.Watched, () => Is.Empty);

            play(3002);
            AddWaitStep("wait", 5);
            AddAssert("still not watching", () => spectatorClient.Watched, () => Is.Empty);

            AddStep("open again", () => overlay.Show());
            AddUntilStep("watching both", () => spectatorClient.Watched, () => Is.EquivalentTo(new[] { 3001, 3002 }));
        }

        [Test]
        public void TestReopenedWhileClosing()
        {
            play(3001);
            AddStep("open", () => overlay.Show());
            AddUntilStep("watching", () => spectatorClient.Watched, () => Is.EquivalentTo(new[] { 3001 }));
            AddStep("close and open", () =>
            {
                overlay.Hide();
                overlay.Show();
            });
            AddWaitStep("wait", 5);
            AddAssert("watching", () => spectatorClient.Watched, () => Is.EquivalentTo(new[] { 3001 }));
        }

        private void play(int userId) => AddStep($"{userId} plays", () => metadataClient.FriendPresenceUpdated(userId, new UserPresence
        {
            Status = UserStatus.Online,
            Activity = new UserActivity.InSoloGame { BeatmapID = 88, BeatmapDisplayTitle = "Someone - Blu [Insane]", RulesetID = 0, RulesetPlayingVerb = "Clicking circles" },
        }));

        private partial class WatchedSpectatorClient : TestSpectatorClient
        {
            /// <summary>
            /// Whom the server has the local user watching.
            /// </summary>
            public readonly HashSet<int> Watched = new HashSet<int>();

            protected override Task WatchUserInternal(int userId)
            {
                Watched.Add(userId);
                return base.WatchUserInternal(userId);
            }

            protected override Task StopWatchingUserInternal(int userId)
            {
                Watched.Remove(userId);
                return base.StopWatchingUserInternal(userId);
            }
        }
    }
}
