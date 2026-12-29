// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using osu.Framework.Localisation;
using osu.Game.Localisation;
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
        public static LocalisableString Title => ScosuCollectionsStrings.Title;
        public static LocalisableString Subtitle => ScosuCollectionsStrings.Subtitle;

        public static LocalisableString FooterButton => ScosuCollectionsStrings.FooterButton;
        public static LocalisableString MenuViewForDifficulty => ScosuCollectionsStrings.MenuViewForDifficulty;
        public static LocalisableString MenuAddToCollection => ScosuCollectionsStrings.MenuAddToCollection;

        public static LocalisableString TabBrowse => ScosuCollectionsStrings.TabBrowse;
        public static LocalisableString TabMine => ScosuCollectionsStrings.TabMine;
        public static LocalisableString TabFavourites => ScosuCollectionsStrings.TabFavourites;
        public static LocalisableString TabSubscribed => ScosuCollectionsStrings.TabSubscribed;
        public static LocalisableString TabDynamic => ScosuCollectionsStrings.TabDynamic;
        public static LocalisableString TabThisDifficulty => ScosuCollectionsStrings.TabThisDifficulty;
        public static LocalisableString Library => ScosuCollectionsStrings.Library;
        public static LocalisableString NewDynamic => ScosuCollectionsStrings.NewDynamic;
        public static LocalisableString LoggedOutSubscribed => ScosuCollectionsStrings.LoggedOutSubscribed;
        public static LocalisableString LoggedOutDynamic => ScosuCollectionsStrings.LoggedOutDynamic;
        public static LocalisableString EmptySubscribed => ScosuCollectionsStrings.EmptySubscribed;
        public static LocalisableString EmptyDynamic => ScosuCollectionsStrings.EmptyDynamic;

        public static LocalisableString SortUpdated => ScosuCollectionsStrings.SortUpdated;
        public static LocalisableString SortPopular => ScosuCollectionsStrings.SortPopular;
        public static LocalisableString SortDifficulty => ScosuCollectionsStrings.SortDifficulty;

        public static LocalisableString FilterAllRulesets => ScosuCollectionsStrings.FilterAllRulesets;
        public static LocalisableString FilterStarsPlaceholder => @"★";
        public static LocalisableString ClearFilters => ScosuCollectionsStrings.ClearFilters;

        public static LocalisableString Favourite => ScosuCollectionsStrings.Favourite;
        public static LocalisableString Unfavourite => ScosuCollectionsStrings.Unfavourite;
        public static LocalisableString ViewProfile => ScosuCollectionsStrings.ViewProfile;

        public static LocalisableString SearchPlaceholder => ScosuCollectionsStrings.SearchPlaceholder;
        public static LocalisableString SearchBeatmapsPlaceholder => ScosuCollectionsStrings.SearchBeatmapsPlaceholder;

        public static LocalisableString CreateNew => ScosuCollectionsStrings.CreateNew;
        public static LocalisableString AddCurrentDifficulty => ScosuCollectionsStrings.AddCurrentDifficulty;
        public static LocalisableString AddBeatmap => ScosuCollectionsStrings.AddBeatmap;
        public static LocalisableString Add => ScosuCollectionsStrings.Add;
        public static LocalisableString Added => ScosuCollectionsStrings.Added;
        public static LocalisableString Remove => ScosuCollectionsStrings.Remove;
        public static LocalisableString Edit => ScosuCollectionsStrings.Edit;
        public static LocalisableString Delete => ScosuCollectionsStrings.Delete;
        public static LocalisableString CopyShareLink => ScosuCollectionsStrings.CopyShareLink;
        public static LocalisableString LinkCopied => ScosuCollectionsStrings.LinkCopied;
        public static LocalisableString Back => ScosuCollectionsStrings.Back;
        public static LocalisableString Done => ScosuCollectionsStrings.Done;
        public static LocalisableString Cancel => ScosuCollectionsStrings.Cancel;
        public static LocalisableString Save => ScosuCollectionsStrings.Save;
        public static LocalisableString Create => ScosuCollectionsStrings.Create;
        public static LocalisableString Retry => ScosuCollectionsStrings.Retry;
        public static LocalisableString SignIn => ScosuCollectionsStrings.SignIn;
        public static LocalisableString LoadMore => ScosuCollectionsStrings.LoadMore;
        public static LocalisableString LoadingMore => ScosuCollectionsStrings.LoadingMore;
        public static LocalisableString PickerTruncated(int shown, int total) => ScosuCollectionsStrings.PickerTruncated(shown, total);
        public static LocalisableString Open => ScosuCollectionsStrings.Open;
        public static LocalisableString Download => ScosuCollectionsStrings.Download;
        public static LocalisableString Installed => ScosuCollectionsStrings.Installed;
        public static LocalisableString NotInstalled => ScosuCollectionsStrings.NotInstalled;

        public static LocalisableString Public => ScosuCollectionsStrings.Public;
        public static LocalisableString Private => ScosuCollectionsStrings.Private;
        public static LocalisableString Full => ScosuCollectionsStrings.Full;

        public static LocalisableString BeatmapCount(int count) => ScosuCollectionsStrings.BeatmapCount(count);
        public static LocalisableString BeatmapInstalledProgress(int installed, int total) => ScosuCollectionsStrings.BeatmapInstalledProgress(installed, total);
        public static LocalisableString BeatmapCountOfMax(int count) => ScosuCollectionsStrings.BeatmapCountOfMax(count, APIBeatmapCollection.MAX_BEATMAPS);
        public static LocalisableString CurrentDifficultyContext(string description) => ScosuCollectionsStrings.CurrentDifficultyContext(description);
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
        public static LocalisableString Loading => ScosuCollectionsStrings.Loading;
        public static LocalisableString LoadingDetail => ScosuCollectionsStrings.LoadingDetail;
        public static LocalisableString EmptyBrowse => ScosuCollectionsStrings.EmptyBrowse;
        public static LocalisableString EmptyBrowseSearch(string query) => ScosuCollectionsStrings.EmptyBrowseSearch(query);
        public static LocalisableString EmptyBrowseFiltered => ScosuCollectionsStrings.EmptyBrowseFiltered;
        public static LocalisableString EmptyMine => ScosuCollectionsStrings.EmptyMine;
        public static LocalisableString EmptyFavourites => ScosuCollectionsStrings.EmptyFavourites;
        public static LocalisableString EmptyFiltered => ScosuCollectionsStrings.EmptyFiltered;
        public static LocalisableString EmptyDifficulty => ScosuCollectionsStrings.EmptyDifficulty;
        public static LocalisableString EmptyCollectionBeatmaps => ScosuCollectionsStrings.EmptyCollectionBeatmaps;
        public static LocalisableString LoggedOutBrowse => ScosuCollectionsStrings.LoggedOutBrowse;
        public static LocalisableString LoggedOutMine => ScosuCollectionsStrings.LoggedOutMine;
        public static LocalisableString LoggedOutFavourites => ScosuCollectionsStrings.LoggedOutFavourites;
        public static LocalisableString LoggedOutDifficulty => ScosuCollectionsStrings.LoggedOutDifficulty;
        public static LocalisableString NoDifficultySelected => ScosuCollectionsStrings.NoDifficultySelected;
        public static LocalisableString LocalOnlyDifficulty => ScosuCollectionsStrings.LocalOnlyDifficulty;
        public static LocalisableString LoadFailed => ScosuCollectionsStrings.LoadFailed;
        public static LocalisableString DetailLoadFailed => ScosuCollectionsStrings.DetailLoadFailed;
        public static LocalisableString ActionFailed => ScosuCollectionsStrings.ActionFailed;
        public static LocalisableString ActionUpstreamUnavailable => ScosuCollectionsStrings.ActionUpstreamUnavailable;
        public static LocalisableString ActionRateLimited => ScosuCollectionsStrings.ActionRateLimited;
        public static LocalisableString ActionBeatmapNotFound => ScosuCollectionsStrings.ActionBeatmapNotFound;
        public static LocalisableString ActionCollectionNotFound => ScosuCollectionsStrings.ActionCollectionNotFound;
        public static LocalisableString ActionForbidden => ScosuCollectionsStrings.ActionForbidden;
        public static LocalisableString ActionUnauthorized => ScosuCollectionsStrings.ActionUnauthorized;
        public static LocalisableString ActionConflict => ScosuCollectionsStrings.ActionConflict;
        public static LocalisableString ActionServerError => ScosuCollectionsStrings.ActionServerError;
        public static LocalisableString ActionNetworkError => ScosuCollectionsStrings.ActionNetworkError;
        public static LocalisableString CollectionFullHint => ScosuCollectionsStrings.CollectionFullHint(APIBeatmapCollection.MAX_BEATMAPS);

        /// <summary>
        /// <see cref="ActionRateLimited"/> when the server answered "asking too fast" (429), otherwise <paramref name="fallback"/>.
        /// Read from the response status too, since a 429 without a JSON body does not surface as an <see cref="APIException"/>.
        /// </summary>
        public static LocalisableString DescribeFailure(APIRequest request, Exception? error, LocalisableString fallback)
            => APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, error) == HttpStatusCode.TooManyRequests
                ? ActionRateLimited
                : fallback;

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
        public static LocalisableString CreateTitle => ScosuCollectionsStrings.CreateTitle;
        public static LocalisableString TagsLabel => ScosuCollectionsStrings.TagsLabel;
        public static LocalisableString TagsHint => ScosuCollectionsStrings.TagsHint;
        public static LocalisableString TagsPendingHint => ScosuCollectionsStrings.TagsPendingHint;
        public static LocalisableString AppearanceLabel => ScosuCollectionsStrings.AppearanceLabel;
        public static LocalisableString AccentLabel => ScosuCollectionsStrings.AccentLabel;

        public static LocalisableString EditTitle => ScosuCollectionsStrings.EditTitle;
        public static LocalisableString NameLabel => ScosuCollectionsStrings.NameLabel;
        public static LocalisableString NamePlaceholder => ScosuCollectionsStrings.NamePlaceholder;
        public static LocalisableString DescriptionLabel => ScosuCollectionsStrings.DescriptionLabel;
        public static LocalisableString DescriptionPlaceholder => ScosuCollectionsStrings.DescriptionPlaceholder;
        public static LocalisableString MakePublicLabel => ScosuCollectionsStrings.MakePublicLabel;
        public static LocalisableString VisibilityHint => ScosuCollectionsStrings.VisibilityHint;
        public static LocalisableString IncludeCurrentDifficulty(string description) => ScosuCollectionsStrings.IncludeCurrentDifficulty(description);
        public static LocalisableString NameRequiredError => ScosuCollectionsStrings.NameRequiredError(APIBeatmapCollection.MAX_NAME_LENGTH);
        public static LocalisableString DescriptionTooLongError => ScosuCollectionsStrings.DescriptionTooLongError(APIBeatmapCollection.MAX_DESCRIPTION_LENGTH);

        // Quick add
        public static LocalisableString QuickAddTitle => ScosuCollectionsStrings.QuickAddTitle;
        public static LocalisableString QuickAddCreateNew => ScosuCollectionsStrings.QuickAddCreateNew;
        public static LocalisableString QuickAddEmpty => ScosuCollectionsStrings.QuickAddEmpty;

        // Beatmap picker
        public static LocalisableString PickerTitle(string collectionName) => ScosuCollectionsStrings.PickerTitle(collectionName);
        public static LocalisableString PickerEmpty => ScosuCollectionsStrings.PickerEmpty;

        // Delete dialog
        public static LocalisableString DeleteHeader(string name) => ScosuCollectionsStrings.DeleteHeader(name);
        public static LocalisableString DeleteBody => ScosuCollectionsStrings.DeleteBody;
        public static LocalisableString DeleteConfirm => ScosuCollectionsStrings.DeleteConfirm;
    }
}
