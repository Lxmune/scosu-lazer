// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using osu.Framework.Localisation;
using osu.Game.Online.API;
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
        public static LocalisableString TabMine => @"Mine";
        public static LocalisableString TabFavourites => @"Favourites";
        public static LocalisableString TabSubscribed => @"Subscribed";
        public static LocalisableString TabDynamic => @"Dynamic";
        public static LocalisableString TabThisDifficulty => @"This map";
        public static LocalisableString Library => @"Library";
        public static LocalisableString NewDynamic => @"New dynamic";
        public static LocalisableString LoggedOutSubscribed => @"Sign in to view your subscribed collections.";
        public static LocalisableString LoggedOutDynamic => @"Sign in to create and view your dynamic collections.";
        public static LocalisableString EmptySubscribed => @"You haven't subscribed to any collections yet.";
        public static LocalisableString EmptyDynamic => @"No saved dynamic collections yet. Create one to auto-update with your scores!";

        public static LocalisableString SortUpdated => @"Updated";
        public static LocalisableString SortPopular => @"Popular";
        public static LocalisableString SortDifficulty => @"Difficulty";

        public static LocalisableString FilterAllRulesets => @"All modes";
        public static LocalisableString FilterStarsPlaceholder => @"★";
        public static LocalisableString ClearFilters => @"Clear";

        public static LocalisableString Favourite => @"Favourite";
        public static LocalisableString Unfavourite => @"Unfavourite";
        public static LocalisableString ViewProfile => @"View profile";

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
        public static LocalisableString LoadingMore => @"Loading...";
        public static string PickerTruncated(int shown, int total) => $@"Showing the first {shown.ToString(@"N0", CultureInfo.InvariantCulture)} of {Plural(total, @"match", @"matches")}. Search to narrow them down.";
        public static LocalisableString Open => @"Open";
        public static LocalisableString Download => @"Download";
        public static LocalisableString Installed => @"Installed";
        public static LocalisableString NotInstalled => @"Not installed";

        public static LocalisableString Public => @"Public";
        public static LocalisableString Private => @"Private";
        public static LocalisableString Full => @"Full";

        public static LocalisableString BeatmapCount(int count) => count == 1 ? @"1 beatmap" : LocalisableString.Interpolate($@"{count} beatmaps");
        public static LocalisableString BeatmapInstalledProgress(int installed, int total) => LocalisableString.Interpolate($@"{installed}/{total} installed");
        public static LocalisableString BeatmapCountOfMax(int count) => LocalisableString.Interpolate($@"{count} / {APIBeatmapCollection.MAX_BEATMAPS} beatmaps");
        public static LocalisableString CurrentDifficultyContext(string description) => LocalisableString.Interpolate($@"Selected: {description}");
        public static LocalisableString CharacterCount(int current, int max) => LocalisableString.Interpolate($@"{current} / {max}");

        public static string FormatAverageStars(double averageStars)
            => averageStars > 0 ? averageStars.ToString(@"0.00", CultureInfo.InvariantCulture) : string.Empty;

        public static string FormatBpmRange(double minBpm, double maxBpm)
        {
            if (minBpm <= 0 && maxBpm <= 0)
                return string.Empty;

            int min = (int)Math.Round(minBpm > 0 ? minBpm : maxBpm);
            int max = (int)Math.Round(maxBpm > 0 ? maxBpm : minBpm);

            if (min > max)
                (min, max) = (max, min);

            return min == max
                ? $@"{min} BPM"
                : $@"{min}–{max} BPM";
        }

        public static string FormatDuration(int durationSeconds)
        {
            if (durationSeconds <= 0)
                return string.Empty;

            var span = TimeSpan.FromSeconds(durationSeconds);
            return span.TotalHours >= 1
                ? $@"{(int)span.TotalHours}:{span.Minutes:D2}:{span.Seconds:D2}"
                : $@"{span.Minutes}:{span.Seconds:D2}";
        }

        public static string FormatCompactCount(int count)
        {
            if (count >= 1000)
                return (count / 1000.0).ToString(@"0.#", CultureInfo.InvariantCulture) + @"k";

            return count.ToString(CultureInfo.InvariantCulture);
        }

        // Status / empty / error states
        public static LocalisableString Loading => @"Loading collections...";
        public static LocalisableString LoadingDetail => @"Loading collection...";
        public static LocalisableString EmptyBrowse => @"No public online collections yet.";
        public static LocalisableString EmptyBrowseSearch(string query) => LocalisableString.Interpolate($@"No public collections matching ""{query}"".");
        public static LocalisableString EmptyBrowseFiltered => @"No public collections match the current filters.";
        public static LocalisableString EmptyMine => @"You haven't created any online collections yet.";
        public static LocalisableString EmptyFavourites => @"You haven't favourited any online collections yet.";
        public static LocalisableString EmptyFiltered => @"No collections match the current filters.";
        public static LocalisableString EmptyDifficulty => @"No online collections contain this difficulty yet.";
        public static LocalisableString EmptyCollectionBeatmaps => @"This collection has no beatmaps yet.";
        public static LocalisableString LoggedOutBrowse => @"Sign in to browse online collections.";
        public static LocalisableString LoggedOutMine => @"Sign in to view and manage your online collections.";
        public static LocalisableString LoggedOutFavourites => @"Sign in to view your favourited online collections.";
        public static LocalisableString LoggedOutDifficulty => @"Sign in to view online collections for this difficulty.";
        public static LocalisableString NoDifficultySelected => @"Select a beatmap in song select to see online collections containing it.";
        public static LocalisableString LocalOnlyDifficulty => @"This difficulty does not have an online ID, so it cannot be in online collections.";
        public static LocalisableString LoadFailed => @"Could not load online collections.";
        public static LocalisableString DetailLoadFailed => @"Could not load this collection.";
        public static LocalisableString ActionFailed => @"Request failed. Please try again.";
        public static LocalisableString ActionUpstreamUnavailable => @"osu! beatmap lookup is temporarily unavailable. Please wait a moment and try again.";
        public static LocalisableString ActionRateLimited => @"Too many requests right now. Please wait a moment and try again.";
        public static LocalisableString ActionBeatmapNotFound => @"This beatmap couldn't be found online, so it cannot be added.";
        public static LocalisableString ActionCollectionNotFound => @"This collection is no longer available.";
        public static LocalisableString ActionForbidden => @"You don't have permission to modify this collection.";
        public static LocalisableString ActionUnauthorized => @"Sign in again to modify your online collections.";
        public static LocalisableString ActionConflict => @"This collection changed elsewhere. Reload and try again.";
        public static LocalisableString ActionServerError => @"The server encountered an error. Please try again later.";
        public static LocalisableString ActionNetworkError => @"Could not reach the server. Check your connection and try again.";
        public static LocalisableString CollectionFullHint => LocalisableString.Interpolate($@"This collection has reached the limit of {APIBeatmapCollection.MAX_BEATMAPS} beatmaps.");

        /// <summary>
        /// <see cref="ActionRateLimited"/> when the server answered "asking too fast" (429), otherwise <paramref name="fallback"/>.
        /// Read from the response status too, since a 429 without a JSON body does not surface as an <see cref="APIException"/>.
        /// </summary>
        public static LocalisableString DescribeFailure(APIRequest request, Exception? error, LocalisableString fallback)
            => APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, error) == HttpStatusCode.TooManyRequests
                ? ActionRateLimited
                : fallback;

        /// <summary>
        /// "1 map", "2,000 maps".
        /// </summary>
        public static string Plural(int count, string one, string? many = null)
            => $@"{count.ToString(@"N0", CultureInfo.InvariantCulture)} {(count == 1 ? one : many ?? one + @"s")}";

        /// <summary>
        /// Turns an API or network failure from a collection mutation into a concise, safe, actionable message.
        /// Never exposes raw exception text, stack traces, URLs, or internal server errors.
        /// </summary>
        public static LocalisableString DescribeActionError(Exception? error)
        {
            if (error is APIException apiError)
            {
                string? safeMessage = trySanitiseServerMessage(apiError.Message);

                switch (apiError.StatusCode)
                {
                    case HttpStatusCode.BadGateway:
                    case HttpStatusCode.ServiceUnavailable:
                    case HttpStatusCode.GatewayTimeout:
                        return ActionUpstreamUnavailable;

                    case HttpStatusCode.TooManyRequests:
                        return safeMessage != null ? new LocalisableString(safeMessage) : ActionRateLimited;

                    case HttpStatusCode.NotFound:
                        if (safeMessage != null && safeMessage.Contains(@"beatmap", StringComparison.OrdinalIgnoreCase))
                            return ActionBeatmapNotFound;
                        if (safeMessage != null && safeMessage.Contains(@"collection", StringComparison.OrdinalIgnoreCase))
                            return ActionCollectionNotFound;

                        return ActionFailed;

                    case HttpStatusCode.Forbidden:
                        return safeMessage != null ? new LocalisableString(safeMessage) : ActionForbidden;

                    case HttpStatusCode.BadRequest:
                        return safeMessage != null ? new LocalisableString(safeMessage) : ActionFailed;

                    case HttpStatusCode.Unauthorized:
                        return ActionUnauthorized;

                    case HttpStatusCode.Conflict:
                        return ActionConflict;

                    case HttpStatusCode.InternalServerError:
                        return ActionServerError;

                    default:
                        if (apiError.StatusCode is HttpStatusCode code && (int)code >= 500)
                            return ActionServerError;

                        return ActionFailed;
                }
            }

            if (error is HttpRequestException || error is WebException)
                return ActionNetworkError;

            return ActionFailed;
        }

        private static string? trySanitiseServerMessage(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return null;

            string trimmed = message.Trim();

            if (trimmed.Length == 0 || trimmed.Length > 160)
                return null;

            foreach (char c in trimmed)
            {
                if (char.IsControl(c))
                    return null;
            }

            if (trimmed.Contains('<')
                || trimmed.Contains(@"http://", StringComparison.OrdinalIgnoreCase)
                || trimmed.Contains(@"https://", StringComparison.OrdinalIgnoreCase)
                || trimmed.Contains(@"Exception", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return trimmed;
        }

        // Editor
        public static LocalisableString CreateTitle => @"Create online collection";
        public static LocalisableString TagsLabel => @"Tags";
        public static LocalisableString TagsHint => @"Picked automatically from the maps (top 5).";
        public static LocalisableString TagsPendingHint => @"Tags are picked automatically from the maps (top 5). They appear once maps are added.";
        public static LocalisableString AppearanceLabel => @"Appearance";
        public static LocalisableString AccentLabel => @"Accent colour";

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
