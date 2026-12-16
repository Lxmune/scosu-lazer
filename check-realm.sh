#!/usr/bin/env bash
# Run against a temporary library before packaging any desktop client.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"

# Select the schema test separately so recovery tests cannot mask a missing baseline check.
run_realm_tests() {
    local filter=$1
    shift
    "${DOTNET_EXE:-dotnet}" test osu.Game.Tests -c Release "$@" --filter "$filter" \
        -- RunConfiguration.TreatNoTestsAsError=true
}

run_realm_tests 'FullyQualifiedName=osu.Game.Tests.Database.RealmCompatibilityTests.TestMatchesOfficialRealmSchema' "$@"
run_realm_tests '(FullyQualifiedName~osu.Game.Tests.Database.RealmCompatibilityTests&FullyQualifiedName!~TestMatchesOfficialRealmSchema)|FullyQualifiedName~osu.Game.Tests.Database.GeneralUsageTests.TestDatabaseAccessFailurePreservesExistingRealm' --no-build
