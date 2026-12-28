// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Configuration;
using osu.Framework.Platform;

namespace osu.Game.Configuration
{
    public class StorageConfigManager : IniConfigManager<StorageConfig>
    {
        protected override string Filename => "storage.ini";

        public StorageConfigManager(Storage storage)
            : base(storage)
        {
        }

        protected override void InitialiseDefaults()
        {
            base.InitialiseDefaults();

            SetDefault(StorageConfig.FullPath, string.Empty);
            SetDefault(StorageConfig.SharedNoticeShown, false);
        }
    }

    public enum StorageConfig
    {
        FullPath,

        /// <summary>
        /// Whether the player was told about the risks of sharing osu!lazer's library.
        /// Not in game.ini: osu!lazer drops the settings it doesn't know when that is shared too.
        /// </summary>
        SharedNoticeShown,
    }
}
