# scosu-lazer

## Keep the shared osu!lazer library compatible

Some players still switch between scosu and official osu!lazer using the same `client.realm` and `files` directory, though choosing osu!lazer's folder offers the import first: sharing needs holding "Share anyway". Each client must be able to open the library after the other writes to it. The supported baseline is official osu!lazer 2026.1215.0 and later, schema 53, Realm 20.1.0.

- Check upstream merges and dependency updates for schema changes. An upstream change can reach this fork before it ships in the supported official client. Schema 53 added `BeatmapSet.OnlineOffset`: scosu had it before osu!lazer 2026.1117.0 did, which then set the library aside.
- **⚠️ Alert the maintainer of every change to the official database.** For each upstream sync and each client release, compare `schema_version` and the persisted models in the latest `-lazer` and `-tachyon` tags of ppy/osu with ours. On any difference, say so first and clearly (`⚠️⚠️ OSU! DATABASE CHANGE: 53 → 54 ⚠️⚠️`): what changed, since which official release, what happens to players who share their library, and what scosu has to do.
- osu!lazer can move the library to a version scosu doesn't know. `RealmAccess.openNewerLibrary` then opens it at its own version with everything in it (`RealmLibraryLayout`), after one backup. If something scosu needs is missing or changed, there's a new single link on an existing table, or the file format is newer, the library is left alone and `client_scosu.realm` is used until scosu is updated. Neither case deletes files, as both games share them. This only buys time: a change of meaning without a change of layout can't be detected, so still update scosu to every new version.
- A library is never upgraded without a copy of it (`RealmAccess.Upgrade.cs`): `client_v<version>_before_update_<time>.realm`. A shared one from an older version isn't upgraded either, as that osu!lazer would set it aside: scosu goes on with `client_scosu_copy.realm`, from then on, until the player stops sharing. The exception is an osu!lazer which can use it, going by the version in the logs it keeps in the folder. **Update `first_lazer_version` along with `schema_version`.** Copies are made with `RealmAccess.WriteCopy`, never by copying the bytes, and get their final name last.
- Store scosu-only data separately. Mark extra model properties `[Ignored]` and use a separate per-library file when persistence is needed. Preserve shared user settings during metadata refreshes: scosu's server never replaces an online offset, as osu!lazer resets the player's own offsets when it changes.
- Keep the shared schema version, persisted names, types, nullability, links, indexes and keys compatible. Lowering a version constant alone cannot downgrade an existing Realm.
- Treat access errors, a disconnected drive, locks and unsupported schemas as recoverable failures. Preserve the active file and backups. Never replace a populated library with an empty database or silently merge a recovery file. Validate conversions on a separate copy before replacement and retain the original.
- Run tests on disposable data. Keep real user databases and their contents out of Git, logs and test fixtures.

## Before packaging

Run `bash check-realm.sh` from the client source tree with the .NET SDK on PATH. The portable script and tag release workflow run this check automatically. Run it manually for custom publish commands. A failed check blocks packaging.

`osu.Game.Tests/Database/OfficialRealm53.txt` records the schema read from the official `ppy.osu.Game` 2026.1204.0 package, and `osu.Game.Tests/Resources/official-library-52.realm` is a made-up library written by the 2026.1124.0 one. The test compares the runtime schema with that independent reference. Never regenerate it from scosu or change it just to make a test pass.

When deliberately updating the supported official version, capture its schema from the released upstream code using the format in `RealmCompatibilityTests.describeSchema`. Test populated libraries in both directions in separate processes, including reopening after edits, upgrading existing scosu libraries, and interrupted recovery. Verify scores, file links, collections and local offsets. Update the baseline and these instructions together only once compatibility is demonstrated.
