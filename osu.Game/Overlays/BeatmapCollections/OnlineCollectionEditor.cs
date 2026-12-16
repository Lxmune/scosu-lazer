// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Input;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Form to create a new online beatmap collection (private by default, optionally seeded with the current difficulty)
    /// or edit the name, description, and visibility of an existing one.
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
                Spacing = new Vector2(0, 14),
                Padding = new MarginPadding { Horizontal = 28, Vertical = 20 },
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
                        Height = 40,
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
                        Height = 40,
                        PlaceholderText = OnlineBeatmapCollectionStrings.DescriptionPlaceholder,
                        LengthLimit = null,
                        Text = existing?.Description ?? string.Empty,
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Masking = true,
                        CornerRadius = 6,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = colourProvider.Background3,
                            },
                            new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 6),
                                Padding = new MarginPadding(12),
                                Children = new Drawable[]
                                {
                                    PublicCheckbox = new OsuCheckbox
                                    {
                                        LabelText = OnlineBeatmapCollectionStrings.MakePublicLabel,
                                        Current = { Value = existing?.IsPublic ?? false },
                                    },
                                    new OsuTextFlowContainer(s =>
                                    {
                                        s.Font = OsuFont.GetFont(size: 12);
                                        s.Colour = colourProvider.Content2;
                                    })
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Text = OnlineBeatmapCollectionStrings.VisibilityHint,
                                    },
                                },
                            },
                        },
                    },
                },
            };

            if (initialBeatmap != null && initialBeatmap.Id > 0)
            {
                formFlow.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Masking = true,
                    CornerRadius = 6,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colourProvider.Background3,
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding(12),
                            Child = IncludeCurrentCheckbox = new OsuCheckbox
                            {
                                LabelText = OnlineBeatmapCollectionStrings.IncludeCurrentDifficulty(initialBeatmap.ToString()),
                                Current = { Value = true },
                            },
                        },
                    },
                });
            }

            formFlow.Add(errorText = new OsuSpriteText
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
                        BackgroundColour = colours.Green3,
                        Action = Submit,
                    },
                    new RoundedButton
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Width = 110,
                        Height = 36,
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
            NameTextBox.OnCommit += (_, _) => Submit();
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

            if (existing != null)
            {
                var request = new UpdateBeatmapCollectionRequest(existing.Id, name, description, isPublic);
                request.Success += detail => Schedule(() => onRequestSuccess(detail));
                request.Failure += _ => Schedule(onRequestFailure);
                api.Queue(request);
            }
            else
            {
                long[]? initialIds = initialBeatmap != null && initialBeatmap.Id > 0 && (IncludeCurrentCheckbox?.Current.Value ?? true)
                    ? new[] { initialBeatmap.Id }
                    : null;

                var request = new CreateBeatmapCollectionRequest(name, description, isPublic, initialIds);
                request.Success += detail => Schedule(() => onRequestSuccess(detail));
                request.Failure += _ => Schedule(onRequestFailure);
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

        private void onRequestFailure()
        {
            if (disposed)
                return;

            submitting = false;
            spinner.Hide();
            errorText.Text = OnlineBeatmapCollectionStrings.ActionFailed;
            errorText.Alpha = 1;
            updateValidation();
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }
    }
}
