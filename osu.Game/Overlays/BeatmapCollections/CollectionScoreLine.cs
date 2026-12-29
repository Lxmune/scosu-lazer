// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;
using Realms;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// One map of a player's collection leaderboard entry: artwork, map, and the score that counted.
    /// </summary>
    internal partial class CollectionScoreLine : CompositeDrawable
    {
        public const float HEIGHT = 46;

        private readonly APIBeatmapCollectionBeatmap map;
        private readonly APICollectionMapScore score;

        public CollectionScoreLine(APIBeatmapCollectionBeatmap map, APICollectionMapScore score)
        {
            this.map = map;
            this.score = score;

            RelativeSizeAxes = Axes.X;
            Height = HEIGHT;
            Padding = new MarginPadding { Left = 34, Right = 10, Vertical = 3 };
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider, OsuColour colours, RealmAccess? realm)
        {
            InternalChild = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.Absolute, 70),
                    new Dimension(GridSizeMode.Absolute, 10),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        CreateCover(map, 70, HEIGHT - 6, FindLocal(realm, map.Id)),
                        Empty(),
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 1),
                            Children = new Drawable[]
                            {
                                new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Text = map.Title,
                                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                },
                                new FillFlowContainer
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(6, 0),
                                    Children = new Drawable[]
                                    {
                                        new StarRatingDisplay(new StarDifficulty(map.Stars, 0), StarRatingDisplaySize.Small)
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Scale = new Vector2(0.85f),
                                        },
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Text = $@"{map.Artist} · [{map.Difficulty}]",
                                            Font = OsuFont.GetFont(size: 12),
                                            Colour = colourProvider.Content2,
                                        },
                                    },
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(12, 0),
                            Margin = new MarginPadding { Left = 10 },
                            Children = new Drawable[]
                            {
                                CreateTag(@"FC", colours.Lime1, score.FullCombo),
                                CreateTag(ScosuCollectionsStrings.Unranked, colours.Yellow, !score.CountsRanked),
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Text = OnlineCollectionFilterEngine.FormatAccuracy(score.Accuracy),
                                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content1,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Width = 86,
                                    Text = $@"{score.Score:N0}",
                                    Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                                },
                            },
                        },
                    },
                },
            };
        }

        /// <summary>
        /// The installed difficulty with this online id, to show its own background, or null.
        /// </summary>
        internal static BeatmapInfo? FindLocal(RealmAccess? realm, long onlineId)
        {
            if (realm == null || onlineId <= 0)
                return null;

            try
            {
                return realm.Run(r => r.All<BeatmapInfo>()
                                       .Filter($@"{nameof(BeatmapInfo.OnlineID)} == $0 AND {nameof(BeatmapInfo.Hidden)} == false AND {nameof(BeatmapInfo.BeatmapSet)}.{nameof(BeatmapSetInfo.DeletePending)} == false", (int)onlineId)
                                       .FirstOrDefault()?.Detach());
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// A rounded map artwork thumbnail: the local background when the map is installed (<paramref name="local"/>),
        /// otherwise its online cover.
        /// </summary>
        internal static Drawable CreateCover(APIBeatmapCollectionBeatmap map, float width, float height, IBeatmapInfo? local = null)
        {
            Drawable art;

            if (local != null)
            {
                var sprite = new UpdateableBeatmapBackgroundSprite(BeatmapSetCoverType.List) { RelativeSizeAxes = Axes.Both };
                sprite.Beatmap.Value = local;
                art = sprite;
            }
            else
            {
                // By set id from the cover CDN, as collection cards do. (An online cover needs the set's cover URLs,
                // which a collection's maps don't carry, so it would never load.)
                art = new OnlineCollectionCover(map.BeatmapSetId) { RelativeSizeAxes = Axes.Both };
            }

            return new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Size = new Vector2(width, height),
                Masking = true,
                CornerRadius = 6,
                Children = new[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White.Opacity(0.06f),
                    },
                    art,
                },
            };
        }

        internal static Drawable CreateTag(LocalisableString text, Color4 colour, bool visible = true) => new Container
        {
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            AutoSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 4,
            Alpha = visible ? 1 : 0,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colour.Opacity(0.18f),
                },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 6, Vertical = 2 },
                    Text = text,
                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                    Colour = colour,
                },
            },
        };
    }
}
