// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Input.Bindings;

namespace osu.Game.Input.Bindings
{
    /// <summary>
    /// A container which can tell the key bindings it uses right now, as the player has set them.
    /// </summary>
    internal interface IActiveKeyBindings
    {
        IEnumerable<IKeyBinding> ActiveBindings { get; }
    }
}
