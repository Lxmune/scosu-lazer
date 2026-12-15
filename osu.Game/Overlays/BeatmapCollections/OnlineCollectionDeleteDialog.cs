// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics.Sprites;
using osu.Game.Overlays.Dialog;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Confirms permanent deletion of an online beatmap collection owned by the local user.
    /// </summary>
    public partial class OnlineCollectionDeleteDialog : DangerousActionDialog
    {
        public OnlineCollectionDeleteDialog(string collectionName, Action onConfirm)
        {
            Icon = FontAwesome.Solid.Trash;
            HeaderText = OnlineBeatmapCollectionStrings.DeleteHeader(collectionName);
            BodyText = OnlineBeatmapCollectionStrings.DeleteBody;
            DangerousAction = onConfirm;
        }
    }
}
