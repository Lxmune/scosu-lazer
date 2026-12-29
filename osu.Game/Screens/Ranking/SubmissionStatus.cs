using System;
using System.Threading.Tasks;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.Rooms;
using osu.Game.Online.Solo;
using osu.Game.Scoring;

namespace osu.Game.Screens.Ranking
{
    // Apply the late response to the detached display copy on the update thread only.
    internal partial class SubmissionStatus : OsuSpriteText
    {
        private readonly Task<MultiplayerScore> submission;
        private readonly ScoreInfo score;
        private readonly Action completed;
        private bool finished;

        public SubmissionStatus(Task<MultiplayerScore> submission, ScoreInfo score, Action completed)
        {
            this.submission = submission;
            this.score = score;
            this.completed = completed;
            Anchor = Origin = Anchor.TopCentre;
            Y = 12;
            Depth = -100;
            Font = OsuFont.GetFont(size: 18, weight: FontWeight.Bold);
            Text = ScosuResultsStrings.SubmittingScore;
        }

        protected override void Update()
        {
            base.Update();
            if (finished || !submission.IsCompleted)
                return;

            finished = true;
            if (submission.IsCompletedSuccessfully && submission.GetResultSafely() is MultiplayerScore response)
                SoloSubmission.Apply(score, response);

            completed();
            Expire();
        }
    }
}
