// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Game.Collections;
using osu.Game.Collections.Sync;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Screens.Play;
using osu.Game.Tests.NonVisual;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// The background schedule of automatic collection updates, against an in-memory server.
    /// </summary>
    public partial class TestSceneCollectionSyncService : OsuTestScene
    {
        private class PlayInfo : ILocalUserPlayInfo
        {
            public readonly Bindable<LocalUserPlayingState> State = new Bindable<LocalUserPlayingState>();

            IBindable<LocalUserPlayingState> ILocalUserPlayInfo.PlayingState => State;
        }

        private PlayInfo playInfo = null!;
        private FakeCollectionServer server = null!;
        private CollectionSyncService service = null!;
        private FakeCollectionServer.Collection remote = null!;
        private Guid localId;

        private static string hash(long id) => FakeCollectionServer.Hash(id);

        private void create(TimeSpan interval)
        {
            AddStep("create service", () =>
            {
                ((DummyAPIAccess)API).Login("player", "password");

                Realm.Write(r => r.RemoveAll<BeatmapCollection>());
                LocalStorage.Delete(CollectionLinkStore.FILENAME);

                server = new FakeCollectionServer();
                remote = server.Add(7, "Shared", 1);
                playInfo = new PlayInfo { State = { Value = LocalUserPlayingState.Playing } };
                localId = Realm.Write(r => r.Add(new BeatmapCollection("Shared", new[] { hash(1) }.ToList())).ID);

                new CollectionLinkStore(LocalStorage).Save(new CollectionLink
                {
                    Server = server.Account!.Server,
                    UserId = server.Account.UserId,
                    LocalId = localId,
                    OnlineId = remote.Id,
                    OwnerId = 7,
                    OnlineName = remote.Name,
                    Base = { new SyncEntry(hash(1), 1) },
                    AutoUpdate = true,
                });

                remote.Beatmaps.Add(2);
                remote.Revision++;

                service = new CollectionSyncService(server) { Spacing = TimeSpan.FromMilliseconds(50), CheckInterval = interval };

                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[] { (typeof(ILocalUserPlayInfo), playInfo) },
                    Child = service,
                };
            });
        }

        private int localCount() => Realm.Run(r =>
        {
            r.Refresh();
            return r.Find<BeatmapCollection>(localId)!.BeatmapMD5Hashes.Count;
        });

        private int fetches() => server.Requests.OfType<GetLibraryCollectionRequest>().Count();

        [Test]
        public void TestWaitsForPlayToEndThenHonoursInterval()
        {
            create(TimeSpan.FromHours(1));

            AddWaitStep("let it idle", 10);
            AddAssert("nothing during play", () => server.Requests.Count == 0 && localCount() == 1);

            AddStep("stop playing", () => playInfo.State.Value = LocalUserPlayingState.NotPlaying);
            AddUntilStep("updated by itself", () => localCount() == 2);

            AddStep("more maps online", () =>
            {
                remote.Beatmaps.Add(3);
                remote.Revision++;
            });
            AddWaitStep("let it idle", 10);
            AddAssert("not asked again within the interval", () => fetches() == 1 && localCount() == 2);
        }

        [Test]
        public void TestNothingWhileSignedOut()
        {
            create(TimeSpan.Zero);

            AddStep("sign out and stop playing", () =>
            {
                server.Account = null;
                playInfo.State.Value = LocalUserPlayingState.NotPlaying;
            });
            AddWaitStep("let it idle", 10);
            AddAssert("no requests", () => server.Requests.Count == 0 && localCount() == 1);
        }
    }
}
