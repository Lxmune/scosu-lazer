using System;
using System.Threading.Tasks;
using osu.Game.Database;
using osu.Game.Online.Rooms;
using osu.Game.Scoring;

namespace osu.Game.Online.Solo
{
    internal static class SoloSubmission
    {
        // Leave part of the one-second outro for replay compression and local import.
        // This is a display deadline only. Never cancel or resubmit the HTTP request.
        public static async Task<bool> WaitForResponse(Task response, int milliseconds = 500)
        {
            if (!response.IsCompleted)
                await Task.WhenAny(response, Task.Delay(milliseconds)).ConfigureAwait(false);

            return response.IsCompleted;
        }

        public static void StoreResponse(RealmAccess realm, Guid localId, MultiplayerScore response)
        {
            // Called by the submission worker. WriteAsync can only be started on the update thread.
            realm.Write(r =>
            {
                if (r.Find<ScoreInfo>(localId) is ScoreInfo stored)
                    Apply(stored, response);
            });
        }

        public static void Apply(ScoreInfo score, MultiplayerScore response, bool stable = true)
        {
            score.OnlineID = response.ID;
            score.Position = response.Position;
            if (!stable)
                return;

            score.LegacyTotalScore = response.TotalScore;
            score.PP = response.PP;
            score.ScosuOutcome = response.ScosuOutcome;
        }
    }
}
