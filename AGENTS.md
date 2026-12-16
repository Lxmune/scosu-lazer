# scosu-lazer

## Keep the shared osu!lazer library compatible

Players switch between scosu and official osu!lazer using the same `client.realm` and `files` directory. Each client must be able to open the library after the other writes to it. The supported baseline is official osu!lazer 2026.1117.0, schema 52, Realm 20.1.0.

- Check upstream merges and dependency updates for schema changes. An upstream change can reach this fork before it ships in the supported official client. Schema 53 added `BeatmapSet.OnlineOffset` and caused the official client to set the library aside.
- Store scosu-only data separately. Mark extra model properties `[Ignored]` and use a separate per-library file when persistence is needed. See `osu.Game/Database/BeatmapOnlineOffsets.cs`. Preserve shared user settings during metadata refreshes.
- Keep the shared schema version, persisted names, types, nullability, links, indexes and keys compatible. Lowering a version constant alone cannot downgrade an existing Realm.
- Treat access errors, a disconnected drive, locks and unsupported schemas as recoverable failures. Preserve the active file and backups. Never replace a populated library with an empty database or silently merge a recovery file. Validate conversions on a separate copy before replacement and retain the original.
- Run tests on disposable data. Keep real user databases and their contents out of Git, logs and test fixtures.

## Before packaging

Run `bash check-realm.sh` from the client source tree with the .NET SDK on PATH. The portable script and tag release workflow run this check automatically. Run it manually for custom publish commands. A failed check blocks packaging.

`osu.Game.Tests/Database/OfficialRealm52.txt` records the schema read from ppy/osu commit `8cb6e6e68db6ad3387004c004ed2eb5f9728be37`. The test compares the runtime schema with that independent reference. Never regenerate it from scosu or change it just to make a test pass.

When deliberately updating the supported official version, capture its schema from the released upstream code using the format in `RealmCompatibilityTests.describeSchema`. Test populated libraries in both directions in separate processes, including reopening after edits, upgrading existing scosu libraries, and interrupted recovery. Verify scores, file links, collections and local offsets. Update the baseline and these instructions together only once compatibility is demonstrated.
