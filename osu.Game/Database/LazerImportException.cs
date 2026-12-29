// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Database
{
    /// <summary>
    /// An import from osu!lazer which can't be done, with a message for the user.
    /// </summary>
    public class LazerImportException : Exception, IHasLocalisableMessage
    {
        public LocalisableString LocalisableMessage { get; }

        public LazerImportException(LocalisableString message, Exception? inner = null)
            : base(message.ToEnglish(), inner)
        {
            LocalisableMessage = message;
        }
    }
}
