// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    #region B. Search, filter, presets

    /// <summary>
    /// Gets the difficulties of a collection which match filters.
    /// </summary>
    public class GetBeatmapCollectionBeatmapsRequest : APIRequest<APIBeatmapCollectionBeatmapSearchResponse>
    {
        public readonly long CollectionId;
        public readonly APIBeatmapCollectionFilterValues Filters;

        public GetBeatmapCollectionBeatmapsRequest(long collectionId, APIBeatmapCollectionFilterValues? filters = null)
        {
            CollectionId = collectionId;
            Filters = filters?.Clone() ?? new APIBeatmapCollectionFilterValues();
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/beatmaps";

        public IReadOnlyDictionary<string, string> QueryParameters
        {
            get
            {
                var p = new Dictionary<string, string>();

                if (!string.IsNullOrWhiteSpace(Filters.Query))
                    p[@"q"] = Filters.Query.Trim();
                if (!string.IsNullOrWhiteSpace(Filters.Ruleset))
                    p[@"ruleset"] = Filters.Ruleset.Trim().ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(Filters.Status))
                    p[@"status"] = Filters.Status.Trim().ToLowerInvariant();
                if (Filters.MinStars.HasValue && double.IsFinite(Filters.MinStars.Value))
                    p[@"min_stars"] = Filters.MinStars.Value.ToString(@"0.##", CultureInfo.InvariantCulture);
                if (Filters.MaxStars.HasValue && double.IsFinite(Filters.MaxStars.Value))
                    p[@"max_stars"] = Filters.MaxStars.Value.ToString(@"0.##", CultureInfo.InvariantCulture);
                if (Filters.MinBpm.HasValue && double.IsFinite(Filters.MinBpm.Value))
                    p[@"min_bpm"] = Filters.MinBpm.Value.ToString(@"0.##", CultureInfo.InvariantCulture);
                if (Filters.MaxBpm.HasValue && double.IsFinite(Filters.MaxBpm.Value))
                    p[@"max_bpm"] = Filters.MaxBpm.Value.ToString(@"0.##", CultureInfo.InvariantCulture);
                if (Filters.MinLength.HasValue && Filters.MinLength.Value >= 0)
                    p[@"min_length"] = Filters.MinLength.Value.ToString(CultureInfo.InvariantCulture);
                if (Filters.MaxLength.HasValue && Filters.MaxLength.Value >= 0)
                    p[@"max_length"] = Filters.MaxLength.Value.ToString(CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(Filters.State))
                    p[@"state"] = Filters.State.Trim().ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(Filters.Variant))
                    p[@"variant"] = Filters.Variant.Trim().ToLowerInvariant();

                return p;
            }
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            foreach (var (k, v) in QueryParameters)
                req.AddParameter(k, v, RequestParameterType.Query);
            return req;
        }
    }

    /// <summary>
    /// Gets the player's saved filters.
    /// </summary>
    public class GetCollectionFilterPresetsRequest : APIRequest<APIBeatmapCollectionFilterPresetList>
    {
        protected override string Target => @"me/collection-filter-presets";
    }

    /// <summary>
    /// Saves filters under a name.
    /// </summary>
    public class CreateCollectionFilterPresetRequest : APIRequest<APIBeatmapCollectionFilterPreset>
    {
        public readonly string Name;
        public readonly APIBeatmapCollectionFilterValues Filters;

        public CreateCollectionFilterPresetRequest(string name, APIBeatmapCollectionFilterValues filters)
        {
            Name = APIBeatmapCollection.Truncate(name.Trim(), APIBeatmapCollectionFilterPreset.MAX_NAME_LENGTH).Trim();
            Filters = filters.Clone();
        }

        protected override string Target => @"me/collection-filter-presets";

        public string Body => JsonConvert.SerializeObject(new
        {
            name = Name,
            filters = Filters,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    /// <summary>
    /// Changes saved filters.
    /// </summary>
    public class UpdateCollectionFilterPresetRequest : APIRequest<APIBeatmapCollectionFilterPreset>
    {
        public readonly long PresetId;
        public readonly string Name;
        public readonly APIBeatmapCollectionFilterValues Filters;

        public UpdateCollectionFilterPresetRequest(long presetId, string name, APIBeatmapCollectionFilterValues filters)
        {
            PresetId = presetId;
            Name = APIBeatmapCollection.Truncate(name.Trim(), APIBeatmapCollectionFilterPreset.MAX_NAME_LENGTH).Trim();
            Filters = filters.Clone();
        }

        protected override string Target => $@"me/collection-filter-presets/{PresetId}";

        public string Body => JsonConvert.SerializeObject(new
        {
            name = Name,
            filters = Filters,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Put;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    /// <summary>
    /// Removes saved filters.
    /// </summary>
    public class DeleteCollectionFilterPresetRequest : APIRequest
    {
        public readonly long PresetId;

        public DeleteCollectionFilterPresetRequest(long presetId)
        {
            PresetId = presetId;
        }

        protected override string Target => $@"me/collection-filter-presets/{PresetId}";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Delete;
            return req;
        }
    }

    #endregion

    #region D. Custom cover artwork

    /// <summary>
    /// Custom covers are no longer shown, so nothing in the client sends this.
    /// Fetches a private collection's custom cover bytes from the same-origin <c>/api/v2</c> endpoint using Bearer auth.
    /// The target is always relative to the API, so the token is only ever sent there.
    /// </summary>
    public class GetBeatmapCollectionCoverRequest : APIRequest
    {
        public readonly long CollectionId;
        public readonly string RelativeTarget;
        public byte[]? ResponseBytes { get; private set; }

        /// <summary>
        /// Invoked with the image once fetched, on the update thread like any other request's success.
        /// </summary>
        public new event Action<byte[]>? Success;

        public GetBeatmapCollectionCoverRequest(long collectionId, string? relativeTarget = null)
        {
            CollectionId = collectionId;
            RelativeTarget = string.IsNullOrWhiteSpace(relativeTarget)
                ? $@"beatmap-collections/{collectionId}/cover"
                : relativeTarget.TrimStart('/');

            base.Success += () => Success?.Invoke(ResponseBytes!);
        }

        protected override string Target => RelativeTarget;

        protected override void PostProcess()
        {
            base.PostProcess();
            ResponseBytes = WebRequest?.GetResponseData();

            // Without this, neither Success nor Failure would tell the caller anything.
            if (ResponseBytes is not { Length: > 0 })
                TriggerFailure(new InvalidDataException("The server sent an empty cover image."));
        }

        internal void TriggerSuccess(byte[] bytes)
        {
            ResponseBytes = bytes;
            base.TriggerSuccess();
        }
    }

    #endregion

    #region E. Stats

    /// <summary>
    /// Gets statistics over a collection.
    /// </summary>
    public class GetBeatmapCollectionStatsRequest : APIRequest<APIBeatmapCollectionStats>
    {
        public readonly long CollectionId;

        public GetBeatmapCollectionStatsRequest(long collectionId)
        {
            CollectionId = collectionId;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/stats";
    }

    #endregion

    #region H. Personal progress

    /// <summary>
    /// Gets how far the player has got through a collection.
    /// </summary>
    public class GetBeatmapCollectionProgressRequest : APIRequest<APIBeatmapCollectionProgress>
    {
        public readonly long CollectionId;
        public readonly string Variant;

        public GetBeatmapCollectionProgressRequest(long collectionId, string variant = @"vanilla")
        {
            CollectionId = collectionId;
            Variant = string.IsNullOrWhiteSpace(variant) ? @"vanilla" : variant.Trim().ToLowerInvariant();
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/progress";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.AddParameter(@"variant", Variant, RequestParameterType.Query);
            return req;
        }
    }

    #endregion

    #region I. Collection Smart Picks / Potential

    /// <summary>
    /// Gets where the player could gain score in a collection, a batch at a time.
    /// </summary>
    public class GetBeatmapCollectionPotentialRequest : APIRequest<APIBeatmapCollectionPotential>
    {
        public readonly long CollectionId;
        public readonly string Ruleset;
        public readonly string? Mods;
        public readonly string Sort;
        public readonly int Offset;

        public GetBeatmapCollectionPotentialRequest(
            long collectionId,
            string ruleset = @"osu",
            string? mods = null,
            string sort = @"gain_per_minute",
            int offset = 0)
        {
            CollectionId = collectionId;
            Ruleset = string.IsNullOrWhiteSpace(ruleset) ? @"osu" : ruleset.Trim().ToLowerInvariant();
            Mods = string.IsNullOrWhiteSpace(mods) ? null : mods.Trim().ToUpperInvariant();
            Sort = sort is @"gain_per_minute" or @"gain" or @"value" ? sort : @"gain_per_minute";
            Offset = Math.Max(0, offset);
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/potential";

        public IReadOnlyDictionary<string, string> QueryParameters
        {
            get
            {
                var p = new Dictionary<string, string>
                {
                    [@"ruleset"] = Ruleset,
                    [@"sort"] = Sort,
                    [@"offset"] = Offset.ToString(CultureInfo.InvariantCulture),
                };

                if (!string.IsNullOrEmpty(Mods))
                    p[@"mods"] = Mods;

                return p;
            }
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            foreach (var (k, v) in QueryParameters)
                req.AddParameter(k, v, RequestParameterType.Query);
            return req;
        }
    }

    #endregion

    #region J. Dynamic collections

    /// <summary>
    /// Gets the player's dynamic collections.
    /// </summary>
    public class GetDynamicCollectionsRequest : APIRequest<APIDynamicCollectionList>
    {
        protected override string Target => @"me/dynamic-collections";
    }

    /// <summary>
    /// Gets what a saved dynamic collection matches now.
    /// </summary>
    public class GetDynamicCollectionRequest : APIRequest<APIDynamicCollectionEvaluation>
    {
        public readonly long DynamicCollectionId;

        public GetDynamicCollectionRequest(long dynamicCollectionId)
        {
            DynamicCollectionId = dynamicCollectionId;
        }

        protected override string Target => $@"me/dynamic-collections/{DynamicCollectionId}";
    }

    /// <summary>
    /// Saves rules as a dynamic collection.
    /// </summary>
    public class CreateDynamicCollectionRequest : APIRequest<APIDynamicCollection>
    {
        public readonly string Name;
        public readonly APIDynamicCollectionRules Rules;

        public CreateDynamicCollectionRequest(string name, APIDynamicCollectionRules rules)
        {
            Name = APIBeatmapCollection.NormaliseName(name);
            Rules = rules.Clone();
        }

        protected override string Target => @"me/dynamic-collections";

        public string Body => JsonConvert.SerializeObject(new
        {
            name = Name,
            rules = Rules,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    /// <summary>
    /// Changes a dynamic collection.
    /// </summary>
    public class UpdateDynamicCollectionRequest : APIRequest<APIDynamicCollection>
    {
        public readonly long DynamicCollectionId;
        public readonly string Name;
        public readonly APIDynamicCollectionRules Rules;

        public UpdateDynamicCollectionRequest(long dynamicCollectionId, string name, APIDynamicCollectionRules rules)
        {
            DynamicCollectionId = dynamicCollectionId;
            Name = APIBeatmapCollection.NormaliseName(name);
            Rules = rules.Clone();
        }

        protected override string Target => $@"me/dynamic-collections/{DynamicCollectionId}";

        public string Body => JsonConvert.SerializeObject(new
        {
            name = Name,
            rules = Rules,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Put;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    /// <summary>
    /// Removes a dynamic collection.
    /// </summary>
    public class DeleteDynamicCollectionRequest : APIRequest
    {
        public readonly long DynamicCollectionId;

        public DeleteDynamicCollectionRequest(long dynamicCollectionId)
        {
            DynamicCollectionId = dynamicCollectionId;
        }

        protected override string Target => $@"me/dynamic-collections/{DynamicCollectionId}";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Delete;
            return req;
        }
    }

    /// <summary>
    /// Gets what rules would match, without saving them.
    /// </summary>
    public class PreviewDynamicCollectionRequest : APIRequest<APIDynamicCollectionEvaluation>
    {
        public readonly APIDynamicCollectionRules Rules;

        public PreviewDynamicCollectionRequest(APIDynamicCollectionRules rules)
        {
            Rules = rules.Clone();
        }

        protected override string Target => @"me/dynamic-collections/preview";

        public string Body => JsonConvert.SerializeObject(new
        {
            rules = Rules,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    #endregion

    #region K. Collection leaderboard

    /// <summary>
    /// Gets a page of a collection's leaderboard.
    /// </summary>
    public class GetBeatmapCollectionLeaderboardRequest : APIRequest<APIBeatmapCollectionLeaderboard>
    {
        public readonly long CollectionId;
        public readonly string Metric;
        public readonly string? Ruleset;
        public readonly string Variant;
        public readonly string Scope;
        public readonly string? Mods;
        public readonly string Period;
        public readonly string? Week;
        public readonly int Page;

        public GetBeatmapCollectionLeaderboardRequest(
            long collectionId,
            string metric = @"ranked_score",
            string? ruleset = null,
            string variant = @"vanilla",
            string scope = @"global",
            string? mods = null,
            string period = @"all",
            string? week = null,
            int page = 1)
        {
            CollectionId = collectionId;
            Metric = metric is @"ranked_score" or @"completions" or @"fc" or @"accuracy" ? metric : @"ranked_score";
            Ruleset = string.IsNullOrWhiteSpace(ruleset) ? null : ruleset.Trim().ToLowerInvariant();
            Variant = string.IsNullOrWhiteSpace(variant) ? @"vanilla" : variant.Trim().ToLowerInvariant();
            Scope = scope == @"friends" ? @"friends" : @"global";
            Mods = string.IsNullOrWhiteSpace(mods) ? null : mods.Trim().ToUpperInvariant();
            Period = period == @"week" ? @"week" : @"all";
            Week = string.IsNullOrWhiteSpace(week) ? null : week.Trim();
            Page = Math.Max(1, page);
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/leaderboard";

        public IReadOnlyDictionary<string, string> QueryParameters
        {
            get
            {
                var p = new Dictionary<string, string>
                {
                    [@"metric"] = Metric,
                    [@"variant"] = Variant,
                    [@"scope"] = Scope,
                    [@"period"] = Period,
                    [@"page"] = Page.ToString(CultureInfo.InvariantCulture),
                };

                if (!string.IsNullOrEmpty(Ruleset))
                    p[@"ruleset"] = Ruleset;
                if (!string.IsNullOrEmpty(Mods))
                    p[@"mods"] = Mods;
                if (Period == @"week" && !string.IsNullOrEmpty(Week))
                    p[@"week"] = Week;

                return p;
            }
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            foreach (var (k, v) in QueryParameters)
                req.AddParameter(k, v, RequestParameterType.Query);
            return req;
        }
    }

    #endregion

    #region M. Subscriptions & changes

    /// <summary>
    /// Subscribes to, or unsubscribes from, a collection's changes.
    /// </summary>
    public class SetBeatmapCollectionSubscriptionRequest : APIRequest
    {
        public readonly long CollectionId;
        public readonly bool Subscribe;

        public SetBeatmapCollectionSubscriptionRequest(long collectionId, bool subscribe)
        {
            CollectionId = collectionId;
            Subscribe = subscribe;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/subscription";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = Subscribe ? HttpMethod.Put : HttpMethod.Delete;
            return req;
        }
    }

    /// <summary>
    /// Gets the collections the player is subscribed to.
    /// </summary>
    public class GetSubscribedBeatmapCollectionsRequest : GetBeatmapCollectionListRequest
    {
        public GetSubscribedBeatmapCollectionsRequest(
            int page = 1,
            BeatmapCollectionSort? sort = null,
            string? ruleset = null,
            double? minStars = null,
            double? maxStars = null,
            IEnumerable<APIBeatmapCollectionTag>? tags = null)
            : base(page, sort, ruleset, minStars, maxStars, tags)
        {
        }

        protected override string Target => @"me/beatmap-collections/subscriptions";
    }

    /// <summary>
    /// Gets how much the player's subscriptions have changed.
    /// </summary>
    public class GetBeatmapCollectionUpdatesRequest : APIRequest<APIBeatmapCollectionUpdatesSummary>
    {
        protected override string Target => @"me/beatmap-collections/updates";
    }

    /// <summary>
    /// Gets a collection's history since a revision.
    /// </summary>
    public class GetBeatmapCollectionChangesRequest : APIRequest<APIBeatmapCollectionChangesResponse>
    {
        public readonly long CollectionId;
        public readonly int? Since;

        public GetBeatmapCollectionChangesRequest(long collectionId, int? since = null)
        {
            CollectionId = collectionId;
            Since = since;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/changes";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            if (Since.HasValue)
                req.AddParameter(@"since", Since.Value.ToString(CultureInfo.InvariantCulture), RequestParameterType.Query);
            return req;
        }
    }

    /// <summary>
    /// Records that the player has seen a collection up to a revision.
    /// </summary>
    public class MarkBeatmapCollectionSeenRequest : APIRequest
    {
        public readonly long CollectionId;
        public readonly int Revision;

        public MarkBeatmapCollectionSeenRequest(long collectionId, int revision)
        {
            CollectionId = collectionId;
            Revision = revision;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/seen";

        public string Body => JsonConvert.SerializeObject(new
        {
            revision = Revision,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Put;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    #endregion
}
