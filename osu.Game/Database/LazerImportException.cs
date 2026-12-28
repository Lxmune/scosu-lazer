// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Database
{
    /// <summary>
    /// An import from osu!lazer which can't be done, with a message for the user.
    /// </summary>
    public class LazerImportException : Exception
    {
        public LazerImportException(string message, Exception? inner = null)
            : base(message, inner)
        {
        }
    }
}
