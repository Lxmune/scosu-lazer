// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuCollectionErrorStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuCollectionError";

        /// <summary>
        /// "The online collection changed since this preview. Nothing was changed; review it again."
        /// </summary>
        public static LocalisableString OnlineChanged => new TranslatableString(getKey(@"online_changed"), @"The online collection changed since this preview. Nothing was changed; review it again.");

        /// <summary>
        /// "That file doesn't exist. Check the path."
        /// </summary>
        public static LocalisableString FileMissing => new TranslatableString(getKey(@"file_missing"), @"That file doesn't exist. Check the path.");

        /// <summary>
        /// "That file couldn't be opened. Check that it is a file you can read."
        /// </summary>
        public static LocalisableString FileUnreadable => new TranslatableString(getKey(@"file_unreadable"), @"That file couldn't be opened. Check that it is a file you can read.");

        /// <summary>
        /// "A collection in this import was deleted since the preview. Nothing was changed; import the file again."
        /// </summary>
        public static LocalisableString ImportTargetDeleted => new TranslatableString(getKey(@"import_target_deleted"), @"A collection in this import was deleted since the preview. Nothing was changed; import the file again.");

        /// <summary>
        /// "That local collection no longer exists."
        /// </summary>
        public static LocalisableString LocalMissing => new TranslatableString(getKey(@"local_missing"), @"That local collection no longer exists.");

        /// <summary>
        /// "The online collection was deleted or made private. Local copies are kept."
        /// </summary>
        public static LocalisableString OnlineUnavailable => new TranslatableString(getKey(@"online_unavailable"), @"The online collection was deleted or made private. Local copies are kept.");

        /// <summary>
        /// "The server sent an unexpected answer. Nothing on this device was changed."
        /// </summary>
        public static LocalisableString UnexpectedAnswer => new TranslatableString(getKey(@"unexpected_answer"), @"The server sent an unexpected answer. Nothing on this device was changed.");

        /// <summary>
        /// "This server can't safely update online collections yet."
        /// </summary>
        public static LocalisableString UpdatesUnsupported => new TranslatableString(getKey(@"updates_unsupported"), @"This server can't safely update online collections yet.");

        /// <summary>
        /// "The online collection is gone, or this server can't update it. Nothing was changed."
        /// </summary>
        public static LocalisableString OnlineGone => new TranslatableString(getKey(@"online_gone"), @"The online collection is gone, or this server can't update it. Nothing was changed.");

        /// <summary>
        /// "The online collection was updated, but the local one was deleted meanwhile."
        /// </summary>
        public static LocalisableString LocalDeletedMeanwhile => new TranslatableString(getKey(@"local_deleted_meanwhile"), @"The online collection was updated, but the local one was deleted meanwhile.");

        /// <summary>
        /// "This was already done. Review the collection again."
        /// </summary>
        public static LocalisableString AlreadyDone => new TranslatableString(getKey(@"already_done"), @"This was already done. Review the collection again.");

        /// <summary>
        /// "Sign in to use online collections."
        /// </summary>
        public static LocalisableString SignInRequired => new TranslatableString(getKey(@"sign_in_required"), @"Sign in to use online collections.");

        /// <summary>
        /// "You signed out or switched accounts, so nothing further was done."
        /// </summary>
        public static LocalisableString AccountChanged => new TranslatableString(getKey(@"account_changed"), @"You signed out or switched accounts, so nothing further was done.");

        /// <summary>
        /// "The local collection changed since this preview. Nothing was changed; review it again."
        /// </summary>
        public static LocalisableString LocalChanged => new TranslatableString(getKey(@"local_changed"), @"The local collection changed since this preview. Nothing was changed; review it again.");

        /// <summary>
        /// "This server doesn't support collection sync yet."
        /// </summary>
        public static LocalisableString SyncUnsupported => new TranslatableString(getKey(@"sync_unsupported"), @"This server doesn't support collection sync yet.");

        /// <summary>
        /// "The server is busy. Try again in {0:0}s."
        /// </summary>
        public static LocalisableString ServerBusyFor(double seconds) => new TranslatableString(getKey(@"server_busy_for"), @"The server is busy. Try again in {0:0}s.", seconds);

        /// <summary>
        /// "Can't reach the server right now. Try again in a moment."
        /// </summary>
        public static LocalisableString ServerUnreachable => new TranslatableString(getKey(@"server_unreachable"), @"Can't reach the server right now. Try again in a moment.");

        /// <summary>
        /// "Couldn't reach the server. Check your connection and try again."
        /// </summary>
        public static LocalisableString ConnectionFailed => new TranslatableString(getKey(@"connection_failed"), @"Couldn't reach the server. Check your connection and try again.");

        /// <summary>
        /// "The server is busy. Try again in a moment."
        /// </summary>
        public static LocalisableString ServerBusy => new TranslatableString(getKey(@"server_busy"), @"The server is busy. Try again in a moment.");

        /// <summary>
        /// "The server refused that. Sign in again and retry."
        /// </summary>
        public static LocalisableString ServerRefused => new TranslatableString(getKey(@"server_refused"), @"The server refused that. Sign in again and retry.");

        /// <summary>
        /// "The server couldn't find that."
        /// </summary>
        public static LocalisableString ServerNotFound => new TranslatableString(getKey(@"server_not_found"), @"The server couldn't find that.");

        /// <summary>
        /// "The server had a problem. Try again in a moment."
        /// </summary>
        public static LocalisableString ServerError => new TranslatableString(getKey(@"server_error"), @"The server had a problem. Try again in a moment.");

        /// <summary>
        /// "The server rejected that request."
        /// </summary>
        public static LocalisableString ServerRejected => new TranslatableString(getKey(@"server_rejected"), @"The server rejected that request.");

        /// <summary>
        /// "The file contains a malformed string length."
        /// </summary>
        public static LocalisableString FileMalformedString => new TranslatableString(getKey(@"file_malformed_string"), @"The file contains a malformed string length.");

        /// <summary>
        /// "The file contains a string longer than supported."
        /// </summary>
        public static LocalisableString FileStringTooLong => new TranslatableString(getKey(@"file_string_too_long"), @"The file contains a string longer than supported.");

        /// <summary>
        /// "The file is not a valid osu! collection database."
        /// </summary>
        public static LocalisableString FileInvalidDatabase => new TranslatableString(getKey(@"file_invalid_database"), @"The file is not a valid osu! collection database.");

        /// <summary>
        /// "The file ends unexpectedly (truncated or damaged)."
        /// </summary>
        public static LocalisableString FileEndsUnexpectedly => new TranslatableString(getKey(@"file_ends_unexpectedly"), @"The file ends unexpectedly (truncated or damaged).");

        /// <summary>
        /// "The file claims {0} collection, outside the supported range.|The file claims {0} collections, outside the supported range."
        /// </summary>
        public static LocalisableString CollectionsOutOfRange(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"collections_out_of_range"), @"The file claims {0} collection, outside the supported range.|The file claims {0} collections, outside the supported range.", count), count, '|');

        /// <summary>
        /// "The file is truncated: it claims {0} collection.|The file is truncated: it claims {0} collections."
        /// </summary>
        public static LocalisableString CollectionsTruncated(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"collections_truncated"), @"The file is truncated: it claims {0} collection.|The file is truncated: it claims {0} collections.", count), count, '|');

        /// <summary>
        /// "The file claims {0} map, outside the supported range.|The file claims {0} maps, outside the supported range."
        /// </summary>
        public static LocalisableString MapsOutOfRange(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"maps_out_of_range"), @"The file claims {0} map, outside the supported range.|The file claims {0} maps, outside the supported range.", count), count, '|');

        /// <summary>
        /// "The file is truncated: it claims {0} map.|The file is truncated: it claims {0} maps."
        /// </summary>
        public static LocalisableString MapsTruncated(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"maps_truncated"), @"The file is truncated: it claims {0} map.|The file is truncated: it claims {0} maps.", count), count, '|');

        /// <summary>
        /// "The file claims {0} hash, outside the supported range.|The file claims {0} hashes, outside the supported range."
        /// </summary>
        public static LocalisableString HashesOutOfRange(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"hashes_out_of_range"), @"The file claims {0} hash, outside the supported range.|The file claims {0} hashes, outside the supported range.", count), count, '|');

        /// <summary>
        /// "The file is truncated: it claims {0} hash.|The file is truncated: it claims {0} hashes."
        /// </summary>
        public static LocalisableString HashesTruncated(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"hashes_truncated"), @"The file is truncated: it claims {0} hash.|The file is truncated: it claims {0} hashes.", count), count, '|');

        /// <summary>
        /// "The file is empty."
        /// </summary>
        public static LocalisableString FileEmpty => new TranslatableString(getKey(@"file_empty"), @"The file is empty.");

        /// <summary>
        /// "The file is larger than the supported {0} MiB."
        /// </summary>
        public static LocalisableString FileTooLarge(int size) => new TranslatableString(getKey(@"file_too_large"), @"The file is larger than the supported {0} MiB.", size);

        /// <summary>
        /// "The file holds more than {0:N0} maps."
        /// </summary>
        public static LocalisableString FileTooManyMaps(int limit) => new TranslatableString(getKey(@"file_too_many_maps"), @"The file holds more than {0:N0} maps.", limit);

        /// <summary>
        /// "This is not a collection.db or .osdb file."
        /// </summary>
        public static LocalisableString FileUnknownFormat => new TranslatableString(getKey(@"file_unknown_format"), @"This is not a collection.db or .osdb file.");

        /// <summary>
        /// "The file has unexpected data after its last collection."
        /// </summary>
        public static LocalisableString FileTrailingData => new TranslatableString(getKey(@"file_trailing_data"), @"The file has unexpected data after its last collection.");

        /// <summary>
        /// "Unsupported .osdb version "{0}"."
        /// </summary>
        public static LocalisableString OsdbUnsupportedVersion(string version) => new TranslatableString(getKey(@"osdb_unsupported_version"), @"Unsupported .osdb version ""{0}"".", version);

        /// <summary>
        /// "The .osdb file's compressed data is damaged."
        /// </summary>
        public static LocalisableString OsdbDamagedData => new TranslatableString(getKey(@"osdb_damaged_data"), @"The .osdb file's compressed data is damaged.");

        /// <summary>
        /// "The .osdb file's header is inconsistent."
        /// </summary>
        public static LocalisableString OsdbInconsistentHeader => new TranslatableString(getKey(@"osdb_inconsistent_header"), @"The .osdb file's header is inconsistent.");

        /// <summary>
        /// "The .osdb file's footer is invalid; it may be damaged."
        /// </summary>
        public static LocalisableString OsdbInvalidFooter => new TranslatableString(getKey(@"osdb_invalid_footer"), @"The .osdb file's footer is invalid; it may be damaged.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
