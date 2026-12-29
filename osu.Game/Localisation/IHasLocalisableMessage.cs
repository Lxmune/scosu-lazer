// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// An exception whose message is written for the player. Its <see cref="System.Exception.Message"/> is the same in English, for the logs.
    /// </summary>
    public interface IHasLocalisableMessage
    {
        LocalisableString LocalisableMessage { get; }
    }
}
