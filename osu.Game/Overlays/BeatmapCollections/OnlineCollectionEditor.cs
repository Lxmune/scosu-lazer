// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Input;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// A named accent colour a collection can have; <see cref="Hex"/> is empty for none.
    /// </summary>
    public sealed record OnlineCollectionAccent(LocalisableString Name, string Hex)
    {
        public override string ToString() => Name.ToString();
    }

    /// <summary>
    /// The accent colours offered for online collections (the same palette as the website).
    /// </summary>
    public static class OnlineCollectionAccentPalette
    {
        public static readonly OnlineCollectionAccent NONE = new OnlineCollectionAccent(ScosuCollectionsStrings.None, string.Empty);

        public static readonly IReadOnlyList<OnlineCollectionAccent> COLOURS = new[]
        {
            new OnlineCollectionAccent(ScosuCollectionsStrings.Violet, @"#a58cff"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Mint, @"#81f5d0"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Rose, @"#ff66aa"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Gold, @"#ffcc22"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Cyan, @"#66ccff"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Red, @"#ff6666"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Lime, @"#b2ff66"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Orange, @"#ff9966"),
            new OnlineCollectionAccent(ScosuCollectionsStrings.Blue, @"#6699ff"),
        };

        /// <summary>
        /// The entry for a stored colour. One which isn't in the palette is kept as "Custom (#rrggbb)".
        /// </summary>
        public static OnlineCollectionAccent For(string? hex)
        {
            if (string.IsNullOrEmpty(hex))
                return NONE;

            return COLOURS.FirstOrDefault(c => string.Equals(c.Hex, hex, StringComparison.OrdinalIgnoreCase))
                   ?? new OnlineCollectionAccent(ScosuCollectionsStrings.CustomColour(hex), hex);
        }

        /// <summary>
        /// What can be chosen for a collection whose stored colour is <paramref name="hex"/>.
        /// </summary>
        public static IReadOnlyList<OnlineCollectionAccent> OptionsFor(string? hex)
        {
            var stored = For(hex);
            var options = new List<OnlineCollectionAccent> { NONE };

            options.AddRange(COLOURS);

            if (!options.Contains(stored))
                options.Add(stored);

            return options;
        }
    }

    /// <summary>
    /// Form to create a new online beatmap collection (private by default, optionally seeded with the current difficulty)
    /// or edit the name, description, visibility, and appearance of an existing one.
    /// </summary>
    public partial class OnlineCollectionEditor : CompositeDrawable
    {
        private readonly APIBeatmapCollection? existing;
        private readonly APIBeatmapCollectionBeatmap? initialBeatmap;

        public Action<APIBeatmapCollectionDetail>? Saved { get; init; }

        public Action? Cancel { get; init; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public OsuTextBox NameTextBox { get; private set; } = null!;
        public OsuTextBox DescriptionTextBox { get; private set; } = null!;
        public OsuCheckbox PublicCheckbox { get; private set; } = null!;
        public OsuCheckbox? IncludeCurrentCheckbox { get; private set; }
        public RoundedButton SubmitButton { get; private set; } = null!;

        public OsuSpriteText NameCounter { get; private set; } = null!;
        public OsuSpriteText DescriptionCounter { get; private set; } = null!;
        public OsuDropdown<OnlineCollectionAccent> AccentDropdown { get; private set; } = null!;

        private const float accent_menu_height = 168;

        private readonly List<(long setId, CollectionPillButton btn)> coverSetPills = new List<(long, CollectionPillButton)>();

        private Container coverPreviewHost = null!;
        private Circle accentSwatch = null!;
        private long? selectedCoverSetId;
        private OsuSpriteText errorText = null!;
        private LoadingSpinner spinner = null!;

        private bool submitting;
        private bool disposed;

        public OnlineCollectionEditor(APIBeatmapCollection? existing = null, APIBeatmapCollectionBeatmap? initialBeatmap = null)
        {
            this.existing = existing;
            this.initialBeatmap = existing == null ? initialBeatmap : null;

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            bool isEdit = existing != null;

            var formFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Text = isEdit ? OnlineBeatmapCollectionStrings.EditTitle : OnlineBeatmapCollectionStrings.CreateTitle,
                        Font = OsuFont.GetFont(size: 20, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content1,
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = OnlineBeatmapCollectionStrings.NameLabel,
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content1,
                            },
                            NameCounter = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Font = OsuFont.GetFont(size: 12),
                                Colour = colourProvider.Content2,
                            },
                        },
                    },
                    NameTextBox = new OsuTextBox
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 36,
                        PlaceholderText = OnlineBeatmapCollectionStrings.NamePlaceholder,
                        LengthLimit = null,
                        Text = existing?.Name ?? string.Empty,
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = OnlineBeatmapCollectionStrings.DescriptionLabel,
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content1,
                            },
                            DescriptionCounter = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Font = OsuFont.GetFont(size: 12),
                                Colour = colourProvider.Content2,
                            },
                        },
                    },
                    DescriptionTextBox = new OsuTextBox
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 36,
                        PlaceholderText = OnlineBeatmapCollectionStrings.DescriptionPlaceholder,
                        LengthLimit = null,
                        Text = existing?.Description ?? string.Empty,
                    },
                },
            };

            formFlow.Add(createAppearanceSection());

            formFlow.Add(createCard(PublicCheckbox = new OsuCheckbox
            {
                LabelText = OnlineBeatmapCollectionStrings.MakePublicLabel,
                Current = { Value = existing?.IsPublic ?? false },
            }, new OsuTextFlowContainer(t =>
            {
                t.Font = OsuFont.GetFont(size: 12);
                t.Colour = colourProvider.Content2;
            })
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Text = OnlineBeatmapCollectionStrings.VisibilityHint,
            }));

            if (initialBeatmap != null && initialBeatmap.Id > 0)
            {
                formFlow.Add(createCard(IncludeCurrentCheckbox = new OsuCheckbox
                {
                    LabelText = OnlineBeatmapCollectionStrings.IncludeCurrentDifficulty(initialBeatmap.ToString()),
                    Current = { Value = true },
                }));
            }

            formFlow.Add(createTagsSection());

            formFlow.Add(errorText = new TruncatingSpriteText
            {
                RelativeSizeAxes = Axes.X,
                Font = OsuFont.GetFont(size: 13),
                Colour = colours.Red1,
                Alpha = 0,
            });

            formFlow.Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
                Children = new Drawable[]
                {
                    SubmitButton = new RoundedButton
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Width = 140,
                        Height = 36,
                        Text = isEdit ? OnlineBeatmapCollectionStrings.Save : OnlineBeatmapCollectionStrings.Create,
                        BackgroundColour = colourProvider.Colour3,
                        Action = Submit,
                    },
                    new RoundedButton
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Width = 110,
                        Height = 36,
                        BackgroundColour = colourProvider.Background3,
                        Text = OnlineBeatmapCollectionStrings.Cancel,
                        Action = () => Cancel?.Invoke(),
                    },
                    spinner = new LoadingSpinner
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Size = new Vector2(22),
                    },
                },
            });

            InternalChild = new OsuScrollContainer
            {
                RelativeSizeAxes = Axes.Both,
                Child = formFlow,
            };

            NameTextBox.Current.BindValueChanged(_ => updateValidation(), true);
            DescriptionTextBox.Current.BindValueChanged(_ => updateValidation(), true);
            AccentDropdown.Current.BindValueChanged(_ => updateSwatch(), true);
            NameTextBox.OnCommit += (_, _) => Submit();
            DescriptionTextBox.OnCommit += (_, _) => Submit();

            updateCoverSetPills();
        }

        private Drawable createCard(params Drawable[] content) => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Masking = true,
            CornerRadius = 6,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background3 },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(10),
                    Spacing = new Vector2(0, 6),
                    Children = content,
                },
            },
        };

        private OsuSpriteText sectionLabel(LocalisableString text) => new OsuSpriteText
        {
            Text = text,
            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
            Colour = colourProvider.Content1,
        };

        /// <summary>
        /// The server picks the tags from the maps, so they are only shown.
        /// </summary>
        private Drawable createTagsSection()
        {
            var tags = existing?.Tags ?? new List<APIBeatmapCollectionTag>();

            var content = new List<Drawable> { sectionLabel(OnlineBeatmapCollectionStrings.TagsLabel) };

            if (tags.Count > 0)
            {
                content.Add(new FillFlowContainer
                {
                    Name = @"Collection tags",
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(4),
                    ChildrenEnumerable = tags.Select(tag => new Container
                    {
                        AutoSizeAxes = Axes.X,
                        Height = 20,
                        Masking = true,
                        CornerRadius = 10,
                        Children = new Drawable[]
                        {
                            new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Margin = new MarginPadding { Horizontal = 9 },
                                Text = $@"#{tag.Value}",
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content2,
                            },
                        },
                    }),
                });
            }

            content.Add(new OsuSpriteText
            {
                Text = tags.Count > 0 ? OnlineBeatmapCollectionStrings.TagsHint : OnlineBeatmapCollectionStrings.TagsPendingHint,
                Font = OsuFont.GetFont(size: 12),
                Colour = colourProvider.Content2,
            });

            return createCard(content.ToArray());
        }

        private Drawable createAppearanceSection()
        {
            var detail = existing as APIBeatmapCollectionDetail;
            var storedAccent = OnlineCollectionAccentPalette.For(existing?.AccentColour);

            AccentDropdown = new AccentColourDropdown
            {
                Width = 220,
                Items = OnlineCollectionAccentPalette.OptionsFor(existing?.AccentColour),
            };
            AccentDropdown.Current.Value = storedAccent;

            var controls = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Padding = new MarginPadding { Left = 100 },
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Text = OnlineBeatmapCollectionStrings.AccentLabel,
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Content2,
                    },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(8, 0),
                        Children = new Drawable[]
                        {
                            accentSwatch = new Circle
                            {
                                Size = new Vector2(16),
                                Margin = new MarginPadding { Top = 12 },
                            },
                            AccentDropdown,
                        },
                    },
                },
            };

            var content = new List<Drawable>
            {
                sectionLabel(OnlineBeatmapCollectionStrings.AppearanceLabel),
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        coverPreviewHost = new Container
                        {
                            Width = 88,
                            Height = 56,
                            Masking = true,
                            CornerRadius = 6,
                            Child = existing != null
                                ? new OnlineCollectionCover(existing) { RelativeSizeAxes = Axes.Both }
                                : new OnlineCollectionCover(0) { RelativeSizeAxes = Axes.Both },
                        },
                        controls,
                    },
                },
            };

            if (detail != null && detail.Beatmaps.Count > 0)
            {
                var setFlow = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(4, 4),
                };

                long firstSetId = detail.Beatmaps.FirstOrDefault(b => b.BeatmapSetId > 0)?.BeatmapSetId ?? 0;

                void addCoverPill(long setId, LocalisableString label)
                {
                    var btn = new CollectionPillButton(label)
                    {
                        Action = () =>
                        {
                            selectedCoverSetId = setId;
                            coverPreviewHost.Child = new OnlineCollectionCover(setId > 0 ? setId : firstSetId) { RelativeSizeAxes = Axes.Both };
                            updateCoverSetPills();
                        },
                    };
                    coverSetPills.Add((setId, btn));
                    setFlow.Add(btn);
                }

                addCoverPill(0, ScosuCollectionsStrings.AutoCover);

                foreach (var setGroup in detail.Beatmaps.Where(b => b.BeatmapSetId > 0).GroupBy(b => b.BeatmapSetId).Take(6))
                    addCoverPill(setGroup.Key, APIBeatmapCollection.Truncate(setGroup.First().Title, 18));

                content.Add(setFlow);
            }

            return createCard(content.ToArray());
        }

        private void updateSwatch()
        {
            var colour = OnlineCollectionFilterEngine.TryParseAccentColour(AccentDropdown.Current.Value?.Hex);

            accentSwatch.Colour = colour ?? colourProvider.Background4;
        }

        private void updateCoverSetPills()
        {
            long active = selectedCoverSetId ?? (existing?.CoverMode == @"set" ? existing.CoverBeatmapSetId : 0);
            foreach (var (id, b) in coverSetPills)
                b.SetActive(id == active);
        }

        public void FocusName() => Schedule(() => GetContainingFocusManager()?.ChangeFocus(NameTextBox));

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.Escape)
            {
                Cancel?.Invoke();
                return true;
            }

            return base.OnKeyDown(e);
        }

        private void updateValidation()
        {
            int nameLength = APIBeatmapCollection.CountUnicodeScalars(NameTextBox.Current.Value.Trim());
            int descriptionLength = APIBeatmapCollection.CountUnicodeScalars(DescriptionTextBox.Current.Value.Trim());

            NameCounter.Text = OnlineBeatmapCollectionStrings.CharacterCount(nameLength, APIBeatmapCollection.MAX_NAME_LENGTH);
            NameCounter.Colour = nameLength > APIBeatmapCollection.MAX_NAME_LENGTH ? colours.Red1 : colourProvider.Content2;

            DescriptionCounter.Text = OnlineBeatmapCollectionStrings.CharacterCount(descriptionLength, APIBeatmapCollection.MAX_DESCRIPTION_LENGTH);
            DescriptionCounter.Colour = descriptionLength > APIBeatmapCollection.MAX_DESCRIPTION_LENGTH ? colours.Red1 : colourProvider.Content2;

            bool valid = APIBeatmapCollection.IsValidName(NameTextBox.Current.Value)
                         && APIBeatmapCollection.IsValidDescription(DescriptionTextBox.Current.Value);
            SubmitButton.Enabled.Value = valid && !submitting;
        }

        public void Submit()
        {
            if (submitting)
                return;

            if (!APIBeatmapCollection.IsValidName(NameTextBox.Current.Value))
            {
                errorText.Text = OnlineBeatmapCollectionStrings.NameRequiredError;
                errorText.Alpha = 1;
                return;
            }

            if (!APIBeatmapCollection.IsValidDescription(DescriptionTextBox.Current.Value))
            {
                errorText.Text = OnlineBeatmapCollectionStrings.DescriptionTooLongError;
                errorText.Alpha = 1;
                return;
            }

            errorText.Alpha = 0;
            submitting = true;
            spinner.Show();
            updateValidation();

            string name = NameTextBox.Current.Value;
            string description = DescriptionTextBox.Current.Value;
            bool isPublic = PublicCheckbox.Current.Value;
            // Only a changed colour is sent: an empty one clears it, and an untouched custom one is kept.
            var accent = AccentDropdown.Current.Value;
            string? accentParam = accent != OnlineCollectionAccentPalette.For(existing?.AccentColour) ? accent.Hex : null;

            if (existing != null)
            {
                var request = new UpdateBeatmapCollectionRequest(
                    existing.Id,
                    name,
                    description,
                    isPublic,
                    coverBeatmapSetId: selectedCoverSetId,
                    accentColour: accentParam,
                    expectedRevision: existing.Revision > 0 ? existing.Revision : null);
                request.Success += detail => Schedule(() => onRequestSuccess(detail));
                request.Failure += error => Schedule(() => onRequestFailure(error));
                api.Queue(request);
            }
            else
            {
                long[]? initialIds = initialBeatmap != null && initialBeatmap.Id > 0 && (IncludeCurrentCheckbox?.Current.Value ?? true)
                    ? new[] { initialBeatmap.Id }
                    : null;

                var request = new CreateBeatmapCollectionRequest(
                    name,
                    description,
                    isPublic,
                    initialIds,
                    accentColour: accentParam);
                request.Success += detail => Schedule(() => onRequestSuccess(detail));
                request.Failure += error => Schedule(() => onRequestFailure(error));
                api.Queue(request);
            }
        }

        private void onRequestSuccess(APIBeatmapCollectionDetail detail)
        {
            if (disposed)
                return;

            submitting = false;
            spinner.Hide();
            updateValidation();
            Saved?.Invoke(detail);
        }

        private void onRequestFailure(Exception error)
        {
            if (disposed)
                return;

            submitting = false;
            spinner.Hide();
            errorText.Text = OnlineBeatmapCollectionStrings.DescribeActionError(error);
            errorText.Alpha = 1;
            updateValidation();
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// The palette as a dropdown, with a swatch beside each colour.
        /// </summary>
        private partial class AccentColourDropdown : OsuDropdown<OnlineCollectionAccent>
        {
            public AccentColourDropdown()
            {
                // Short enough to open within the form; the rest scrolls.
                Menu.MaxHeight = accent_menu_height;
            }

            protected override LocalisableString GenerateItemText(OnlineCollectionAccent item) => item.Name;

            protected override DropdownMenu CreateMenu() => new AccentMenu();

            private partial class AccentMenu : OsuDropdownMenu
            {
                protected override DrawableDropdownMenuItem CreateDrawableDropdownMenuItem(MenuItem item) => new AccentMenuItem(item)
                {
                    BackgroundColourHover = HoverColour,
                    BackgroundColourSelected = SelectionColour,
                };

                private partial class AccentMenuItem : DrawableOsuDropdownMenuItem
                {
                    public AccentMenuItem(MenuItem item)
                        : base(item)
                    {
                    }

                    [BackgroundDependencyLoader]
                    private void load()
                    {
                        if (Item is not DropdownMenuItem<OnlineCollectionAccent> accent
                            || OnlineCollectionFilterEngine.TryParseAccentColour(accent.Value.Hex) is not { } colour)
                            return;

                        AddInternal(new Circle
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Margin = new MarginPadding { Right = 10 },
                            Size = new Vector2(10),
                            Colour = colour,
                        });
                    }
                }
            }
        }
    }
}
