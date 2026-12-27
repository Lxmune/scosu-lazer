using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Online.Rooms;
using osu.Game.Online.Solo;
using osu.Game.Scoring;
using osu.Game.Tests.Database;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class ScosuSubmissionTest : RealmTest
    {
        [Test]
        public async Task TestDisplayDeadlineLeavesSubmissionRunning()
        {
            var pending = new TaskCompletionSource<MultiplayerScore>(TaskCreationOptions.RunContinuationsAsynchronously);
            var score = new ScoreInfo { TotalScore = 950000 };
            var id = score.ID;
            Assert.That(await SoloSubmission.WaitForResponse(pending.Task, 1), Is.False);
            Assert.That(pending.Task.IsCompleted, Is.False);
            Assert.That(score.OnlineID, Is.EqualTo(-1));

            pending.SetResult(new MultiplayerScore { ID = 52, TotalScore = 1234567, Position = 3, PP = 42 });
            SoloSubmission.Apply(score, await pending.Task);
            Assert.That(score.ID, Is.EqualTo(id));
            Assert.That(score.TotalScore, Is.EqualTo(950000));
            Assert.That(score.LegacyTotalScore, Is.EqualTo(1234567));
            Assert.That(score.OnlineID, Is.EqualTo(52));
            Assert.That(score.Position, Is.EqualTo(3));
            Assert.That(score.PP, Is.EqualTo(42));
        }

        [Test]
        public void TestWorkerUpdatesOnlyTheImportedScore()
        {
            RunTestWithRealmAsync(async (realm, _) =>
            {
                var score = new ScoreInfo { TotalScore = 950000 };
                var id = score.ID;
                realm.Write(r => r.Add(score));
                await Task.Run(() =>
                {
                    var response = new MultiplayerScore { ID = 52, TotalScore = 1234567, PP = 42 };
                    SoloSubmission.StoreResponse(realm, id, response);
                    realm.Run(r =>
                    {
                        var stored = r.Find<ScoreInfo>(id)!;
                        Assert.That(stored.OnlineID, Is.EqualTo(52));
                        Assert.That(stored.TotalScore, Is.EqualTo(950000));
                        Assert.That(stored.LegacyTotalScore, Is.EqualTo(1234567));
                        Assert.That(stored.PP, Is.EqualTo(42));
                    });
                });
            });
        }

        [Test]
        public async Task TestReadyResponseDoesNotWait()
        {
            Assert.That(await SoloSubmission.WaitForResponse(Task.CompletedTask), Is.True);
        }
    }
}
