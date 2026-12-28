// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics.Sprites;
using osu.Game.Beatmaps;
using osu.Game.Localisation;
using osu.Game.Overlays.Dialog;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// Deletes either one difficulty or its whole beatmap set, as asked from the menu of a difficulty.
    /// </summary>
    public partial class BeatmapDifficultyDeleteDialog : PopupDialog
    {
        private readonly BeatmapInfo beatmap;

        private readonly PopupDialogDangerousButton deleteDifficulty;
        private readonly PopupDialogDangerousButton deleteBeatmap;

        public BeatmapDifficultyDeleteDialog(BeatmapInfo beatmap)
        {
            this.beatmap = beatmap;

            HeaderText = ScosuSongSelectStrings.DeleteDifficultyHeader;
            BodyText = ScosuSongSelectStrings.DeleteDifficultyDescription(beatmap.GetDisplayTitleRomanisable(includeCreator: false));
            Icon = FontAwesome.Solid.Trash;

            Buttons = new PopupDialogButton[]
            {
                deleteDifficulty = new PopupDialogDangerousButton { Text = ScosuSongSelectStrings.DeleteThisDifficulty },
                deleteBeatmap = new PopupDialogDangerousButton { Text = ScosuSongSelectStrings.DeleteWholeBeatmap },
                new PopupDialogCancelButton { Text = WebCommonStrings.ButtonsCancel },
            };
        }

        [BackgroundDependencyLoader]
        private void load(BeatmapManager beatmapManager)
        {
            deleteDifficulty.Action = () => beatmapManager.DeleteDifficultyImmediately(beatmap);
            deleteBeatmap.Action = () => beatmapManager.Delete(beatmap.BeatmapSet!);
        }
    }
}
