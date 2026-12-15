// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// User-facing strings for online beatmap collections (a scosu server feature).
    /// Distinct from local <see cref="Collections.BeatmapCollection"/>.
    /// </summary>
    public static class OnlineBeatmapCollectionStrings
    {
        public static LocalisableString Title => @"Online collections";
        public static LocalisableString Subtitle => @"Shareable beatmap collections hosted on scosu";

        public static LocalisableString FooterButton => @"Online collections";
        public static LocalisableString MenuViewForDifficulty => @"Online collections";
        public static LocalisableString MenuAddToCollection => @"Add to online collection...";

        public static LocalisableString TabBrowse => @"Browse";
        public static LocalisableString TabMine => @"My collections";
        public static LocalisableString TabThisDifficulty => @"This difficulty";

        public static LocalisableString SearchPlaceholder => @"Search public collections...";
        public static LocalisableString SearchBeatmapsPlaceholder => @"Search installed beatmaps by title, artist, difficulty or mapper...";

        public static LocalisableString CreateNew => @"New collection";
        public static LocalisableString AddCurrentDifficulty => @"Add current difficulty";
        public static LocalisableString AddBeatmap => @"Add beatmaps";
        public static LocalisableString Add => @"Add";
        public static LocalisableString Added => @"Added";
        public static LocalisableString Remove => @"Remove";
        public static LocalisableString Edit => @"Edit";
        public static LocalisableString Delete => @"Delete";
        public static LocalisableString CopyShareLink => @"Copy link";
        public static LocalisableString LinkCopied => @"Copied!";
        public static LocalisableString Back => @"Back";
        public static LocalisableString Done => @"Done";
        public static LocalisableString Cancel => @"Cancel";
        public static LocalisableString Save => @"Save";
        public static LocalisableString Create => @"Create";
        public static LocalisableString Retry => @"Retry";
        public static LocalisableString SignIn => @"Sign in";
        public static LocalisableString LoadMore => @"Load more";
        public static LocalisableString Open => @"Open";
        public static LocalisableString Download => @"Download";
        public static LocalisableString Installed => @"Installed";
        public static LocalisableString NotInstalled => @"Not installed";

        public static LocalisableString Public => @"Public";
        public static LocalisableString Private => @"Private";
        public static LocalisableString Full => @"Full";

        public static LocalisableString OwnerBy(string ownerName) => LocalisableString.Interpolate($@"by {ownerName}");
        public static LocalisableString BeatmapCount(int count) => count == 1 ? @"1 beatmap" : LocalisableString.Interpolate($@"{count} beatmaps");
        public static LocalisableString BeatmapCountOfMax(int count) => LocalisableString.Interpolate($@"{count} / {APIBeatmapCollection.MAX_BEATMAPS} beatmaps");
        public static LocalisableString CurrentDifficultyContext(string description) => LocalisableString.Interpolate($@"Selected: {description}");
        public static LocalisableString CharacterCount(int current, int max) => LocalisableString.Interpolate($@"{current} / {max}");

        // Status / empty / error states
        public static LocalisableString Loading => @"Loading collections...";
        public static LocalisableString LoadingDetail => @"Loading collection...";
        public static LocalisableString EmptyBrowse => @"No public online collections yet.";
        public static LocalisableString EmptyBrowseSearch(string query) => LocalisableString.Interpolate($@"No public collections matching ""{query}"".");
        public static LocalisableString EmptyMine => @"You haven't created any online collections yet.";
        public static LocalisableString EmptyDifficulty => @"No online collections contain this difficulty yet.";
        public static LocalisableString EmptyCollectionBeatmaps => @"This collection has no beatmaps yet.";
        public static LocalisableString LoggedOutBrowse => @"Sign in to browse online collections.";
        public static LocalisableString LoggedOutMine => @"Sign in to view and manage your online collections.";
        public static LocalisableString LoggedOutDifficulty => @"Sign in to view online collections for this difficulty.";
        public static LocalisableString NoDifficultySelected => @"Select a beatmap in song select to see online collections containing it.";
        public static LocalisableString LocalOnlyDifficulty => @"This difficulty does not have an online ID, so it cannot be in online collections.";
        public static LocalisableString LoadFailed => @"Could not load online collections.";
        public static LocalisableString DetailLoadFailed => @"Could not load this collection.";
        public static LocalisableString ActionFailed => @"Request failed. Please try again.";
        public static LocalisableString CollectionFullHint => LocalisableString.Interpolate($@"This collection has reached the limit of {APIBeatmapCollection.MAX_BEATMAPS} beatmaps.");

        // Editor
        public static LocalisableString CreateTitle => @"Create online collection";
        public static LocalisableString EditTitle => @"Edit online collection";
        public static LocalisableString NameLabel => @"Name";
        public static LocalisableString NamePlaceholder => @"e.g. Tech maps, Stream practice...";
        public static LocalisableString DescriptionLabel => @"Description (optional)";
        public static LocalisableString DescriptionPlaceholder => @"What is this collection about?";
        public static LocalisableString MakePublicLabel => @"Make collection public";
        public static LocalisableString VisibilityHint => @"Private by default. Public collections can be searched by anyone and shared by link.";
        public static LocalisableString IncludeCurrentDifficulty(string description) => LocalisableString.Interpolate($@"Include selected difficulty: {description}");
        public static LocalisableString NameRequiredError => LocalisableString.Interpolate($@"Name must be 1–{APIBeatmapCollection.MAX_NAME_LENGTH} characters.");
        public static LocalisableString DescriptionTooLongError => LocalisableString.Interpolate($@"Description must be at most {APIBeatmapCollection.MAX_DESCRIPTION_LENGTH} characters.");

        // Quick add
        public static LocalisableString QuickAddTitle => @"Add to online collection";
        public static LocalisableString QuickAddCreateNew => @"Create new collection with this difficulty";
        public static LocalisableString QuickAddEmpty => @"You don't have any online collections yet. Create one above to add this difficulty.";

        // Beatmap picker
        public static LocalisableString PickerTitle(string collectionName) => LocalisableString.Interpolate($@"Add beatmaps to {collectionName}");
        public static LocalisableString PickerEmpty => @"No installed online beatmaps match your search.";

        // Delete dialog
        public static LocalisableString DeleteHeader(string name) => LocalisableString.Interpolate($@"Delete ""{name}""?");
        public static LocalisableString DeleteBody => @"This permanently deletes the online collection for everyone. Your local beatmaps will not be affected.";
        public static LocalisableString DeleteConfirm => @"Delete collection";
    }
}
