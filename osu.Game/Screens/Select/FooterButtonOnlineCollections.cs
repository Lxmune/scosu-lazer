// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Screens.Footer;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// scosu: opens online beatmap collections from song select, distinct from local <see cref="Collections.BeatmapCollection"/>.
    /// </summary>
    public partial class FooterButtonOnlineCollections : ScreenFooterButton
    {
        [Resolved]
        private IBindable<WorkingBeatmap> workingBeatmap { get; set; } = null!;

        [Resolved]
        private OnlineBeatmapCollectionsOverlay? collectionsOverlay { get; set; }

        [BackgroundDependencyLoader]
        private void load(OsuColour colour)
        {
            Text = OnlineBeatmapCollectionStrings.FooterButton;
            Icon = FontAwesome.Solid.CompactDisc;
            AccentColour = colour.Purple1;

            Action = () =>
            {
                var beatmap = workingBeatmap.IsDefault ? null : workingBeatmap.Value.BeatmapInfo;
                collectionsOverlay?.ShowFor(beatmap);
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (collectionsOverlay == null)
            {
                Enabled.Value = false;
                return;
            }

            collectionsOverlay.State.BindValueChanged(s => OverlayState.Value = s.NewValue, true);
        }
    }
}
