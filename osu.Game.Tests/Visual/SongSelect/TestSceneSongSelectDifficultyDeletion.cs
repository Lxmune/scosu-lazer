// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.Dialog;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.SongSelect
{
    /// <summary>
    /// Deleting from the menu of a difficulty: only that difficulty, or the whole beatmap.
    /// </summary>
    public partial class TestSceneSongSelectDifficultyDeletion : SongSelectTestScene
    {
        [Test]
        public void TestDeleteOnlyDifficultyWhenSortedByDifficulty()
        {
            int difficulties = 0;

            LoadSongSelect();
            SortBy(SortMode.Difficulty);
            AddStep("import beatmap with files", () => difficulties = Beatmaps.Import(new ImportTask(TestResources.GetTestBeatmapForImport())).GetResultSafely()!.Value.Beatmaps.Count);
            WaitForFiltering();
            AddUntilStep("beatmap selected", () => !Beatmap.IsDefault);

            openDeletion<PanelBeatmapStandalone>();
            AddUntilStep("asks which", () => DialogOverlay.CurrentDialog, Is.InstanceOf<BeatmapDifficultyDeleteDialog>);
            AddStep("delete this difficulty", () => dangerousButtons()[0].TriggerClick());

            AddUntilStep("one difficulty less", () => Beatmaps.GetAllUsableBeatmapSets().Single().Beatmaps, () => Has.Count.EqualTo(difficulties - 1));
            AddUntilStep("beatmap still there", () => Beatmaps.GetAllUsableBeatmapSets().Any());
        }

        [Test]
        public void TestDeleteWholeBeatmapFromDifficulty()
        {
            LoadSongSelect();
            ImportBeatmapForRuleset(0);
            AddUntilStep("beatmap selected", () => !Beatmap.IsDefault);

            openDeletion<PanelBeatmap>();
            AddUntilStep("asks which", () => DialogOverlay.CurrentDialog, Is.InstanceOf<BeatmapDifficultyDeleteDialog>);
            AddStep("delete the whole beatmap", () => dangerousButtons()[1].TriggerClick());

            AddUntilStep("beatmap deleted", () => Beatmaps.GetAllUsableBeatmapSets().Any(), () => Is.False);
        }

        [Test]
        public void TestOnlyDifficultyDeletesBeatmap()
        {
            LoadSongSelect();
            ImportBeatmapForRuleset(_ => { }, 1, 0);
            AddUntilStep("beatmap selected", () => !Beatmap.IsDefault);

            openDeletion<PanelBeatmap>();
            AddUntilStep("asks for the beatmap", () => DialogOverlay.CurrentDialog, Is.InstanceOf<BeatmapDeleteDialog>);
        }

        private void openDeletion<T>() where T : Panel, IHasContextMenu
        {
            AddUntilStep("panel shown", () => Carousel.ChildrenOfType<T>().Any(p => p.Selected.Value));
            AddStep("choose delete", () =>
            {
                var item = Carousel.ChildrenOfType<T>().First(p => p.Selected.Value).ContextMenuItems!.OfType<OsuMenuItem>().Last(i => i.Type == MenuItemType.Destructive);
                item.Action.Value!.Invoke();
            });
        }

        private PopupDialogDangerousButton[] dangerousButtons() => DialogOverlay.CurrentDialog!.Buttons.OfType<PopupDialogDangerousButton>().ToArray();
    }
}
