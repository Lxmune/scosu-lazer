// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Configuration
{
    /// <summary>
    /// What to do at startup when osu!lazer has maps which scosu doesn't.
    /// </summary>
    public enum LazerImportMode
    {
        [LocalisableDescription(typeof(ScosuImportStrings), nameof(ScosuImportStrings.StartupAsk))]
        Ask,

        [LocalisableDescription(typeof(ScosuImportStrings), nameof(ScosuImportStrings.StartupAutomatic))]
        Automatic,

        [LocalisableDescription(typeof(ScosuImportStrings), nameof(ScosuImportStrings.StartupNothing))]
        Nothing
    }
}
