// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Configuration;
using osu.Framework.Platform;

namespace osu.Game.Configuration
{
    public class StorageConfigManager : IniConfigManager<StorageConfig>
    {
        protected override string Filename => "storage.ini";

        /// <summary>
        /// The location in the file. Has no initialiser as the base constructor already loads.
        /// </summary>
        private string? savedPath;

        public StorageConfigManager(Storage storage)
            : base(storage)
        {
        }

        protected override void InitialiseDefaults()
        {
            base.InitialiseDefaults();

            SetDefault(StorageConfig.FullPath, string.Empty);
        }

        protected override void PerformLoad()
        {
            base.PerformLoad();

            savedPath = Get<string>(StorageConfig.FullPath);
        }

        protected override bool PerformSave()
        {
            string path = Get<string>(StorageConfig.FullPath);

            // Loading counts as a change, so this would write the same file at every start. On a full drive that can empty it, losing the folder of the player's library.
            if (path == savedPath)
                return true;

            if (!base.PerformSave())
                return false;

            savedPath = path;
            return true;
        }
    }

    public enum StorageConfig
    {
        FullPath,
    }
}
