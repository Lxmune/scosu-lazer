// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Database
{
    /// <summary>
    /// How the library shared with osu!lazer is being used.
    /// </summary>
    public enum RealmLibraryState
    {
        /// <summary>
        /// The library is at the version scosu knows.
        /// </summary>
        Current,

        /// <summary>
        /// osu!lazer updated the library to a version scosu doesn't know yet. It only has things scosu can ignore on top, so it's in use.
        /// </summary>
        Newer,

        /// <summary>
        /// osu!lazer updated the library to a version scosu can't use. It's left alone, and a separate one is in use until scosu is updated.
        /// </summary>
        Separate,
    }
}
