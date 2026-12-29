// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Collections.Sync;
using osu.Game.Collections.Transfer;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Input.Bindings;
using osu.Game.IO;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Input;

namespace osu.Game.Overlays.BeatmapCollections.Library
{
    /// <summary>
    /// Moves collections between files, this device and the server, always showing what will change first.
    /// Fills its parent (the collections panel) and never resizes it.
    /// </summary>
    public partial class OnlineCollectionLibraryView : CompositeDrawable, IKeyBindingHandler<GlobalAction>
    {
        public enum LibraryPage
        {
            Home,
            ChooseFile,
            ImportPreview,
            SyncPreview,
        }

        private enum SyncDirection
        {
            Both,
            Download,
            Upload,
        }

        private const int rows_per_page = 40;

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Purple);

        private readonly APIBeatmapCollectionDetail? detail;
        private readonly Action close;
        private readonly Action? refresh;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private CollectionSyncService? syncService { get; set; }

        private CollectionLibrary library = null!;
        private Storage exportStorage = null!;

        private Container body = null!;
        private LibraryButton back = null!;
        private FillFlowContainer headerActions = null!;
        private OsuSpriteText title = null!;
        private Container footer = null!;
        private TruncatingSpriteText status = null!;
        private Container statusActions = null!;

        private IBindable<APIUser> localUser = null!;

        // Cancelled whenever the player moves on, so late answers are ignored.
        private CancellationTokenSource operation = new CancellationTokenSource();
        private bool applying;

        private List<LocalCollectionSnapshot> collections = new List<LocalCollectionSnapshot>();
        // Null until counted, which happens off the update thread: players can have very many maps.
        private IReadOnlySet<string>? installed;
        private Guid? selected;
        private string search = string.Empty;
        private int rowsShown = rows_per_page;
        private bool confirmingUnlink;

        private CollectionImportPlan? importPlan;
        private SyncSession? session;
        private SyncDirection direction;
        private bool applyRemovals;

        private LibraryButton? keyboardTarget;
        private FillFlowContainer? sidePanel;
        private OsuTextBox? textField;

        public LibraryPage Page { get; private set; }

        /// <summary>
        /// Whether a fetch, file read or change is under way.
        /// </summary>
        public bool Busy { get; private set; }

        public string StatusText => status.Text.ToEnglish();

        public CollectionImportPlan? ImportPlan => importPlan;

        public CollectionSyncPlan? SyncPlan { get; private set; }

        public OnlineCollectionLibraryView(APIBeatmapCollectionDetail? detail, Action close, Action? refresh = null)
        {
            this.detail = detail;
            this.close = close;
            this.refresh = refresh;

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load(RealmAccess realm, Storage storage)
        {
            library = syncService?.Library ?? new CollectionLibrary(realm, storage, new APICollectionRemote(api));
            exportStorage = (storage as OsuStorage)?.GetExportStorage() ?? storage.GetStorageForDirectory(@"exports");

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background5 },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.Absolute, 52),
                        new Dimension(),
                        new Dimension(GridSizeMode.Absolute, 48),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Children = new Drawable[]
                                {
                                    new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                                    new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(12, 0),
                                        Padding = new MarginPadding { Left = 14, Vertical = 11 },
                                        Children = new Drawable[]
                                        {
                                            back = new LibraryButton(ScosuCollectionLibraryStrings.Back) { Width = 70, Action = () => goBack() },
                                            title = new OsuSpriteText
                                            {
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                Font = OsuFont.GetFont(size: 20, weight: FontWeight.Bold),
                                            },
                                        }
                                    },
                                    headerActions = new FillFlowContainer
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Margin = new MarginPadding { Right = 14 },
                                        Spacing = new Vector2(8, 0),
                                    },
                                }
                            }
                        },
                        new Drawable[]
                        {
                            body = new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Horizontal = 14, Vertical = 10 } },
                        },
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Children = new Drawable[]
                                {
                                    new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                                    new Container
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Padding = new MarginPadding { Left = 14, Right = 330 },
                                        Child = status = new TruncatingSpriteText
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Font = OsuFont.GetFont(size: 13),
                                        }
                                    },
                                    statusActions = new Container
                                    {
                                        RelativeSizeAxes = Axes.Y,
                                        AutoSizeAxes = Axes.X,
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Padding = new MarginPadding { Vertical = 9 },
                                        Margin = new MarginPadding { Right = 14 },
                                    },
                                    footer = new Container
                                    {
                                        RelativeSizeAxes = Axes.Y,
                                        AutoSizeAxes = Axes.X,
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Padding = new MarginPadding { Vertical = 9 },
                                        Margin = new MarginPadding { Right = 14 },
                                    },
                                }
                            }
                        },
                    }
                }
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            localUser = api.LocalUser.GetBoundCopy();
            localUser.BindValueChanged(_ =>
            {
                // A preview belongs to whoever was signed in when it was made.
                if (!applying)
                {
                    cancelOperation();
                    showHome();
                }
            });

            showHome();

            Task.Run(library.InstalledHashes).ContinueWith(task => Schedule(() =>
            {
                if (!task.IsCompletedSuccessfully)
                    return;

                installed = task.GetResultSafely();

                if (Page == LibraryPage.Home && !Busy && sidePanel != null)
                {
                    fillSide(sidePanel);
                    setFocus(null);
                }
            }), TaskScheduler.Default);
        }

        #region Navigation and keyboard

        private void cancelOperation()
        {
            operation.Cancel();
            operation = new CancellationTokenSource();
            Busy = false;
        }

        /// <returns>Whether something happened; false while a change is being applied.</returns>
        private bool goBack()
        {
            if (applying)
                return true;

            if (Busy)
            {
                cancelOperation();
                showStatus(ScosuCollectionLibraryStrings.Cancelled);
                showHome(keepStatus: true);
            }
            else if (Page != LibraryPage.Home)
                showHome();
            else
                close();

            return true;
        }

        private List<LibraryButton> targets() => this.ChildrenOfType<LibraryButton>().Where(b => b.Enabled.Value && b.IsPresent && b.Parent?.IsPresent == true).ToList();

        private void moveFocus(int step)
        {
            GetContainingFocusManager()?.ChangeFocus(null);
            var all = targets();

            if (all.Count == 0)
                return;

            int index = keyboardTarget == null ? -1 : all.IndexOf(keyboardTarget);
            index = index < 0 ? (step > 0 ? 0 : all.Count - 1) : (index + step + all.Count) % all.Count;

            setFocus(all[index]);
            all[index].FindClosestParent<OsuScrollContainer>()?.ScrollIntoView(all[index]);
        }

        private void setFocus(LibraryButton? button)
        {
            if (keyboardTarget != null)
                keyboardTarget.HasKeyboardFocus = false;

            keyboardTarget = button;

            if (button != null)
                button.HasKeyboardFocus = true;
        }

        /// <summary>
        /// The control keyboard activation would press.
        /// </summary>
        public LibraryButton? KeyboardTarget => keyboardTarget;

        private bool activateFocused()
        {
            if (keyboardTarget?.IsAlive != true || keyboardTarget.Parent == null)
                return false;

            keyboardTarget.Activate();
            return true;
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            switch (e.Key)
            {
                case Key.F when e.ControlPressed && textField != null:
                    setFocus(null);
                    GetContainingFocusManager()?.ChangeFocus(textField);
                    return true;

                case Key.Tab:
                    moveFocus(e.ShiftPressed ? -1 : 1);
                    return true;

                case Key.Down:
                case Key.Right:
                    moveFocus(1);
                    return true;

                case Key.Up:
                case Key.Left:
                    moveFocus(-1);
                    return true;

                case Key.Space:
                case Key.Enter:
                case Key.KeypadEnter:
                    return !e.Repeat && activateFocused();
            }

            return false;
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            switch (e.Action)
            {
                case GlobalAction.Back:
                    return !e.Repeat && goBack();

                case GlobalAction.Select:
                    return !e.Repeat && activateFocused();

                case GlobalAction.SelectNext:
                    moveFocus(1);
                    return true;

                case GlobalAction.SelectPrevious:
                    moveFocus(-1);
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        // Nothing behind this view may be clicked or scrolled through it.
        protected override bool OnClick(ClickEvent e) => true;
        protected override bool OnMouseDown(MouseDownEvent e) => true;
        protected override bool OnHover(HoverEvent e) => true;
        protected override bool OnScroll(ScrollEvent e) => true;

        #endregion

        #region Running work

        private void start<T>(LocalisableString description, Func<CancellationToken, Task<T>> work, Action<T> done, bool changes = false)
        {
            if (applying || Busy)
                return;

            operation.Cancel();
            operation = new CancellationTokenSource();
            var token = operation.Token;

            Busy = true;
            applying = changes;
            showStatus(description);

            if (changes)
            {
                // Everything but Back (which ignores presses meanwhile and is never rebuilt).
                foreach (var button in this.ChildrenOfType<LibraryButton>().Where(b => b != back))
                    button.Enabled.Value = false;
            }

            Task.Run(() => work(token)).ContinueWith(task => Schedule(() =>
            {
                if (changes)
                    applying = false;

                if (token.IsCancellationRequested)
                    return;

                Busy = false;

                if (task.IsCompletedSuccessfully)
                {
                    showStatus(string.Empty);
                    done(task.GetResultSafely());
                    return;
                }

                var error = task.Exception?.GetBaseException() ?? new OperationCanceledException();

                if (error is not (CollectionSyncConflictException or CollectionRemoteException or CollectionFileException or OperationCanceledException))
                    Logger.Error(error, "Collection library operation failed");

                showHome();
                showStatus(error is IHasLocalisableMessage shown ? shown.LocalisableMessage : error.Message);
                showUndo();
            }), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        private void showStatus(LocalisableString text)
        {
            status.Text = text;

            if (!LocalisableString.IsNullOrEmpty(text))
                statusActions.Clear();
        }

        private void showPage(LibraryPage page, LocalisableString heading, Drawable content)
        {
            // Rebuilding the same page (a toggle) keeps the keyboard where it was.
            int focused = page == Page && keyboardTarget != null ? targets().IndexOf(keyboardTarget) : -1;

            Page = page;
            setFocus(null);
            textField = null;
            title.Text = heading;
            headerActions.Clear();
            footer.Clear();
            statusActions.Clear();
            body.Child = content;

            if (focused >= 0)
            {
                ScheduleAfterChildren(() => ScheduleAfterChildren(() =>
                {
                    var all = targets();

                    if (Page == page && keyboardTarget == null && all.Count > 0)
                        setFocus(all[Math.Min(focused, all.Count - 1)]);
                }));
            }
        }

        #endregion

        #region Home

        private void showHome(bool keepStatus = false)
        {
            LocalisableString message = status.Text;

            importPlan = null;
            session = null;
            SyncPlan = null;
            confirmingUnlink = false;

            collections = library.LocalCollections();

            var links = currentLinks();

            if (selected == null || collections.All(c => c.Id != selected))
            {
                var linked = detail == null ? null : links.FirstOrDefault(l => l.OnlineId == detail.Id && collections.Any(c => c.Id == l.LocalId));
                selected = linked?.LocalId ?? (detail == null ? collections.FirstOrDefault()?.Id : null);
            }

            var list = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
            };
            var side = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            sidePanel = side;

            var searchBox = new SearchTextBox
            {
                RelativeSizeAxes = Axes.X,
                HoldFocus = false,
                PlaceholderText = ScosuCollectionLibraryStrings.Search,
            };
            textField = searchBox;

            showPage(LibraryPage.Home, ScosuCollectionLibraryStrings.CollectionLibrary, new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ColumnDimensions = new[] { new Dimension(GridSizeMode.Relative, 0.42f), new Dimension() },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Right = 12 },
                                    Children = new Drawable[]
                                    {
                                        searchBox,
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding { Top = 48 },
                                            Child = new OsuScrollContainer { RelativeSizeAxes = Axes.Both, Child = list },
                                        },
                                    }
                                },
                                new OsuScrollContainer { RelativeSizeAxes = Axes.Both, Child = side },
                            }
                        }
                    }
                }
            });

            headerActions.Add(new LibraryButton(ScosuCollectionLibraryStrings.ImportFile, LibraryButton.Style.Primary) { Width = 110, Action = showFileChooser });
            var exportAll = new LibraryButton(ScosuCollectionLibraryStrings.ExportAll) { Width = 100, Action = () => export(collections.Select(c => c.Id).ToList(), CollectionFileFormat.Osdb) };
            exportAll.Enabled.Value = collections.Count > 0;
            headerActions.Add(exportAll);

            searchBox.Current.Value = search;
            searchBox.Current.BindValueChanged(v =>
            {
                search = v.NewValue;
                rowsShown = rows_per_page;
                fillList(list, side);
            });

            fillList(list, side);
            fillSide(side);
            showUndo();

            status.Text = keepStatus ? message : string.Empty;

            if (keepStatus && !LocalisableString.IsNullOrEmpty(message))
                showUndo();
        }

        private IReadOnlyList<CollectionLink> currentLinks()
            => library.Remote.Account is CollectionAccount account ? library.Links.ForAccount(account) : Array.Empty<CollectionLink>();

        private void fillList(FillFlowContainer list, FillFlowContainer side)
        {
            list.Clear();

            var links = currentLinks().ToDictionary(l => l.LocalId);
            var matches = collections.Where(c => c.Name.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();

            if (matches.Count == 0)
            {
                list.Add(note(collections.Count == 0
                    ? ScosuCollectionLibraryStrings.Empty
                    : ScosuCollectionLibraryStrings.NoMatches));
                return;
            }

            foreach (var collection in matches.Take(rowsShown))
            {
                links.TryGetValue(collection.Id, out var link);
                LocalisableString maps = ScosuImportStrings.MapsCount(collection.Hashes.Count);
                LocalisableString state = link == null ? string.Empty : link.Unavailable ? ScosuCollectionLibraryStrings.Unavailable : link.AutoUpdate ? ScosuCollectionLibraryStrings.AutoUpdating : ScosuCollectionLibraryStrings.Linked;
                var id = collection.Id;

                list.Add(row(collection.Name, link == null ? maps : LocalisableString.Interpolate($@"{maps} · {state}"), () =>
                {
                    selected = id;
                    confirmingUnlink = false;
                    setFocus(null);

                    foreach (var other in list.Children.OfType<LibraryRow>())
                        other.Selected = other.CollectionId == id;

                    fillSide(side);
                }, id));
            }

            if (matches.Count > rowsShown)
            {
                list.Add(new LibraryButton(ScosuCollectionLibraryStrings.ShowMore)
                {
                    RelativeSizeAxes = Axes.X,
                    Action = () =>
                    {
                        rowsShown += rows_per_page;
                        fillList(list, side);
                    }
                });
            }
        }

        private LibraryRow row(string name, LocalisableString caption, Action action, Guid id) => new LibraryRow(name, caption, colourProvider)
        {
            CollectionId = id,
            Selected = id == selected,
            Action = action,
        };

        /// <summary>
        /// A collection in the list.
        /// </summary>
        public partial class LibraryRow : LibraryButton
        {
            public Guid CollectionId { get; init; }

            public LibraryRow(string name, LocalisableString caption, OverlayColourProvider colourProvider)
                : base(name, Style.Row, new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 10, Vertical = 6 },
                    Children = new Drawable[]
                    {
                        new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = name, Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold) },
                        new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = caption, Font = OsuFont.GetFont(size: 12), Colour = colourProvider.Content2 },
                    }
                })
            {
                RelativeSizeAxes = Axes.X;
                Height = 44;
            }
        }

        private void fillSide(FillFlowContainer side)
        {
            side.Clear();

            var account = library.Remote.Account;
            var links = currentLinks();
            var local = collections.FirstOrDefault(c => c.Id == selected);
            var link = links.FirstOrDefault(l => l.LocalId == local?.Id);

            if (detail != null && link?.OnlineId != detail.Id)
            {
                side.Add(heading(detail.Name));
                side.Add(owner(detail));
                side.Add(note(ScosuCollectionLibraryStrings.OnlineMaps(detail.BeatmapCount)));

                if (account == null)
                    side.Add(note(ScosuCollectionLibraryStrings.SignIn));

                var linkedElsewhere = links.FirstOrDefault(l => l.OnlineId == detail.Id && collections.Any(c => c.Id == l.LocalId));

                var save = action(linkedElsewhere != null ? ScosuCollectionLibraryStrings.ShowTheSavedCopy : ScosuCollectionLibraryStrings.SaveToThisDevice, LibraryButton.Style.Primary, () =>
                {
                    if (linkedElsewhere != null)
                    {
                        selected = linkedElsewhere.LocalId;
                        showHome();
                    }
                    else
                        openSync(null, detail.Id);
                });
                save.Enabled.Value = account != null;
                side.Add(save);
            }

            if (local == null)
                return;

            if (side.Count > 0)
                side.Add(new Box { RelativeSizeAxes = Axes.X, Height = 2, Colour = colourProvider.Background3 });

            int missing = installed == null ? 0 : local.Hashes.Count(h => !installed.Contains(h));

            side.Add(heading(local.Name));
            side.Add(note(missing > 0 ? ScosuCollectionLibraryStrings.LocalMissing(local.Hashes.Count, missing) : ScosuCollectionLibraryStrings.LocalMaps(local.Hashes.Count)));

            if (link != null)
            {
                bool owned = link.IsOwned;
                side.Add(note(owned ? ScosuCollectionLibraryStrings.Owned(link.OnlineName) : ScosuCollectionLibraryStrings.SavedFrom(link.OnlineName)));

                if (!owned)
                    side.Add(owner(new APIBeatmapCollection { OwnerId = link.OwnerId, OwnerName = link.OwnerName }));

                if (link.LastSynced != null)
                    side.Add(note(ScosuCollectionLibraryStrings.LastSync(ScosuTextFormatting.ShortDateTime(link.LastSynced.Value.LocalDateTime))));

                if (link.Unavailable)
                    side.Add(note(ScosuCollectionLibraryStrings.OfflineCopy));

                side.Add(action(ScosuCollectionLibraryStrings.ReviewSync, LibraryButton.Style.Primary, () => openSync(local.Id, link.OnlineId)));

                var auto = action(link.AutoUpdate ? ScosuCollectionLibraryStrings.AutoUpdateOn : ScosuCollectionLibraryStrings.AutoUpdateOff, LibraryButton.Style.Normal, () =>
                {
                    library.SetAutoUpdate(local.Id, !link.AutoUpdate);
                    showHome();
                });
                auto.Selected = link.AutoUpdate;
                side.Add(auto);
                side.Add(note(ScosuCollectionLibraryStrings.AutoUpdateHint));
            }
            else
            {
                var publish = action(ScosuCollectionLibraryStrings.PublishPrivately, LibraryButton.Style.Primary, () => openSync(local.Id, null));
                publish.Enabled.Value = account != null && local.Hashes.Count > 0;
                side.Add(publish);
                side.Add(note(account == null ? ScosuCollectionLibraryStrings.SignInToPublish : ScosuCollectionLibraryStrings.PublishHint));
            }

            side.Add(action(ScosuCollectionLibraryStrings.ExportOsdb, LibraryButton.Style.Normal, () => export(new[] { local.Id }, CollectionFileFormat.Osdb)));
            side.Add(action(ScosuCollectionLibraryStrings.ExportStable, LibraryButton.Style.Normal, () => export(new[] { local.Id }, CollectionFileFormat.Stable)));

            if (link != null)
            {
                side.Add(action(confirmingUnlink ? ScosuCollectionLibraryStrings.ConfirmUnlink : ScosuCollectionLibraryStrings.Unlink, LibraryButton.Style.Normal, () =>
                {
                    if (confirmingUnlink)
                    {
                        library.Unlink(local.Id);
                        showHome();
                    }
                    else
                    {
                        confirmingUnlink = true;
                        fillSide(side);
                        setFocus(null);
                    }
                }));
            }
        }

        private void showUndo()
        {
            statusActions.Clear();

            if (library.LastChange is not UndoRecord change)
                return;

            statusActions.Child = new LibraryButton(change.UndoText)
            {
                RelativeSizeAxes = Axes.Y,
                Height = 1,
                Width = 300,
                Action = () => start(ScosuCollectionLibraryStrings.Undoing, _ => library.UndoAsync(), undone =>
                {
                    showHome();
                    status.Text = undone ?? string.Empty;
                }, changes: true),
            };
        }

        private void export(IReadOnlyList<Guid> ids, CollectionFileFormat format)
            => start(ScosuCollectionLibraryStrings.Exporting, _ => library.ExportAsync(ids, format, exportStorage), name =>
            {
                showHome();
                status.Text = ScosuCollectionLibraryStrings.Exported(name);
                statusActions.Child = new LibraryButton(ScosuCollectionLibraryStrings.ShowFile)
                {
                    RelativeSizeAxes = Axes.Y,
                    Height = 1,
                    Width = 110,
                    Action = () => exportStorage.PresentFileExternally(name),
                };
            });

        #endregion

        #region Import

        private void showFileChooser() => showFileChooser(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ScosuCollectionLibraryStrings.StableLocation);

        private void showFileChooser(string directory, LocalisableString hint)
        {
            var path = new OsuTextBox
            {
                RelativeSizeAxes = Axes.X,
                PlaceholderText = ScosuCollectionLibraryStrings.PathPlaceholder,
            };
            path.OnCommit += (_, _) =>
            {
                string chosen = path.Text.Trim().Trim('"');

                if (chosen.Length > 0)
                    ImportFile(chosen);
            };

            var selector = new OsuFileSelector(string.IsNullOrEmpty(directory) ? null : directory, validFileExtensions: new[] { CollectionFile.EXTENSION_STABLE, CollectionFile.EXTENSION_OSDB })
            {
                RelativeSizeAxes = Axes.Both,
            };
            selector.CurrentFile.BindValueChanged(f =>
            {
                if (f.NewValue != null)
                    ImportFile(f.NewValue.FullName);
            });

            showPage(LibraryPage.ChooseFile, ScosuCollectionLibraryStrings.ChooseACollectionFile, new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    path,
                    new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Top = 48 }, Child = selector },
                }
            });

            showStatus(hint);
            textField = path;

            headerActions.Add(new LibraryButton(ScosuCollectionLibraryStrings.RecoverABackup)
            {
                Width = 150,
                Action = () => showFileChooser(library.Backups.Storage.GetFullPath(string.Empty),
                    ScosuCollectionLibraryStrings.BackupHint),
            });

            Schedule(() => GetContainingFocusManager()?.ChangeFocus(path));
        }

        /// <summary>
        /// Reads a collection file and shows what importing it would do. Nothing changes until confirmed.
        /// </summary>
        public void ImportFile(string path) => start(ScosuCollectionLibraryStrings.Reading(Path.GetFileName(path)), token => library.PlanImportAsync(path, token), plan =>
        {
            importPlan = plan;
            rowsShown = rows_per_page;
            showImportPreview();
        });

        private void showImportPreview()
        {
            var plan = importPlan!;
            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Padding = new MarginPadding { Right = 14 },
            };

            content.Add(tiles(
                new LibraryStatTile(ScosuCollectionLibraryStrings.NewMaps, plan.NewMaps, colours.Green1),
                new LibraryStatTile(ScosuCollectionLibraryStrings.AlreadyHere, plan.PresentMaps),
                new LibraryStatTile(ScosuCollectionLibraryStrings.MissingStat, plan.UnresolvedMaps, colours.Orange1),
                new LibraryStatTile(ScosuCollectionLibraryStrings.Conflicts, plan.Conflicts, colours.Yellow)));

            content.Add(note(ScosuCollectionLibraryStrings.PreviewHint));

            if (plan.Duplicates + plan.InvalidEntries > 0)
                content.Add(note(ScosuCollectionLibraryStrings.Skipping(plan.Duplicates, plan.InvalidEntries)));

            if (plan.Conflicts > 0)
            {
                var allConflicts = plan.Items.Where(i => i.Status == ImportStatus.Conflict).ToList();

                content.Add(action(ScosuCollectionLibraryStrings.ConflictsChoice(plan.Conflicts, describe(allConflicts[0].Action)), LibraryButton.Style.Normal, () =>
                {
                    allConflicts[0].CycleAction();

                    foreach (var item in allConflicts)
                        item.Action = allConflicts[0].Action;

                    showImportPreview();
                }));
            }

            // Conflicts first: they're what needs a decision.
            foreach (var item in plan.Items.OrderByDescending(i => i.Status == ImportStatus.Conflict).Take(rowsShown))
                content.Add(importRow(item));

            if (plan.Items.Count > rowsShown)
            {
                content.Add(action(ScosuCollectionLibraryStrings.ShowMoreCount(plan.Items.Count - rowsShown), LibraryButton.Style.Normal, () =>
                {
                    rowsShown += rows_per_page;
                    showImportPreview();
                }));
            }

            var unimportable = plan.Items.SelectMany(i => i.Unimportable).ToList();

            if (unimportable.Count > 0)
                content.Add(new LibraryMapList(ScosuCollectionLibraryStrings.Unimportable, unimportable.Select(b => b.DisplayName), unimportable.Count, colours.Orange1));

            var missing = plan.Items.SelectMany(i => i.Unresolved);
            int missingCount = plan.Items.Sum(i => i.Unresolved.Count);

            if (missingCount > 0)
                content.Add(new LibraryMapList(ScosuCollectionLibraryStrings.NotInstalled, missing.Select(b => b.DisplayName), missingCount, colours.Orange1));

            showPage(LibraryPage.ImportPreview, ScosuCollectionLibraryStrings.ReviewImport, new OsuScrollContainer { RelativeSizeAxes = Axes.Both, Child = content });

            var apply = new LibraryButton(plan.HasChanges ? ScosuCollectionLibraryStrings.ImportChanges : ScosuCollectionLibraryStrings.NothingToImport, LibraryButton.Style.Primary) { Width = 170, RelativeSizeAxes = Axes.Y, Height = 1 };
            apply.Action = () => start(ScosuCollectionLibraryStrings.Importing, _ => library.ApplyImportAsync(plan), applied =>
            {
                showHome();
                showStatus(ScosuCollectionLibraryStrings.Imported(ScosuImportStrings.MapsCount(applied.Sum(a => a.Added.Count)), applied.Count));
                showUndo();
            }, changes: true);
            apply.Enabled.Value = plan.HasChanges;

            footer.Child = footerButtons(apply);
        }

        private static LocalisableString describe(ImportAction action) => action switch
        {
            ImportAction.Merge => ScosuCollectionLibraryStrings.Merge,
            ImportAction.Create => ScosuCollectionLibraryStrings.KeepBoth,
            _ => ScosuCollectionLibraryStrings.Skip,
        };

        private Drawable importRow(ImportPlanItem item)
        {
            LocalisableString state = item.Status switch
            {
                ImportStatus.New => ScosuCollectionLibraryStrings.NewCollection(item.Beatmaps.Count),
                ImportStatus.AlreadyPresent => ScosuCollectionLibraryStrings.ExistingCollection(item.PresentCount),
                _ => ScosuCollectionLibraryStrings.Conflict(item.NewBeatmaps.Count, item.PresentCount),
            };

            if (item.Unresolved.Count + item.Unimportable.Count > 0)
                state = ScosuCollectionLibraryStrings.Missing(state, item.Unresolved.Count + item.Unimportable.Count);

            LocalisableString label = item.Action == ImportAction.Create && item.Status == ImportStatus.New ? ScosuCollectionLibraryStrings.Add : describe(item.Action);

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 42,
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Right = 120 },
                        Child = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Children = new Drawable[]
                            {
                                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = item.Name, Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold) },
                                new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Text = state,
                                    Font = OsuFont.GetFont(size: 12),
                                    Colour = item.Status == ImportStatus.Conflict ? colours.Yellow : colourProvider.Content2,
                                },
                            }
                        }
                    },
                    new LibraryButton(label)
                    {
                        Width = 110,
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        Action = () =>
                        {
                            item.CycleAction();
                            showImportPreview();
                        }
                    },
                }
            };
        }

        #endregion

        #region Sync

        private void openSync(Guid? localId, long? onlineId)
            => start(ScosuCollectionLibraryStrings.Comparing, token => library.OpenAsync(localId, onlineId, token), opened =>
            {
                session = opened;
                applyRemovals = false;
                direction = SyncDirection.Both;
                showSyncPreview();
            });

        private void showSyncPreview()
        {
            var current = session!;

            var choices = !current.CanPush ? new SyncChoices(true, false, applyRemovals)
                : new SyncChoices(direction != SyncDirection.Upload, direction != SyncDirection.Download, applyRemovals);

            var plan = SyncPlan = current.Plan(choices);

            bool publishing = current.IsPublish;
            bool saving = current.Local == null;
            LocalisableString heading_ = publishing ? ScosuCollectionLibraryStrings.PublishPrivately : saving ? ScosuCollectionLibraryStrings.SaveToThisDevice : ScosuCollectionLibraryStrings.ReviewSync;

            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Padding = new MarginPadding { Right = 14 },
            };

            content.Add(heading(current.Name));

            // Someone else's collection can't be changed from here, so only their removals need a decision.
            int conflicts = current.CanPush ? plan.Conflicts : plan.RemovedOnline.Count;
            int unresolved = current.CanPush ? plan.Unresolved + plan.OverLimit.Count : plan.UnresolvedOnline.Count;

            var summary = new List<LibraryStatTile>();

            if (!publishing)
                summary.Add(new LibraryStatTile(ScosuCollectionLibraryStrings.NewHere, plan.Choices.Pull ? plan.AddHere.Count : 0, colours.Green1));
            if (current.CanPush)
                summary.Add(new LibraryStatTile(publishing ? ScosuCollectionLibraryStrings.ToUpload : ScosuCollectionLibraryStrings.NewOnline, plan.Choices.Push ? plan.AddOnline.Count : 0, colours.Green1));
            if (!publishing)
                summary.Add(new LibraryStatTile(ScosuCollectionLibraryStrings.AlreadyPresent, plan.Unchanged));

            summary.Add(new LibraryStatTile(ScosuCollectionLibraryStrings.Unresolved, unresolved, colours.Orange1));

            if (!publishing)
                summary.Add(new LibraryStatTile(ScosuCollectionLibraryStrings.Conflicts, conflicts, colours.Yellow));

            content.Add(tiles(summary.ToArray()));

            if (publishing)
                content.Add(note(ScosuCollectionLibraryStrings.PrivateHint));
            else if (!current.CanPush)
                content.Add(note(ScosuCollectionLibraryStrings.ReadOnlyHint));
            else
            {
                content.Add(action(direction switch { SyncDirection.Both => ScosuCollectionLibraryStrings.BothWays, SyncDirection.Download => ScosuCollectionLibraryStrings.DownloadOnly, _ => ScosuCollectionLibraryStrings.UploadOnly },
                    LibraryButton.Style.Normal, () =>
                    {
                        direction = (SyncDirection)(((int)direction + 1) % 3);
                        showSyncPreview();
                    }));
            }

            // A saved copy never overwrites a same-named collection unless asked to merge into it.
            var namesake = current.IsPublish ? null : collections.FirstOrDefault(c => c.Name == current.Name && currentLinks().All(l => l.LocalId != c.Id));

            if (namesake != null && current.Link == null)
            {
                content.Add(note(saving
                    ? ScosuCollectionLibraryStrings.DuplicateName(current.Name)
                    : ScosuCollectionLibraryStrings.MergeHint(current.Name)));

                long onlineId = current.Online!.Id;
                content.Add(action(saving ? ScosuCollectionLibraryStrings.MergeInstead : ScosuCollectionLibraryStrings.SaveInstead, LibraryButton.Style.Normal,
                    () => openSync(saving ? namesake.Id : null, onlineId)));
            }

            if (conflicts > 0)
            {
                content.Add(note(ScosuCollectionLibraryStrings.ConflictHint));

                var removals = action(applyRemovals ? ScosuCollectionLibraryStrings.RemovalsOn : ScosuCollectionLibraryStrings.RemovalsOff, LibraryButton.Style.Normal, () =>
                {
                    applyRemovals = !applyRemovals;
                    showSyncPreview();
                });
                removals.Selected = applyRemovals;
                content.Add(removals);
            }

            void list(LocalisableString label, IReadOnlyList<SyncEntry> entries, Colour4 accent)
            {
                if (entries.Count > 0)
                    content.Add(new LibraryMapList(label, entries.Select(e => e.DisplayName), entries.Count, accent));
            }

            if (plan.Choices.Pull)
                list(ScosuCollectionLibraryStrings.WillBeAddedHere, plan.AddHere, colours.Green1);

            if (plan.Choices.Push)
                list(publishing ? ScosuCollectionLibraryStrings.WillBeUploaded : ScosuCollectionLibraryStrings.WillBeAddedOnline, plan.AddOnline, colours.Green1);

            list(applyRemovals && plan.Choices.Pull ? ScosuCollectionLibraryStrings.RemoveHere : ScosuCollectionLibraryStrings.KeepHere, plan.RemovedOnline, colours.Yellow);
            list(ScosuCollectionLibraryStrings.UnresolvedOnline, plan.UnresolvedOnline, colours.Orange1);

            if (current.CanPush)
            {
                list(applyRemovals && plan.Choices.Push ? ScosuCollectionLibraryStrings.RemoveOnline : ScosuCollectionLibraryStrings.KeepOnline, plan.RemovedHere, colours.Yellow);
                list(ScosuCollectionLibraryStrings.UnresolvedHere, plan.UnresolvedHere, colours.Orange1);
            }
            list(ScosuCollectionLibraryStrings.OverLimit(APIBeatmapCollection.MAX_BEATMAPS), plan.OverLimit, colours.Orange1);

            showPage(LibraryPage.SyncPreview, heading_, new OsuScrollContainer { RelativeSizeAxes = Axes.Both, Child = content });

            bool changes = plan.ChangesHere || plan.ChangesOnline || publishing || saving;
            LocalisableString label = publishing ? ScosuCollectionLibraryStrings.PublishPrivately
                : saving ? ScosuCollectionLibraryStrings.Save
                : changes ? ScosuCollectionLibraryStrings.ApplyChanges
                : current.Link == null ? ScosuCollectionLibraryStrings.LinkThem : ScosuCollectionLibraryStrings.UpToDate;

            var apply = new LibraryButton(label, LibraryButton.Style.Primary) { Width = 170, RelativeSizeAxes = Axes.Y, Height = 1 };
            apply.Action = () => start(publishing ? ScosuCollectionLibraryStrings.Publishing : ScosuCollectionLibraryStrings.Syncing, _ => library.ApplyAsync(current, plan), outcome =>
            {
                selected = outcome.LocalId;
                showHome();
                showStatus(publishing
                    ? ScosuCollectionLibraryStrings.Published(outcome.AddedOnline)
                    : ScosuCollectionLibraryStrings.Synced(outcome.AddedHere, outcome.RemovedHere, outcome.AddedOnline, outcome.RemovedOnline));
                showUndo();

                if (outcome.AddedOnline + outcome.RemovedOnline > 0 || publishing)
                    refresh?.Invoke();
            }, changes: true);
            apply.Enabled.Value = changes || current.Link == null;

            footer.Child = footerButtons(apply);
        }

        #endregion

        #region Layout helpers

        private Drawable footerButtons(LibraryButton primary) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.Y,
            AutoSizeAxes = Axes.X,
            Spacing = new Vector2(8, 0),
            Children = new Drawable[]
            {
                new LibraryButton(ScosuCollectionLibraryStrings.Cancel) { Width = 100, RelativeSizeAxes = Axes.Y, Height = 1, Action = () => goBack() },
                primary,
            }
        };

        private static Drawable tiles(params LibraryStatTile[] items) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(8),
            Children = items,
        };

        private static LibraryButton action(LocalisableString label, LibraryButton.Style style, Action onClick) => new LibraryButton(label, style)
        {
            RelativeSizeAxes = Axes.X,
            Action = onClick,
        };

        // The browser's square avatar and name, wrapped so its own anchoring can't disturb the column.
        private Drawable owner(APIBeatmapCollection collection) => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 20,
            Child = DrawableOnlineCollectionCard.CreateOwner(collection, colourProvider),
        };

        private static Drawable heading(LocalisableString text) => new TruncatingSpriteText
        {
            RelativeSizeAxes = Axes.X,
            Text = text,
            Font = OsuFont.GetFont(size: 18, weight: FontWeight.Bold),
        };

        private static Drawable note(LocalisableString text) => new OsuTextFlowContainer(s => s.Font = OsuFont.GetFont(size: 13))
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Text = text,
        };

        #endregion

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            operation.Cancel();
        }
    }
}
