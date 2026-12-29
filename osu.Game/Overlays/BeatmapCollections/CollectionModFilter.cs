// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Which mods a collection view asks for: any, none, or exactly a combination picked mod by mod.
    /// Pure logic shared by the collection leaderboard and Smart Picks. Views without an "any mods" choice
    /// (<see cref="AllowAny"/> false) start at, and fall back to, no mods.
    /// </summary>
    public class CollectionModSelection
    {
        public enum FilterMode
        {
            Any,
            NoMods,
            Exact,
        }

        /// <summary>
        /// Whether "any mods" is a choice. Without it, nothing picked means no mods.
        /// </summary>
        public readonly bool AllowAny;

        public FilterMode Mode { get; private set; }

        private readonly List<Mod> mods = new List<Mod>();

        /// <summary>
        /// The picked mods, in the order they were picked. Empty unless <see cref="Mode"/> is <see cref="FilterMode.Exact"/>.
        /// </summary>
        public IReadOnlyList<Mod> Mods => mods;

        /// <summary>
        /// The picked mods' acronyms, sorted as servers take them.
        /// </summary>
        public IEnumerable<string> SortedAcronyms => mods.Select(m => m.Acronym).OrderBy(a => a, StringComparer.Ordinal);

        /// <summary>
        /// The mode with nothing picked: <see cref="FilterMode.Any"/>, or <see cref="FilterMode.NoMods"/> without <see cref="AllowAny"/>.
        /// </summary>
        public FilterMode DefaultMode => AllowAny ? FilterMode.Any : FilterMode.NoMods;

        public bool IsDefault => Mode == DefaultMode;

        public event Action? Changed;

        public CollectionModSelection(bool allowAny = true)
        {
            AllowAny = allowAny;
            Mode = DefaultMode;
        }

        public bool IsSelected(Mod mod) => mods.Any(m => m.Acronym == mod.Acronym);

        public void SetAny()
        {
            if (!AllowAny || Mode == FilterMode.Any)
                return;

            mods.Clear();
            Mode = FilterMode.Any;
            Changed?.Invoke();
        }

        public void SetNoMods()
        {
            if (Mode == FilterMode.NoMods)
                return;

            mods.Clear();
            Mode = FilterMode.NoMods;
            Changed?.Invoke();
        }

        /// <summary>
        /// Adds or removes one mod. Adding drops picked mods it can't be combined with (DT drops HT, HR drops EZ...).
        /// Removing the last one goes back to <see cref="DefaultMode"/>.
        /// </summary>
        public void Toggle(Mod mod)
        {
            if (IsSelected(mod))
            {
                mods.RemoveAll(m => m.Acronym == mod.Acronym);

                if (mods.Count == 0)
                    Mode = DefaultMode;
            }
            else
            {
                mods.RemoveAll(m => !ModUtils.CheckCompatibleSet(new[] { m, mod }));
                mods.Add(mod);
                Mode = FilterMode.Exact;
            }

            Changed?.Invoke();
        }

        /// <summary>
        /// Keeps only picked mods that are offered (by acronym, taking the offered instances, as for another ruleset)
        /// and still combine, in the order they were picked.
        /// </summary>
        public void Restrict(IEnumerable<Mod> offered)
        {
            if (mods.Count == 0)
                return;

            var available = offered.GroupBy(m => m.Acronym).ToDictionary(g => g.Key, g => g.First());
            var kept = new List<Mod>();

            foreach (var mod in mods)
            {
                if (available.TryGetValue(mod.Acronym, out var replacement) && ModUtils.CheckCompatibleSet(kept.Append(replacement)))
                    kept.Add(replacement);
            }

            bool changed = !kept.Select(m => m.Acronym).SequenceEqual(mods.Select(m => m.Acronym));

            mods.Clear();
            mods.AddRange(kept);

            if (!changed)
                return;

            if (mods.Count == 0)
                Mode = DefaultMode;

            Changed?.Invoke();
        }

        /// <summary>
        /// The leaderboard's <c>mods</c> parameter: null for any, "NM" for none, otherwise the acronyms ("HD,DT").
        /// </summary>
        public string? Query => Mode switch
        {
            FilterMode.NoMods => @"NM",
            FilterMode.Exact => string.Join(',', mods.Select(m => m.Acronym)),
            _ => null,
        };

        public string Label => LabelText.ToEnglish();

        public LocalisableString LabelText => Mode switch
        {
            FilterMode.NoMods => ScosuCollectionsStrings.NoMods,
            FilterMode.Exact => string.Concat(mods.Select(m => m.Acronym)),
            _ => ScosuCollectionsStrings.Any,
        };

        private static readonly ModType[] grouped_types = { ModType.DifficultyReduction, ModType.DifficultyIncrease, ModType.Conversion };

        /// <summary>
        /// Mods worth filtering a leaderboard by, for the rulesets of a collection's maps: difficulty reduction, increase and
        /// conversion mods players can pick, without Classic (ignored by leaderboards). One per acronym, grouped by type.
        /// </summary>
        public static IReadOnlyList<(ModType Type, IReadOnlyList<Mod> Mods)> AvailableMods(IEnumerable<Ruleset> rulesets)
        {
            var seen = new HashSet<string>();

            // The server only takes 2–3 letter acronyms.
            return Group(rulesets.SelectMany(r => r.CreateAllMods())
                                 .Where(mod => mod.UserPlayable && mod is not ModClassic && grouped_types.Contains(mod.Type)
                                               && mod.Acronym.Length is >= 2 and <= 3 && seen.Add(mod.Acronym)));
        }

        /// <summary>
        /// Groups mods by type, reduction first, keeping their order within each group.
        /// </summary>
        public static IReadOnlyList<(ModType Type, IReadOnlyList<Mod> Mods)> Group(IEnumerable<Mod> mods)
        {
            var list = mods.ToList();

            return grouped_types.Select(t => (t, (IReadOnlyList<Mod>)list.Where(m => m.Type == t).ToList()))
                                .Where(g => g.Item2.Count > 0)
                                .ToArray();
        }
    }

    /// <summary>
    /// A toolbar's "Mods: ..." button, opening a <see cref="CollectionModPicker"/>.
    /// </summary>
    public partial class CollectionModButton : OsuClickableContainer
    {
        private readonly CollectionModSelection selection;
        private OsuSpriteText label = null!;
        private SpriteIcon chevron = null!;
        private Box background = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        private bool open;

        public bool Open
        {
            get => open;
            set
            {
                open = value;

                if (IsLoaded)
                    updateState();
            }
        }

        public CollectionModButton(CollectionModSelection selection, float height)
        {
            this.selection = selection;
            AutoSizeAxes = Axes.X;
            Height = height;
            Masking = true;
            CornerRadius = 5;
            BorderThickness = 1.5f;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            BorderColour = colourProvider.Background2;

            Children = new Drawable[]
            {
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background5,
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Padding = new MarginPadding { Horizontal = 8 },
                    Spacing = new Vector2(10, 0),
                    Children = new Drawable[]
                    {
                        label = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        },
                        chevron = new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(10),
                            Icon = FontAwesome.Solid.ChevronDown,
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            selection.Changed += updateState;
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

        private void updateState()
        {
            label.Text = ScosuCollectionsStrings.SelectedMods(selection.LabelText);
            chevron.Icon = open ? FontAwesome.Solid.ChevronUp : FontAwesome.Solid.ChevronDown;
            background.Colour = open || IsHovered ? colourProvider.Background4 : colourProvider.Background5;
            label.Colour = selection.IsDefault ? colourProvider.Content1 : colourProvider.Highlight1;
        }

        protected override void Dispose(bool isDisposing)
        {
            selection.Changed -= updateState;
            base.Dispose(isDisposing);
        }
    }

    /// <summary>
    /// Picks a collection view's mods: any (if offered), none, or a combination clicked together mod by mod.
    /// Fills its parent while open: the card sits under <see cref="Target"/>, and clicking anywhere else closes it.
    /// Add it last, so it draws and takes input over the view.
    /// </summary>
    public partial class CollectionModPicker : VisibilityContainer
    {
        public const float WIDTH = 340;

        private readonly CollectionModSelection selection;
        private IReadOnlyList<(ModType Type, IReadOnlyList<Mod> Mods)> groups;
        private readonly List<ModChip> chips = new List<ModChip>();

        private Container card = null!;
        private FillFlowContainer groupsFlow = null!;
        private ModeChip anyChip = null!;
        private ModeChip noModsChip = null!;
        private OsuTextFlowContainer summary = null!;
        private OsuSpriteText emptyText = null!;

        /// <summary>
        /// What the card opens under, normally its <see cref="CollectionModButton"/>.
        /// </summary>
        public Drawable? Target;

        /// <summary>
        /// The line under the mods, describing the selection. Defaults to describing a leaderboard filter.
        /// </summary>
        public Func<CollectionModSelection, LocalisableString>? Describe;

        /// <summary>
        /// The open card, for placing and clicking in tests.
        /// </summary>
        public Drawable Card => card;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public CollectionModPicker(CollectionModSelection selection, IReadOnlyList<(ModType Type, IReadOnlyList<Mod> Mods)> groups)
        {
            this.selection = selection;
            this.groups = groups;

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Padding = new MarginPadding(12),
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(6, 0),
                        Children = new Drawable[]
                        {
                            anyChip = new ModeChip(ScosuCollectionsStrings.AnyMods) { Action = selection.SetAny, Alpha = selection.AllowAny ? 1 : 0 },
                            noModsChip = new ModeChip(ScosuCollectionsStrings.NoMods) { Action = selection.SetNoMods },
                        },
                    },
                    groupsFlow = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 10),
                    },
                    emptyText = new OsuSpriteText
                    {
                        Text = ScosuCollectionsStrings.NoModsAvailable,
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Content2,
                    },
                    summary = new OsuTextFlowContainer(s =>
                    {
                        s.Font = OsuFont.GetFont(size: 11);
                        s.Colour = colourProvider.Content2;
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                    },
                },
            };

            Children = new Drawable[]
            {
                // Closes the picker when clicking anywhere else.
                new ClickCatcher { Action = Hide },
                card = new Container
                {
                    Width = WIDTH,
                    AutoSizeAxes = Axes.Y,
                    Masking = true,
                    CornerRadius = 8,
                    BorderThickness = 1.5f,
                    BorderColour = colourProvider.Background2,
                    EdgeEffect = new EdgeEffectParameters
                    {
                        Type = EdgeEffectType.Shadow,
                        Colour = Color4.Black.Opacity(0.4f),
                        Radius = 12,
                    },
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colourProvider.Background5,
                        },
                        // Clicks inside never fall through to the view below.
                        new InputBlocker(),
                        content,
                    },
                },
            };

            buildGroups();
        }

        /// <summary>
        /// Offers other mods (as for another ruleset). Restrict the selection to them separately.
        /// </summary>
        public void SetGroups(IReadOnlyList<(ModType Type, IReadOnlyList<Mod> Mods)> newGroups)
        {
            groups = newGroups;

            if (IsLoaded)
            {
                buildGroups();
                updateState();
            }
        }

        private void buildGroups()
        {
            groupsFlow.Clear();
            chips.Clear();

            foreach (var (type, mods) in groups)
            {
                var flow = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(5),
                };

                foreach (var mod in mods)
                {
                    var chip = new ModChip(mod) { Action = () => selection.Toggle(mod) };
                    chips.Add(chip);
                    flow.Add(chip);
                }

                groupsFlow.Add(new FillFlowContainer
                {
                    Name = $@"{type} mods",
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 5),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = groupName(type),
                            Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                            Spacing = new Vector2(1, 0),
                            Colour = colourProvider.Content2,
                        },
                        flow,
                    },
                });
            }

            emptyText.Alpha = chips.Count == 0 ? 1 : 0;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            selection.Changed += updateState;
            updateState();
        }

        protected override void Update()
        {
            base.Update();

            if (Target == null || Alpha <= 0)
                return;

            // Follow the target, which can move as the toolbar around it changes.
            var below = ToLocalSpace(Target.ScreenSpaceDrawQuad.BottomLeft);
            card.X = Math.Max(0, Math.Min(below.X, DrawWidth - WIDTH));
            card.Y = below.Y + 4;
        }

        protected override void PopIn() => this.FadeIn(150, Easing.OutQuint);

        protected override void PopOut() => this.FadeOut(120, Easing.OutQuint);

        private void updateState()
        {
            anyChip.Selected = selection.Mode == CollectionModSelection.FilterMode.Any;
            noModsChip.Selected = selection.Mode == CollectionModSelection.FilterMode.NoMods;

            foreach (var chip in chips)
                chip.Selected = selection.IsSelected(chip.Mod);

            summary.Text = Describe?.Invoke(selection) ?? selection.Mode switch
            {
                CollectionModSelection.FilterMode.NoMods => ScosuCollectionsStrings.NoModsHint,
                CollectionModSelection.FilterMode.Exact => ScosuCollectionsStrings.ExactModsHint(string.Join(@" + ", selection.Mods.Select(m => m.Acronym))),
                _ => ScosuCollectionsStrings.AnyModsHint,
            };
        }

        private static LocalisableString groupName(ModType type) => type switch
        {
            ModType.DifficultyReduction => ScosuCollectionsStrings.DifficultyReduction,
            ModType.DifficultyIncrease => ScosuCollectionsStrings.DifficultyIncrease,
            ModType.Conversion => ScosuCollectionsStrings.Conversion,
            ModType.Automation => ScosuCollectionsStrings.Automation,
            ModType.Fun => ScosuCollectionsStrings.Fun,
            _ => type.ToString().ToUpperInvariant(),
        };

        protected override void Dispose(bool isDisposing)
        {
            selection.Changed -= updateState;
            base.Dispose(isDisposing);
        }

        private partial class ClickCatcher : Drawable
        {
            public Action? Action;

            public ClickCatcher()
            {
                RelativeSizeAxes = Axes.Both;
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                Action?.Invoke();
                return true;
            }
        }

        /// <summary>
        /// Under the chips, taking the clicks that miss them.
        /// </summary>
        private partial class InputBlocker : Drawable
        {
            public InputBlocker()
            {
                RelativeSizeAxes = Axes.Both;
            }

            protected override bool OnMouseDown(MouseDownEvent e) => true;

            protected override bool OnClick(ClickEvent e) => true;
        }

        private abstract partial class Chip : OsuClickableContainer
        {
            private bool selected;

            public bool Selected
            {
                get => selected;
                set
                {
                    selected = value;

                    if (IsLoaded)
                        UpdateState();
                }
            }

            protected Box Background { get; private set; } = null!;
            protected OsuSpriteText Label { get; private set; } = null!;

            [Resolved]
            protected OverlayColourProvider ColourProvider { get; private set; } = null!;

            private readonly LocalisableString text;
            private readonly float fontSize;

            protected Chip(LocalisableString text, float fontSize)
            {
                this.text = text;
                this.fontSize = fontSize;
                Height = 28;
                Masking = true;
                CornerRadius = 5;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Children = new Drawable[]
                {
                    Background = new Box { RelativeSizeAxes = Axes.Both },
                    // Set here, not on load complete: chips are looked up while the picker is still closed.
                    Label = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = text,
                        Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Bold),
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                UpdateState();
            }

            protected override bool OnHover(HoverEvent e)
            {
                UpdateState();
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                UpdateState();
                base.OnHoverLost(e);
            }

            protected abstract Color4 SelectedColour { get; }

            protected virtual void UpdateState()
            {
                Background.FadeColour(Selected ? SelectedColour : IsHovered ? ColourProvider.Background3 : ColourProvider.Background4, 120, Easing.OutQuint);
                Label.FadeColour(Selected ? ColourProvider.Background6 : ColourProvider.Content1, 120, Easing.OutQuint);
            }
        }

        private partial class ModeChip : Chip
        {
            public ModeChip(LocalisableString text)
                : base(text, 12)
            {
                Width = 96;
            }

            protected override Color4 SelectedColour => ColourProvider.Highlight1;
        }

        private partial class ModChip : Chip
        {
            public readonly Mod Mod;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public override LocalisableString TooltipText => Mod.Name;

            public ModChip(Mod mod)
                : base(mod.Acronym, 13)
            {
                Mod = mod;
                Width = 44;
            }

            protected override Color4 SelectedColour => colours.ForModType(Mod.Type);
        }
    }
}
