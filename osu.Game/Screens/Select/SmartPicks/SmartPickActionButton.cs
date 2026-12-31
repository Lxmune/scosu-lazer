// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics.Containers;
using osu.Game.Localisation;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// Downloads a pick's map in one click, shows how far it is, then becomes the button to play it.
    /// </summary>
    public partial class SmartPickActionButton : OsuClickableContainer
    {
        private static readonly Color4 mint_colour = Color4Extensions.FromHex(@"81f5d0");
        private static readonly Color4 ink_colour = Color4Extensions.FromHex(@"151222");
        private static readonly Color4 error_colour = Color4Extensions.FromHex(@"ff8fa3");

        private SmartPickMapState mapState;

        public SmartPickMapState MapState
        {
            get => mapState;
            set
            {
                if (mapState == value)
                    return;

                mapState = value;

                if (icon != null)
                    updateState();
            }
        }

        private Circle background = null!;
        private CircularProgress ring = null!;
        private SpriteIcon? icon;

        public SmartPickActionButton()
        {
            Size = new Vector2(34);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                background = new Circle { RelativeSizeAxes = Axes.Both },
                ring = new CircularProgress
                {
                    RelativeSizeAxes = Axes.Both,
                    InnerRadius = 0.14f,
                    Colour = mint_colour,
                    Alpha = 0,
                },
                icon = new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(13),
                },
            };

            updateState();
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateState();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateState();
            base.OnHoverLost(e);
        }

        // The row's double click would confirm a second time.
        protected override bool OnDoubleClick(DoubleClickEvent e) => true;

        private void updateState()
        {
            var state = mapState.Download;
            bool busy = state is SmartPickDownloadState.Queued or SmartPickDownloadState.Downloading or SmartPickDownloadState.Importing;
            bool failed = state is SmartPickDownloadState.Failed or SmartPickDownloadState.Unavailable;
            bool filled = mapState.IsInstalled && !mapState.PlayedSince;

            icon!.Icon = state switch
            {
                SmartPickDownloadState.Installed => mapState.PlayedSince ? FontAwesome.Solid.Check : FontAwesome.Solid.Play,
                SmartPickDownloadState.Queued => FontAwesome.Regular.Clock,
                SmartPickDownloadState.Failed => FontAwesome.Solid.Redo,
                SmartPickDownloadState.Unavailable => FontAwesome.Solid.ExternalLinkAlt,
                _ => FontAwesome.Solid.Download,
            };

            icon.Colour = failed ? error_colour : filled ? ink_colour : busy ? mint_colour.Opacity(0.7f) : mint_colour;
            background.Colour = filled
                ? IsHovered ? Color4.White : mint_colour
                : (failed ? error_colour : mint_colour).Opacity(IsHovered && !busy ? 0.3f : 0.12f);

            ring.Alpha = busy ? 1 : 0;
            ring.Progress = state switch
            {
                SmartPickDownloadState.Downloading => Math.Max(0.03, mapState.Progress),
                SmartPickDownloadState.Importing => 1,
                _ => 0,
            };

            TooltipText = SmartPicksFormatting.FormatMapStateTooltip(mapState);
        }
    }
}
