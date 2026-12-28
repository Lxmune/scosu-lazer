// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Overlays.Dialog;

namespace osu.Game.Overlays.Settings.Sections.General
{
    /// <summary>
    /// Asks before giving scosu its own copy of the library it shares with osu!lazer.
    /// </summary>
    public partial class StopSharingDialog : ConfirmDialog
    {
        public StopSharingDialog(LazerImportManager importManager, LocalisableString? header = null)
            : base(header ?? ScosuImportStrings.StopSharingHeader, () => importManager.StopSharing())
        {
            BodyText = ScosuImportStrings.StopSharingDescription;
        }
    }
}
