// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Threading;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// Search, sort and filters for the picks.
    /// </summary>
    public partial class SmartPickFilterBar : CompositeDrawable
    {
        /// <summary>
        /// How long typing must pause before the search applies.
        /// </summary>
        public const double SEARCH_DEBOUNCE = 150;

        /// <summary>
        /// Called whenever the criteria change.
        /// </summary>
        public Action? Changed { get; set; }

        public SmartPickFilterCriteria Criteria { get; } = new SmartPickFilterCriteria();

        /// <summary>
        /// Whether any filter can leave picks out (the sort order alone doesn't count).
        /// </summary>
        public bool HasFilters => Criteria.HasFilters;

        internal ShearedSearchTextBox SearchBox { get; private set; } = null!;
        internal SmartPickFilterButton SortButton { get; private set; } = null!;
        internal SmartPickFilterButton LengthButton { get; private set; } = null!;
        internal SmartPickFilterButton StarsButton { get; private set; } = null!;
        internal SmartPickFilterButton BpmButton { get; private set; } = null!;
        internal SmartPickFilterButton PlayedButton { get; private set; } = null!;
        internal SmartPickFilterButton InstalledButton { get; private set; } = null!;
        internal SmartPickFilterButton ResetButton { get; private set; } = null!;

        private ScheduledDelegate? pendingSearch;

        private const float SPACING = 8;

        public SmartPickFilterBar()
        {
            RelativeSizeAxes = Axes.X;
            Height = SmartPickFilterButton.HEIGHT;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            SearchBox = new ShearedSearchTextBox
            {
                RelativeSizeAxes = Axes.X,
                Height = SmartPickFilterButton.HEIGHT,
            };

            var controls = new Drawable[]
            {
                SortButton = new SmartPickFilterButton(132)
                {
                    Icon = FontAwesome.Solid.SortAmountDown,
                    TooltipText = ScosuSmartPicksStrings.SortTooltip,
                    Action = () => update(c => c.Sort = SmartPickFilterLabels.Cycle(c.Sort, 1)),
                    SecondaryAction = () => update(c => c.Sort = SmartPickFilterLabels.Cycle(c.Sort, -1)),
                },
                LengthButton = new SmartPickFilterButton(106)
                {
                    Icon = FontAwesome.Regular.Clock,
                    TooltipText = ScosuSmartPicksStrings.LengthTooltip,
                    Action = () => update(c => c.Length = SmartPickFilterLabels.Cycle(c.Length, 1)),
                    SecondaryAction = () => update(c => c.Length = SmartPickFilterLabels.Cycle(c.Length, -1)),
                },
                StarsButton = new SmartPickFilterButton(78)
                {
                    Icon = FontAwesome.Solid.Star,
                    TooltipText = ScosuSmartPicksStrings.StarsTooltip,
                    Action = () => update(c => c.Stars = SmartPickFilterLabels.Cycle(c.Stars, 1)),
                    SecondaryAction = () => update(c => c.Stars = SmartPickFilterLabels.Cycle(c.Stars, -1)),
                },
                BpmButton = new SmartPickFilterButton(120)
                {
                    Icon = FontAwesome.Solid.Music,
                    TooltipText = ScosuSmartPicksStrings.BpmTooltip,
                    Action = () => update(c => c.Bpm = SmartPickFilterLabels.Cycle(c.Bpm, 1)),
                    SecondaryAction = () => update(c => c.Bpm = SmartPickFilterLabels.Cycle(c.Bpm, -1)),
                },
                PlayedButton = new SmartPickFilterButton(102)
                {
                    Icon = FontAwesome.Solid.History,
                    TooltipText = ScosuSmartPicksStrings.PlayedTooltip,
                    Action = () => update(c => c.Played = SmartPickFilterLabels.Cycle(c.Played, 1)),
                    SecondaryAction = () => update(c => c.Played = SmartPickFilterLabels.Cycle(c.Played, -1)),
                },
                InstalledButton = new SmartPickFilterButton(106)
                {
                    Icon = FontAwesome.Solid.Hdd,
                    Text = ScosuSmartPicksStrings.Installed,
                    TooltipText = ScosuSmartPicksStrings.OnlyMapsAlreadyDownloaded,
                    Action = () => update(c => c.InstalledOnly = !c.InstalledOnly),
                },
                ResetButton = new SmartPickFilterButton(44)
                {
                    Icon = FontAwesome.Solid.Undo,
                    TooltipText = ScosuSmartPicksStrings.ClearSearchAndFilters,
                    Action = Reset,
                },
            };

            // One row: the search box takes what the fixed-width controls leave.
            var columns = new List<Dimension> { new Dimension(GridSizeMode.Distributed, minSize: 150) };
            var cells = new List<Drawable> { SearchBox };

            foreach (var control in controls)
            {
                columns.Add(new Dimension(GridSizeMode.Absolute, SPACING));
                columns.Add(new Dimension(GridSizeMode.AutoSize));
                cells.Add(Empty());
                cells.Add(control);
            }

            InternalChild = new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = SmartPickFilterButton.HEIGHT,
                ColumnDimensions = columns.ToArray(),
                Content = new[] { cells.ToArray() },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // The box sets its default placeholder while loading, so ours goes in afterwards.
            SearchBox.PlaceholderText = ScosuSmartPicksStrings.SearchMaps;

            SearchBox.Current.BindValueChanged(e =>
            {
                pendingSearch?.Cancel();
                pendingSearch = Scheduler.AddDelayed(() => update(c => c.SearchText = e.NewValue), SEARCH_DEBOUNCE);
            });

            updateButtons();
        }

        /// <summary>
        /// The picks that pass the current criteria, in the chosen order.
        /// </summary>
        public IReadOnlyList<APISmartPick> Apply(IEnumerable<APISmartPick?>? source, Func<int, bool>? isInstalled)
            => Criteria.Apply(source, isInstalled);

        /// <summary>
        /// Clears the search and every filter, and restores the recommended order.
        /// </summary>
        public void Reset()
        {
            pendingSearch?.Cancel();

            // The search box only exists once loaded.
            bool boxEmpty = !IsLoaded || string.IsNullOrEmpty(SearchBox.Current.Value);

            if (Criteria.IsDefault && boxEmpty)
                return;

            Criteria.Reset();

            if (IsLoaded)
            {
                // Clearing the box would schedule a search; the criteria are already cleared.
                SearchBox.Current.Value = string.Empty;
                pendingSearch?.Cancel();
            }

            updateButtons();
            Changed?.Invoke();
        }

        /// <summary>
        /// Changes the criteria from code (tests, keyboard shortcuts) as a click would.
        /// </summary>
        public void Set(Action<SmartPickFilterCriteria> change) => update(change);

        private void update(Action<SmartPickFilterCriteria> change)
        {
            var before = Criteria.Clone();
            change(Criteria);

            if (before.Sort == Criteria.Sort && before.Length == Criteria.Length && before.Stars == Criteria.Stars
                && before.Bpm == Criteria.Bpm && before.Played == Criteria.Played && before.InstalledOnly == Criteria.InstalledOnly
                && before.SearchText == Criteria.SearchText)
                return;

            updateButtons();
            Changed?.Invoke();
        }

        /// <summary>
        /// Takes over criteria from an earlier list, without calling <see cref="Changed"/>.
        /// </summary>
        public void Restore(SmartPickFilterCriteria criteria)
        {
            Criteria.CopyFrom(criteria);
            SearchBox.Current.Value = criteria.SearchText;
            pendingSearch?.Cancel();
            updateButtons();
        }

        private SmartPicksCategory category;

        /// <summary>
        /// The category shown, whose own order the sort button names.
        /// </summary>
        public SmartPicksCategory Category
        {
            set
            {
                category = value;
                updateButtons();
            }
        }

        private void updateButtons()
        {
            if (SortButton == null)
                return;

            SortButton.Text = SmartPickFilterLabels.FormatSortText(SmartPickFilterCriteria.EffectiveSort(Criteria.Sort, category));
            SortButton.Active = Criteria.Sort != SmartPickSortMode.Recommended;

            LengthButton.Text = SmartPickFilterLabels.FormatLengthText(Criteria.Length);
            LengthButton.Active = Criteria.Length != SmartPickLengthFilter.Any;

            StarsButton.Text = SmartPickFilterLabels.FormatStarsText(Criteria.Stars);
            StarsButton.Active = Criteria.Stars != SmartPickStarsFilter.Any;

            BpmButton.Text = SmartPickFilterLabels.FormatBpmText(Criteria.Bpm);
            BpmButton.Active = Criteria.Bpm != SmartPickBpmFilter.Any;

            PlayedButton.Text = SmartPickFilterLabels.FormatPlayedText(Criteria.Played);
            PlayedButton.Active = Criteria.Played != SmartPickPlayedFilter.Any;

            InstalledButton.Active = Criteria.InstalledOnly;

            ResetButton.Enabled.Value = !Criteria.IsDefault;
        }
    }
}
