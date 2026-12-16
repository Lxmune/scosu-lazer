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

        public string StatusText => status.Text.ToString();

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
                                            back = new LibraryButton("Back") { Width = 70, Action = () => goBack() },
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
                showStatus("Cancelled. Nothing was changed.");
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

        private void start<T>(string description, Func<CancellationToken, Task<T>> work, Action<T> done, bool changes = false)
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
                showStatus(error.Message);
                showUndo();
            }), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        private void showStatus(string text)
        {
            status.Text = text;

            if (!string.IsNullOrEmpty(text))
                statusActions.Clear();
        }

        private void showPage(LibraryPage page, string heading, Drawable content)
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
            string message = status.Text.ToString();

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
                PlaceholderText = "Filter your collections (Ctrl+F)",
            };
            textField = searchBox;

            showPage(LibraryPage.Home, "Collection library", new Container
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

            headerActions.Add(new LibraryButton("Import file", LibraryButton.Style.Primary) { Width = 110, Action = showFileChooser });
            var exportAll = new LibraryButton("Export all") { Width = 100, Action = () => export(collections.Select(c => c.Id).ToList(), CollectionFileFormat.Osdb) };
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

            if (keepStatus && message.Length > 0)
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
                    ? "No collections on this device yet. Import a collection.db or .osdb file, or save one from online."
                    : "No collection matches."));
                return;
            }

            foreach (var collection in matches.Take(rowsShown))
            {
                links.TryGetValue(collection.Id, out var link);
                string state = link == null ? string.Empty : link.Unavailable ? " · online copy unavailable" : link.AutoUpdate ? " · keeps updated" : " · linked";
                var id = collection.Id;

                list.Add(row(collection.Name, $"{OnlineBeatmapCollectionStrings.Plural(collection.Hashes.Count, @"map")}{state}", () =>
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
                list.Add(new LibraryButton("Show more")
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

        private LibraryRow row(string name, string caption, Action action, Guid id) => new LibraryRow(name, caption, colourProvider)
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

            public LibraryRow(string name, string caption, OverlayColourProvider colourProvider)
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
                side.Add(note($"Online collection · {OnlineBeatmapCollectionStrings.Plural(detail.BeatmapCount, @"map")}"));

                if (account == null)
                    side.Add(note("Sign in to save or sync online collections."));

                var linkedElsewhere = links.FirstOrDefault(l => l.OnlineId == detail.Id && collections.Any(c => c.Id == l.LocalId));

                var save = action(linkedElsewhere != null ? "Show the saved copy" : "Save to this device", LibraryButton.Style.Primary, () =>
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
            side.Add(note($"On this device · {OnlineBeatmapCollectionStrings.Plural(local.Hashes.Count, @"map")}" + (missing > 0 ? $" · {missing:N0} not installed" : string.Empty)));

            if (link != null)
            {
                bool owned = link.IsOwned;
                side.Add(note(owned ? $"Linked to your online collection \"{link.OnlineName}\"." : $"Saved from \"{link.OnlineName}\" by"));

                if (!owned)
                    side.Add(owner(new APIBeatmapCollection { OwnerId = link.OwnerId, OwnerName = link.OwnerName }));

                if (link.LastSynced != null)
                    // Some cultures separate AM/PM with a narrow space the game's fonts lack.
                    side.Add(note($"Last synced {link.LastSynced.Value.LocalDateTime:g}".Replace('\u202f', ' ')));

                if (link.Unavailable)
                    side.Add(note("The online collection was deleted or made private. Your copy is kept."));

                side.Add(action("Review sync", LibraryButton.Style.Primary, () => openSync(local.Id, link.OnlineId)));

                var auto = action($"Keep this device updated: {(link.AutoUpdate ? "On" : "Off")}", LibraryButton.Style.Normal, () =>
                {
                    library.SetAutoUpdate(local.Id, !link.AutoUpdate);
                    showHome();
                });
                auto.Selected = link.AutoUpdate;
                side.Add(auto);
                side.Add(note("Automatically appends maps added online. Never removes or uploads anything."));
            }
            else
            {
                var publish = action("Publish privately", LibraryButton.Style.Primary, () => openSync(local.Id, null));
                publish.Enabled.Value = account != null && local.Hashes.Count > 0;
                side.Add(publish);
                side.Add(note(account == null ? "Sign in to publish collections." : "Only you will see it until you choose to make it public."));
            }

            side.Add(action("Export .osdb (to share)", LibraryButton.Style.Normal, () => export(new[] { local.Id }, CollectionFileFormat.Osdb)));
            side.Add(action("Export collection.db (osu!stable)", LibraryButton.Style.Normal, () => export(new[] { local.Id }, CollectionFileFormat.Stable)));

            if (link != null)
            {
                side.Add(action(confirmingUnlink ? "Press again to unlink" : "Unlink (keeps both copies)", LibraryButton.Style.Normal, () =>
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

            statusActions.Child = new LibraryButton($"Undo {change.Description}")
            {
                RelativeSizeAxes = Axes.Y,
                Height = 1,
                Width = 300,
                Action = () => start("Undoing…", _ => library.UndoAsync(), undone =>
                {
                    showHome();
                    status.Text = $"Undid the {undone} on this device.";
                }, changes: true),
            };
        }

        private void export(IReadOnlyList<Guid> ids, CollectionFileFormat format)
            => start("Exporting…", _ => library.ExportAsync(ids, format, exportStorage), name =>
            {
                showHome();
                status.Text = $"Exported {name} to the exports folder.";
                statusActions.Child = new LibraryButton("Show file")
                {
                    RelativeSizeAxes = Axes.Y,
                    Height = 1,
                    Width = 110,
                    Action = () => exportStorage.PresentFileExternally(name),
                };
            });

        #endregion

        #region Import

        private void showFileChooser() => showFileChooser(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "osu!stable keeps collection.db in its installation folder.");

        private void showFileChooser(string directory, string hint)
        {
            var path = new OsuTextBox
            {
                RelativeSizeAxes = Axes.X,
                PlaceholderText = "Path of a collection.db or .osdb file, then Enter (Ctrl+F)",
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

            showPage(LibraryPage.ChooseFile, "Choose a collection file", new Container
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

            headerActions.Add(new LibraryButton("Recover a backup")
            {
                Width = 150,
                Action = () => showFileChooser(library.Backups.Storage.GetFullPath(string.Empty),
                    "Copies saved before each change. Importing one brings back maps that were removed."),
            });

            Schedule(() => GetContainingFocusManager()?.ChangeFocus(path));
        }

        /// <summary>
        /// Reads a collection file and shows what importing it would do. Nothing changes until confirmed.
        /// </summary>
        public void ImportFile(string path) => start($"Reading {Path.GetFileName(path)}…", token => library.PlanImportAsync(path, token), plan =>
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
                new LibraryStatTile("new maps", plan.NewMaps, colours.Green1),
                new LibraryStatTile("already here", plan.PresentMaps),
                new LibraryStatTile("not installed", plan.UnresolvedMaps, colours.Orange1),
                new LibraryStatTile("conflicts", plan.Conflicts, colours.Yellow)));

            content.Add(note("Nothing is removed or reordered. Maps that aren't installed are kept and appear once you download them."));

            if (plan.Duplicates + plan.InvalidEntries > 0)
                content.Add(note($"Skipping {plan.Duplicates:N0} duplicate and {plan.InvalidEntries:N0} unreadable entries."));

            if (plan.Conflicts > 0)
            {
                var allConflicts = plan.Items.Where(i => i.Status == ImportStatus.Conflict).ToList();

                content.Add(action($"{(plan.Conflicts == 1 ? "The conflict" : $"All {plan.Conflicts:N0} conflicts")}: {describe(allConflicts[0].Action)}", LibraryButton.Style.Normal, () =>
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
                content.Add(action($"Show more ({plan.Items.Count - rowsShown:N0} collections)", LibraryButton.Style.Normal, () =>
                {
                    rowsShown += rows_per_page;
                    showImportPreview();
                }));
            }

            var unimportable = plan.Items.SelectMany(i => i.Unimportable).ToList();

            if (unimportable.Count > 0)
                content.Add(new LibraryMapList("Can't be imported: no hash and not installed", unimportable.Select(b => b.DisplayName), unimportable.Count, colours.Orange1));

            var missing = plan.Items.SelectMany(i => i.Unresolved);
            int missingCount = plan.Items.Sum(i => i.Unresolved.Count);

            if (missingCount > 0)
                content.Add(new LibraryMapList("Not installed", missing.Select(b => b.DisplayName), missingCount, colours.Orange1));

            showPage(LibraryPage.ImportPreview, "Review import", new OsuScrollContainer { RelativeSizeAxes = Axes.Both, Child = content });

            var apply = new LibraryButton(plan.HasChanges ? "Import changes" : "Nothing to import", LibraryButton.Style.Primary) { Width = 170, RelativeSizeAxes = Axes.Y, Height = 1 };
            apply.Action = () => start("Importing…", _ => library.ApplyImportAsync(plan), applied =>
            {
                showHome();
                showStatus($"Imported {OnlineBeatmapCollectionStrings.Plural(applied.Sum(a => a.Added.Count), @"map")} into {OnlineBeatmapCollectionStrings.Plural(applied.Count, @"collection")}.");
                showUndo();
            }, changes: true);
            apply.Enabled.Value = plan.HasChanges;

            footer.Child = footerButtons(apply);
        }

        private static string describe(ImportAction action) => action switch
        {
            ImportAction.Merge => "Merge",
            ImportAction.Create => "Keep both",
            _ => "Skip",
        };

        private Drawable importRow(ImportPlanItem item)
        {
            string state = item.Status switch
            {
                ImportStatus.New => $"New · {OnlineBeatmapCollectionStrings.Plural(item.Beatmaps.Count, @"map")}",
                ImportStatus.AlreadyPresent => $"Already here · {OnlineBeatmapCollectionStrings.Plural(item.PresentCount, @"map")}",
                _ => $"Conflict · {item.NewBeatmaps.Count:N0} new, {item.PresentCount:N0} already here",
            };

            if (item.Unresolved.Count + item.Unimportable.Count > 0)
                state += $" · {item.Unresolved.Count + item.Unimportable.Count:N0} not installed";

            string label = item.Action == ImportAction.Create && item.Status == ImportStatus.New ? "Add" : describe(item.Action);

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
            => start("Comparing…", token => library.OpenAsync(localId, onlineId, token), opened =>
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
            string heading_ = publishing ? "Publish privately" : saving ? "Save to this device" : "Review sync";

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
                summary.Add(new LibraryStatTile("new here", plan.Choices.Pull ? plan.AddHere.Count : 0, colours.Green1));
            if (current.CanPush)
                summary.Add(new LibraryStatTile(publishing ? "to upload" : "new online", plan.Choices.Push ? plan.AddOnline.Count : 0, colours.Green1));
            if (!publishing)
                summary.Add(new LibraryStatTile("already present", plan.Unchanged));

            summary.Add(new LibraryStatTile("unresolved", unresolved, colours.Orange1));

            if (!publishing)
                summary.Add(new LibraryStatTile("conflicts", conflicts, colours.Yellow));

            content.Add(tiles(summary.ToArray()));

            if (publishing)
                content.Add(note("It will be private: only you can see it until you choose to make it public."));
            else if (!current.CanPush)
                content.Add(note("This isn't your collection, so changes only come down to this device."));
            else
            {
                content.Add(action($"Direction: {direction switch { SyncDirection.Both => "Both ways", SyncDirection.Download => "Download only", _ => "Upload only" }}",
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
                    ? $"You already have a collection called \"{current.Name}\". This will be saved beside it under a numbered name."
                    : $"This adds to your existing \"{current.Name}\". Nothing in it is removed or reordered."));

                long onlineId = current.Online!.Id;
                content.Add(action(saving ? "Merge into the existing one instead" : "Save as a separate copy instead", LibraryButton.Style.Normal,
                    () => openSync(saving ? namesake.Id : null, onlineId)));
            }

            if (conflicts > 0)
            {
                content.Add(note("Conflicts are maps removed on one side since the last sync. They stay as they are unless you apply the removals."));

                var removals = action($"Apply removals: {(applyRemovals ? "On" : "Off")}", LibraryButton.Style.Normal, () =>
                {
                    applyRemovals = !applyRemovals;
                    showSyncPreview();
                });
                removals.Selected = applyRemovals;
                content.Add(removals);
            }

            void list(string label, IReadOnlyList<SyncEntry> entries, Colour4 accent)
            {
                if (entries.Count > 0)
                    content.Add(new LibraryMapList(label, entries.Select(e => e.DisplayName), entries.Count, accent));
            }

            if (plan.Choices.Pull)
                list("Will be added here", plan.AddHere, colours.Green1);

            if (plan.Choices.Push)
                list(publishing ? "Will be uploaded" : "Will be added online", plan.AddOnline, colours.Green1);

            list(applyRemovals && plan.Choices.Pull ? "Removed online: will be removed here" : "Removed online: kept here", plan.RemovedOnline, colours.Yellow);
            list("Online maps with no known file: can't be added", plan.UnresolvedOnline, colours.Orange1);

            if (current.CanPush)
            {
                list(applyRemovals && plan.Choices.Push ? "Removed here: will be removed online" : "Removed here: kept online", plan.RemovedHere, colours.Yellow);
                list("Unknown to the server: stay on this device only", plan.UnresolvedHere, colours.Orange1);
            }
            list($"Over the {APIBeatmapCollection.MAX_BEATMAPS}-map online limit: stay on this device only", plan.OverLimit, colours.Orange1);

            showPage(LibraryPage.SyncPreview, heading_, new OsuScrollContainer { RelativeSizeAxes = Axes.Both, Child = content });

            bool changes = plan.ChangesHere || plan.ChangesOnline || publishing || saving;
            string label = publishing ? "Publish privately"
                : saving ? "Save"
                : changes ? "Apply changes"
                : current.Link == null ? "Link them" : "Up to date";

            var apply = new LibraryButton(label, LibraryButton.Style.Primary) { Width = 170, RelativeSizeAxes = Axes.Y, Height = 1 };
            apply.Action = () => start(publishing ? "Publishing…" : "Syncing…", _ => library.ApplyAsync(current, plan), outcome =>
            {
                selected = outcome.LocalId;
                showHome();
                showStatus(publishing
                    ? $"Published privately with {OnlineBeatmapCollectionStrings.Plural(outcome.AddedOnline, @"map")}."
                    : $"Synced: {outcome.AddedHere:N0} added and {outcome.RemovedHere:N0} removed here, {outcome.AddedOnline:N0} added and {outcome.RemovedOnline:N0} removed online.");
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
                new LibraryButton("Cancel") { Width = 100, RelativeSizeAxes = Axes.Y, Height = 1, Action = () => goBack() },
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

        private static LibraryButton action(string label, LibraryButton.Style style, Action onClick) => new LibraryButton(label, style)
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

        private static Drawable heading(string text) => new TruncatingSpriteText
        {
            RelativeSizeAxes = Axes.X,
            Text = text,
            Font = OsuFont.GetFont(size: 18, weight: FontWeight.Bold),
        };

        private static Drawable note(string text) => new OsuTextFlowContainer(s => s.Font = OsuFont.GetFont(size: 13))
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
