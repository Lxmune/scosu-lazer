// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// The selected pick, read top to bottom: the map, what it would add, how far the best score is from it, the map's
    /// numbers, and why it was picked.
    /// </summary>
    public partial class SmartPickDetailCard : CompositeDrawable
    {
        public const float COVER_HEIGHT = 168;

        private static readonly Color4 card_bg = Color4Extensions.FromHex(@"191626");
        private static readonly Color4 mint_colour = Color4Extensions.FromHex(@"81f5d0");
        private static readonly Color4 fade_colour = Color4Extensions.FromHex(@"a9a2bf");
        private static readonly Color4 body_colour = Color4Extensions.FromHex(@"e5e0f5");
        private static readonly Color4 track_colour = Color4.White.Opacity(0.09f);
        private static readonly Color4 best_colour = Color4Extensions.FromHex(@"a58cff");

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private UpdateableOnlineBeatmapSetCover cover = null!;
        private Box coverFallback = null!;
        private KindChip kindChip = null!;
        private TruncatingSpriteText titleText = null!;
        private TruncatingSpriteText subtitleText = null!;

        private StarPill starPill = null!;
        private TruncatingSpriteText difficultyText = null!;

        private OsuSpriteText gainValueText = null!;
        private OsuSpriteText gainRateText = null!;
        private OsuSpriteText reasonText = null!;

        private ProgressBar scoreBar = null!;
        private OsuSpriteText bestScoreText = null!;
        private OsuSpriteText targetScoreText = null!;

        private Container comboSection = null!;
        private ProgressBar comboBar = null!;
        private OsuSpriteText comboText = null!;

        private Stat lengthStat = null!;
        private Stat bpmStat = null!;
        private Stat arStat = null!;
        private Stat odStat = null!;

        private FillFlowContainer tagsFlow = null!;
        private OsuTextFlowContainer explanationFlow = null!;

        public SmartPickDetailCard()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 16;
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Colour = Color4Extensions.FromHex(@"100925").Opacity(0.45f),
                Radius = 22,
                Offset = new Vector2(0, 8),
            };

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = card_bg.Opacity(0.95f),
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Children = new Drawable[]
                    {
                        createCover(),
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Horizontal = 22, Top = 10, Bottom = 20 },
                            Spacing = new Vector2(0, 16),
                            Children = new Drawable[]
                            {
                                createGainRow(),
                                createScoreSection(),
                                comboSection = createComboSection(),
                                createStats(),
                                tagsFlow = new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Full,
                                    Spacing = new Vector2(6),
                                },
                                explanationFlow = new OsuTextFlowContainer(t =>
                                {
                                    t.Font = OsuFont.GetFont(size: 15, weight: FontWeight.Regular);
                                    t.Colour = fade_colour;
                                })
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                },
                            }
                        }
                    }
                }
            };
        }

        private Drawable createCover() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = COVER_HEIGHT,
            // Match the card's CornerRadius because nested masking does not inherit parent corner radius.
            // Bottom corners blend seamlessly into card_bg via the vertical fade.
            Masking = true,
            CornerRadius = 16,
            Children = new Drawable[]
            {
                // Seen while the cover loads, and for sets without one: a wash of the pick's kind colour.
                coverFallback = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                },
                cover = new UpdateableOnlineBeatmapSetCover(BeatmapSetCoverType.Cover, timeBeforeLoad: 0, timeBeforeUnload: 60_000)
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    // Slight overscan prevents a 1px subpixel edge seam at fractional column widths.
                    Size = new Vector2(1.01f),
                },
                new Box
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    Size = new Vector2(1.02f),
                    Colour = ColourInfo.GradientVertical(card_bg.Opacity(0.05f), card_bg),
                },
                kindChip = new KindChip
                {
                    Margin = new MarginPadding { Top = 16, Left = 22 },
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 22 },
                    Spacing = new Vector2(0, 4),
                    Children = new Drawable[]
                    {
                        titleText = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 30, weight: FontWeight.Bold, italics: true),
                            Colour = Color4.White,
                        },
                        subtitleText = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 15, weight: FontWeight.Medium),
                            Colour = body_colour,
                        },
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Margin = new MarginPadding { Top = 4 },
                            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                            ColumnDimensions = new[]
                            {
                                new Dimension(GridSizeMode.AutoSize),
                                new Dimension(GridSizeMode.Absolute, 8),
                                new Dimension(),
                            },
                            Content = new[]
                            {
                                new Drawable[]
                                {
                                    starPill = new StarPill(),
                                    Empty(),
                                    difficultyText = new TruncatingSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        RelativeSizeAxes = Axes.X,
                                        Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                                        Colour = body_colour,
                                    },
                                }
                            }
                        }
                    }
                }
            }
        };

        private Drawable createGainRow() => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Children = new Drawable[]
            {
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Children = new Drawable[]
                    {
                        gainValueText = new OsuSpriteText
                        {
                            Font = OsuFont.GetFont(size: 40, weight: FontWeight.Bold),
                            Colour = mint_colour,
                        },
                        new OsuSpriteText
                        {
                            Text = @"EST. RANKED SCORE",
                            Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                            Spacing = new Vector2(1.2f, 0),
                            Colour = fade_colour,
                        },
                    }
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 3),
                    Children = new Drawable[]
                    {
                        reasonText = new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Font = OsuFont.GetFont(size: 17, weight: FontWeight.Bold),
                            Colour = Color4.White,
                        },
                        gainRateText = new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Colour = fade_colour,
                        },
                    }
                }
            }
        };

        private Drawable createScoreSection() => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 6),
            Children = new Drawable[]
            {
                scoreBar = new ProgressBar(best_colour, mint_colour),
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        bestScoreText = new OsuSpriteText
                        {
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Colour = body_colour,
                        },
                        targetScoreText = new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Colour = mint_colour,
                        },
                    }
                }
            }
        };

        private Container createComboSection() => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Child = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Children = new Drawable[]
                {
                    comboBar = new ProgressBar(SmartPicksFormatting.GetKindColour(SmartPicksFormatting.KIND_ALMOST_FC), Color4.White.Opacity(0.18f)),
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = @"Best combo",
                                Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                Colour = body_colour,
                            },
                            comboText = new OsuSpriteText
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                Colour = body_colour,
                            },
                        }
                    }
                }
            }
        };

        private Drawable createStats() => new GridContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
            ColumnDimensions = new[]
            {
                new Dimension(),
                new Dimension(GridSizeMode.Absolute, 8),
                new Dimension(),
                new Dimension(GridSizeMode.Absolute, 8),
                new Dimension(),
                new Dimension(GridSizeMode.Absolute, 8),
                new Dimension(),
            },
            Content = new[]
            {
                new Drawable[]
                {
                    lengthStat = new Stat(@"LENGTH"),
                    Empty(),
                    bpmStat = new Stat(@"BPM"),
                    Empty(),
                    arStat = new Stat(@"AR"),
                    Empty(),
                    odStat = new Stat(@"OD"),
                }
            }
        };

        public void SetPick(APISmartPick? pick)
        {
            if (pick == null)
            {
                cover.OnlineInfo = null;
                titleText.Text = subtitleText.Text = difficultyText.Text = string.Empty;
                gainValueText.Text = gainRateText.Text = reasonText.Text = string.Empty;
                bestScoreText.Text = targetScoreText.Text = comboText.Text = string.Empty;
                explanationFlow.Text = string.Empty;
                tagsFlow.Clear();
                return;
            }

            string kind = SmartPicksFormatting.GetKind(pick);

            cover.OnlineInfo = SmartPicksFormatting.CreateCoverInfo(pick.BeatmapSetId);
            kindChip.SetKind(kind);
            coverFallback.Colour = ColourInfo.GradientVertical(SmartPicksFormatting.GetKindColour(kind).Opacity(0.28f), card_bg);
            titleText.Text = pick.Title;
            subtitleText.Text = $@"{pick.Artist}  ·  mapped by {pick.Creator}";
            starPill.SetStars(pick.Stars, colours);
            difficultyText.Text = $@"{pick.Difficulty}  ·  {SmartPicksFormatting.FormatStatus(pick.Status)}";

            gainValueText.Text = SmartPicksFormatting.FormatGain(pick.EstimatedGain);
            reasonText.Text = pick.Reason;
            gainRateText.Text = SmartPicksFormatting.FormatGainPerMinute(pick.EstimatedGain, pick.LengthSeconds);

            string target = Math.Max(0, pick.TargetScore).ToString(@"N0", CultureInfo.InvariantCulture);
            string accuracy = pick.Accuracy.ToString(@"0.##", CultureInfo.InvariantCulture);
            scoreBar.SetProgress(pick.TargetScore > 0 ? (float)Math.Clamp((double)pick.BestScore / pick.TargetScore, 0, 1) : 0);
            bestScoreText.Text = pick.BestScore > 0
                ? $@"Best {pick.BestScore.ToString(@"N0", CultureInfo.InvariantCulture)}"
                : @"Not played yet";
            targetScoreText.Text = $@"FC at {accuracy}%  →  {target}";

            bool hasCombo = pick.MaxCombo > 0 && pick.Combo > 0;
            comboSection.Alpha = hasCombo ? 1 : 0;
            if (hasCombo)
            {
                comboBar.SetProgress(Math.Clamp((float)pick.Combo / pick.MaxCombo, 0, 1));
                comboText.Text = SmartPicksFormatting.FormatCombo(pick.Combo, pick.MaxCombo);
            }

            lengthStat.Value = SmartPicksFormatting.FormatLength(pick.LengthSeconds);
            bpmStat.Value = pick.BPM.ToString(@"0.#", CultureInfo.InvariantCulture);
            arStat.Value = SmartPicksFormatting.FormatDifficultyStat(pick.AR);
            odStat.Value = SmartPicksFormatting.FormatDifficultyStat(pick.OD);

            tagsFlow.Clear();
            foreach (string tag in pick.Tags)
                tagsFlow.Add(new TagChip(tag));

            explanationFlow.Text = pick.Explanation;
        }

        /// <summary>
        /// A rounded track filled to a fraction, the rest in a dimmed second colour (what is left to gain).
        /// </summary>
        private partial class ProgressBar : CompositeDrawable
        {
            private readonly Box fill;

            public ProgressBar(Color4 fillColour, Color4 remainderColour)
            {
                RelativeSizeAxes = Axes.X;
                Height = 8;
                Masking = true;
                CornerRadius = 4;

                InternalChildren = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = track_colour,
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = remainderColour.Opacity(remainderColour.A * 0.35f),
                    },
                    fill = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Width = 0,
                        Colour = fillColour,
                    },
                };
            }

            public void SetProgress(float progress) => fill.ResizeWidthTo(progress, 400, Easing.OutQuint);
        }

        private partial class Stat : CompositeDrawable
        {
            private readonly OsuSpriteText valueText;

            public string Value
            {
                set => valueText.Text = value;
            }

            public Stat(string label)
            {
                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;
                Masking = true;
                CornerRadius = 10;

                InternalChildren = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White.Opacity(0.05f),
                    },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Horizontal = 12, Vertical = 8 },
                        Spacing = new Vector2(0, 2),
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = label,
                                Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                                Spacing = new Vector2(1, 0),
                                Colour = fade_colour,
                            },
                            valueText = new OsuSpriteText
                            {
                                Font = OsuFont.GetFont(size: 18, weight: FontWeight.Bold),
                                Colour = Color4.White,
                            },
                        }
                    }
                };
            }
        }
    }

    /// <summary>
    /// "ALMOST FC", "IMPROVE" or "DISCOVER" in the kind's colour.
    /// </summary>
    public partial class KindChip : CompositeDrawable
    {
        private readonly Box background;
        private readonly OsuSpriteText label;

        public KindChip(float fontSize = 12)
        {
            AutoSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = 6;

            InternalChildren = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                label = new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 8, Vertical = 3 },
                    Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Bold),
                    Spacing = new Vector2(1, 0),
                    Colour = Color4Extensions.FromHex(@"1a1626"),
                },
            };
        }

        public void SetKind(string kind)
        {
            background.Colour = SmartPicksFormatting.GetKindColour(kind);
            label.Text = SmartPicksFormatting.FormatKind(kind);
        }
    }

    /// <summary>
    /// A star rating in its difficulty colour, like song select's.
    /// </summary>
    public partial class StarPill : CompositeDrawable
    {
        private readonly Box background;
        private readonly SpriteIcon icon;
        private readonly OsuSpriteText text;

        public StarPill(float fontSize = 14)
        {
            Anchor = Anchor.CentreLeft;
            Origin = Anchor.CentreLeft;
            AutoSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = 9;

            InternalChildren = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Padding = new MarginPadding { Horizontal = 8, Vertical = 2 },
                    Spacing = new Vector2(4, 0),
                    Children = new Drawable[]
                    {
                        icon = new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(fontSize * 0.75f),
                            Icon = FontAwesome.Solid.Star,
                        },
                        text = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Bold),
                        },
                    }
                },
            };
        }

        public void SetStars(double stars, OsuColour colours)
        {
            background.Colour = colours.ForStarDifficulty(stars);
            Color4 ink = stars >= 6.5 ? colours.Orange1 : Color4.Black.Opacity(0.75f);
            icon.Colour = ink;
            text.Colour = ink;
            text.Text = SmartPicksFormatting.FormatStars(stars);
        }
    }

    public partial class TagChip : CompositeDrawable
    {
        public TagChip(string tag)
        {
            AutoSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = 8;

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White.Opacity(0.08f),
                },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 10, Vertical = 4 },
                    Text = tag,
                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                    Colour = Color4Extensions.FromHex(@"e5e0f5"),
                },
            };
        }
    }
}
