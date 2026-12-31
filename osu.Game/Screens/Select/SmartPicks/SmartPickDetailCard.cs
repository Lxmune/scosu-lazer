// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// The selected pick as a compact side panel, read top to bottom: the map, its numbers, what it would add, how far
    /// the best score is from the target, and why it was picked. Sized for a column about 395 wide, where it comes to
    /// roughly 470 to 515 tall; a parent scroll container handles anything taller.
    /// </summary>
    public partial class SmartPickDetailCard : CompositeDrawable
    {
        public const float COVER_HEIGHT = 172;

        private const float side_padding = 21;

        private static readonly Color4 card_bg = Color4Extensions.FromHex(@"191626");
        private static readonly Color4 mint_colour = Color4Extensions.FromHex(@"81f5d0");
        private static readonly Color4 fade_colour = Color4Extensions.FromHex(@"a9a2bf");
        private static readonly Color4 body_colour = Color4Extensions.FromHex(@"e5e0f5");
        private static readonly Color4 track_colour = Color4.White.Opacity(0.09f);
        private static readonly Color4 best_colour = Color4Extensions.FromHex(@"a58cff");
        private static readonly Color4 rule_colour = Color4Extensions.FromHex(@"413c52");
        private static readonly Color4 why_bg = Color4Extensions.FromHex(@"302b44");
        private static readonly Color4 why_title_colour = Color4Extensions.FromHex(@"cebaff");

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private UpdateableOnlineBeatmapSetCover cover = null!;
        private Box coverFallback = null!;
        private KindChip kindChip = null!;
        private TruncatingSpriteText titleText = null!;
        private TruncatingSpriteText subtitleText = null!;

        private StarPill starPill = null!;
        private TruncatingSpriteText difficultyText = null!;

        private Stat lengthStat = null!;
        private Stat bpmStat = null!;
        private Stat arStat = null!;
        private Stat odStat = null!;

        private OsuSpriteText gainValueText = null!;
        private OsuSpriteText gainLabel = null!;
        private OsuSpriteText sideGainLabel = null!;
        private OsuSpriteText sideGainText = null!;

        private ProgressBar scoreBar = null!;
        private OsuSpriteText bestScoreText = null!;
        private OsuSpriteText targetScoreText = null!;

        private Container comboSection = null!;
        private ProgressBar comboBar = null!;
        private OsuSpriteText comboText = null!;

        private TruncatingSpriteText reasonText = null!;
        private TruncatingSpriteText tagsText = null!;
        private OsuTextFlowContainer explanationFlow = null!;

        /// <summary>
        /// Opens the map's page, for its other difficulties, preview and leaderboards.
        /// </summary>
        public Action? PageRequested { get; init; }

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
                            Padding = new MarginPadding { Horizontal = side_padding, Top = 14, Bottom = 16 },
                            Spacing = new Vector2(0, 12),
                            Children = new Drawable[]
                            {
                                createStats(),
                                new Box
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Height = 1,
                                    Colour = rule_colour,
                                },
                                createGainRow(),
                                createScoreSection(),
                                comboSection = createComboSection(),
                                createWhyBox(),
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
                    Colour = ColourInfo.GradientVertical(card_bg.Opacity(0.08f), card_bg.Opacity(0.96f)),
                },
                kindChip = new KindChip(11)
                {
                    Margin = new MarginPadding { Top = 14, Left = side_padding },
                },
                new IconButton
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Margin = new MarginPadding { Top = 8, Right = 10 },
                    Icon = FontAwesome.Solid.ExternalLinkAlt,
                    IconScale = new Vector2(0.75f),
                    TooltipText = ScosuSmartPicksStrings.OpenPage,
                    Action = () => PageRequested?.Invoke(),
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = side_padding, Bottom = 14 },
                    Spacing = new Vector2(0, 3),
                    Children = new Drawable[]
                    {
                        titleText = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 28, weight: FontWeight.Bold),
                            Colour = Color4.White,
                        },
                        subtitleText = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.Medium),
                            Colour = body_colour,
                        },
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Margin = new MarginPadding { Top = 3 },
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
                                    starPill = new StarPill(13),
                                    Empty(),
                                    difficultyText = new TruncatingSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        RelativeSizeAxes = Axes.X,
                                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                        Colour = body_colour,
                                    },
                                }
                            }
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
                new Dimension(),
                new Dimension(),
                new Dimension(GridSizeMode.AutoSize),
            },
            Content = new[]
            {
                new Drawable[]
                {
                    lengthStat = new Stat(ScosuSmartPicksStrings.Length),
                    bpmStat = new Stat(@"BPM"),
                    arStat = new Stat(@"AR"),
                    // The last column hugs the right edge, like the gain-per-minute figure below it.
                    odStat = new Stat(@"OD", true),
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
                        gainLabel = createLabel(ScosuSmartPicksStrings.LikelyGain),
                        gainValueText = new OsuSpriteText
                        {
                            Font = OsuFont.GetFont(size: 32, weight: FontWeight.Bold),
                            Colour = mint_colour,
                        },
                    }
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.BottomRight,
                    Origin = Anchor.BottomRight,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 2),
                    Margin = new MarginPadding { Bottom = 5 },
                    Children = new Drawable[]
                    {
                        sideGainLabel = createLabel(ScosuSmartPicksStrings.WithFullCombo, Anchor.TopRight),
                        sideGainText = new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                            Colour = Color4.White,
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
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        bestScoreText = new OsuSpriteText
                        {
                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                            Colour = fade_colour,
                        },
                        targetScoreText = new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                            Colour = body_colour,
                        },
                    }
                },
                scoreBar = new ProgressBar(best_colour, mint_colour),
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
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = ScosuSmartPicksStrings.BestCombo,
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Colour = fade_colour,
                            },
                            comboText = new OsuSpriteText
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Colour = body_colour,
                            },
                        }
                    },
                    comboBar = new ProgressBar(SmartPicksFormatting.GetKindColour(SmartPicksFormatting.KIND_ALMOST_FC), Color4.White.Opacity(0.18f), 5),
                }
            }
        };

        private Drawable createWhyBox() => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Masking = true,
            CornerRadius = 10,
            Margin = new MarginPadding { Top = 2 },
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = why_bg,
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 15, Vertical = 12 },
                    Spacing = new Vector2(0, 5),
                    Children = new Drawable[]
                    {
                        reasonText = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.Bold),
                            Colour = why_title_colour,
                        },
                        explanationFlow = new OsuTextFlowContainer(t =>
                        {
                            t.Font = OsuFont.GetFont(size: 13, weight: FontWeight.Regular);
                            t.Colour = fade_colour;
                        })
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                        },
                        tagsText = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            Colour = body_colour.Opacity(0.7f),
                        },
                    }
                }
            }
        };

        private static OsuSpriteText createLabel(LocalisableString text, Anchor anchor = Anchor.TopLeft) => new OsuSpriteText
        {
            Anchor = anchor,
            Origin = anchor,
            Text = text,
            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
            Colour = fade_colour,
        };

        public void SetPick(APISmartPick? pick)
        {
            if (pick == null)
            {
                cover.OnlineInfo = null;
                titleText.Text = subtitleText.Text = difficultyText.Text = string.Empty;
                gainValueText.Text = sideGainText.Text = reasonText.Text = string.Empty;
                bestScoreText.Text = targetScoreText.Text = comboText.Text = string.Empty;
                lengthStat.Value = bpmStat.Value = arStat.Value = odStat.Value = string.Empty;
                explanationFlow.Text = string.Empty;
                tagsText.Text = string.Empty;
                tagsText.Alpha = 0;
                comboSection.Alpha = 0;
                scoreBar.SetProgress(0);
                return;
            }

            string kind = SmartPicksFormatting.GetKind(pick);

            cover.OnlineInfo = SmartPicksFormatting.CreateCoverInfo(pick.BeatmapSetId);
            kindChip.SetKind(kind);
            coverFallback.Colour = ColourInfo.GradientVertical(SmartPicksFormatting.GetKindColour(kind).Opacity(0.28f), card_bg);
            titleText.Text = pick.Title;
            subtitleText.Text = ScosuSmartPicksStrings.MappedBy(pick.Artist, pick.Creator);
            starPill.SetStars(pick.Stars, colours);
            difficultyText.Text = LocalisableString.Interpolate($@"{pick.Difficulty}  ·  {SmartPicksFormatting.FormatStatusText(pick.Status)}");

            lengthStat.Value = SmartPicksFormatting.FormatLength(pick.LengthSeconds);
            bpmStat.Value = pick.BPM.ToString(@"0.#", CultureInfo.InvariantCulture);
            arStat.Value = SmartPicksFormatting.FormatDifficultyStat(pick.AR);
            odStat.Value = SmartPicksFormatting.FormatDifficultyStat(pick.OD);

            long gain = Math.Max(0, pick.EstimatedGain);

            // A full combo is the most a map can give; next to it, what the player can expect.
            if (pick.LikelyGain is long likely)
            {
                gainLabel.Text = ScosuSmartPicksStrings.LikelyGain;
                gainValueText.Text = SmartPicksFormatting.FormatGain(likely);
                sideGainLabel.Text = ScosuSmartPicksStrings.WithFullCombo;
                sideGainText.Text = SmartPicksFormatting.FormatGain(gain);
            }
            else
            {
                gainLabel.Text = ScosuSmartPicksStrings.EstimatedGain;
                gainValueText.Text = SmartPicksFormatting.FormatGain(gain);
                sideGainLabel.Text = ScosuSmartPicksStrings.GainPerMinute;
                sideGainText.Text = pick.LengthSeconds > 0 && gain > 0
                    ? SmartPicksFormatting.FormatGain((long)Math.Round(gain * 60.0 / pick.LengthSeconds))
                    : @"—";
            }

            string accuracy = pick.Accuracy.ToString(@"0.##", CultureInfo.InvariantCulture);
            string target = formatScore(pick.TargetScore);
            scoreBar.SetProgress(pick.TargetScore > 0 ? (float)Math.Clamp((double)pick.BestScore / pick.TargetScore, 0, 1) : 0);
            bestScoreText.Text = pick.BestScore > 0 ? ScosuSmartPicksStrings.BestScore(formatScore(pick.BestScore)) : ScosuSmartPicksStrings.Unplayed;
            targetScoreText.Text = pick.Accuracy > 0 ? ScosuSmartPicksStrings.TargetAccuracy(target, accuracy) : ScosuSmartPicksStrings.Target(target);

            bool hasCombo = pick.MaxCombo > 0 && pick.Combo > 0;
            comboSection.Alpha = hasCombo ? 1 : 0;
            if (hasCombo)
            {
                comboBar.SetProgress(Math.Clamp((float)pick.Combo / pick.MaxCombo, 0, 1));
                comboText.Text = SmartPicksFormatting.FormatCombo(pick.Combo, pick.MaxCombo);
            }

            LocalisableString reason = string.IsNullOrWhiteSpace(pick.Reason) ? SmartPicksFormatting.FormatKindText(kind) : pick.Reason.Trim();
            reasonText.Text = ScosuSmartPicksStrings.Reason(reason);
            explanationFlow.Text = string.IsNullOrWhiteSpace(pick.Explanation) ? fallbackExplanation(pick, accuracy) : pick.Explanation;

            if (pick.LikelyGain != null)
            {
                explanationFlow.AddText(@" ");
                explanationFlow.AddText(ScosuSmartPicksStrings.LikelyHint);
            }

            string tags = string.Join(@"  ·  ", pick.Tags.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()));
            tagsText.Text = tags;
            tagsText.Alpha = tags.Length > 0 ? 1 : 0;
        }

        private static string formatScore(long score) => Math.Max(0, score).ToString(@"N0", CultureInfo.InvariantCulture);

        /// <summary>
        /// For servers that send no explanation: what the numbers above already say, in a sentence.
        /// </summary>
        private static LocalisableString fallbackExplanation(APISmartPick pick, string accuracy)
        {
            string gain = SmartPicksFormatting.FormatGain(pick.EstimatedGain).TrimStart('+');


            return pick.BestScore > 0
                ? pick.Accuracy > 0 ? ScosuSmartPicksStrings.ImproveEstimateAccuracy(gain, accuracy) : ScosuSmartPicksStrings.ImproveEstimate(gain)
                : pick.Accuracy > 0 ? ScosuSmartPicksStrings.StarterEstimateAccuracy(accuracy) : ScosuSmartPicksStrings.StarterEstimate;
        }

        /// <summary>
        /// A rounded track filled to a fraction, the rest in a dimmed second colour (what is left to gain).
        /// </summary>
        private partial class ProgressBar : CompositeDrawable
        {
            private readonly Box fill;

            public ProgressBar(Color4 fillColour, Color4 remainderColour, float height = 7)
            {
                RelativeSizeAxes = Axes.X;
                Height = height;
                Masking = true;
                CornerRadius = height / 2;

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

        /// <summary>
        /// A small label over a bold value, without a box, so four fit across a narrow card.
        /// </summary>
        private partial class Stat : CompositeDrawable
        {
            private readonly OsuSpriteText valueText;

            public string Value
            {
                set => valueText.Text = value;
            }

            public Stat(LocalisableString label, bool alignRight = false)
            {
                Anchor anchor = alignRight ? Anchor.TopRight : Anchor.TopLeft;

                if (alignRight)
                    AutoSizeAxes = Axes.Both;
                else
                {
                    RelativeSizeAxes = Axes.X;
                    AutoSizeAxes = Axes.Y;
                }

                InternalChild = new FillFlowContainer
                {
                    Anchor = anchor,
                    Origin = anchor,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 1),
                    Children = new Drawable[]
                    {
                        createLabel(label, anchor),
                        valueText = new OsuSpriteText
                        {
                            Anchor = anchor,
                            Origin = anchor,
                            Font = OsuFont.GetFont(size: 19, weight: FontWeight.Bold),
                            Colour = Color4.White,
                        },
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
            label.Text = SmartPicksFormatting.FormatKindText(kind);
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
