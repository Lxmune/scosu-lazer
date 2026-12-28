// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Database
{
    /// <param name="Beatmaps">Beatmap sets which aren't in scosu yet.</param>
    /// <param name="UpdatedBeatmaps">Beatmap sets imported earlier which have changed in osu!lazer since.</param>
    /// <param name="DeletedBeatmaps">Beatmap sets which were deleted from scosu.</param>
    /// <param name="Scores">Scores which aren't in scosu yet.</param>
    /// <param name="Skins">Skins which aren't in scosu yet.</param>
    /// <param name="Collections">Collections which have something scosu's don't.</param>
    /// <param name="Skipped">Items which can't be imported, as some of their files are missing or their ruleset isn't installed.</param>
    public record LazerImportCounts(int Beatmaps = 0, int UpdatedBeatmaps = 0, int DeletedBeatmaps = 0, int Scores = 0, int Skins = 0, int Collections = 0, int Skipped = 0)
    {
        /// <summary>
        /// Whether there is anything new of some kinds of content.
        /// </summary>
        public bool HasAny(LazerImportContent content, bool includeDeleted = false) =>
            (content.HasFlag(LazerImportContent.Beatmaps) && Beatmaps + UpdatedBeatmaps + (includeDeleted ? DeletedBeatmaps : 0) > 0)
            || (content.HasFlag(LazerImportContent.Scores) && Scores > 0)
            || (content.HasFlag(LazerImportContent.Skins) && Skins > 0)
            || (content.HasFlag(LazerImportContent.Collections) && Collections > 0);
    }
}
