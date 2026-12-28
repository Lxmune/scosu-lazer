// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Overlays.Dialog;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Overlays.Settings.Sections.General
{
    /// <summary>
    /// Offers the import when osu!lazer's folder is chosen for scosu. Sharing it is still possible, by holding the red button.
    /// </summary>
    public partial class ImportInsteadDialog : PopupDialog
    {
        public ImportInsteadDialog(Action import, Action shareAnyway)
        {
            HeaderText = ScosuImportStrings.ImportInsteadHeader;
            BodyText = ScosuImportStrings.ImportInsteadDescription;
            Icon = FontAwesome.Solid.ExclamationTriangle;

            Buttons = new PopupDialogButton[]
            {
                new PopupDialogOkButton
                {
                    Text = ScosuImportStrings.ImportButton,
                    Action = import,
                },
                new PopupDialogDangerousButton
                {
                    Text = ScosuImportStrings.ShareAnyway,
                    Action = shareAnyway,
                },
                new PopupDialogCancelButton
                {
                    Text = WebCommonStrings.ButtonsCancel,
                },
            };
        }
    }
}
