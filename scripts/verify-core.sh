#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
dotnet --version
dotnet restore Wizzard.Combat.Framework.slnx --locked-mode
dotnet build Wizzard.Combat.Framework.slnx -c Release --no-restore -warnaserror
dotnet test Wizzard.Combat.Framework.slnx -c Release --no-build --results-directory artifacts/test-results --logger 'trx;LogFileName=combat.trx'
dotnet run --project src/Wizzard.Combat.Demo/Wizzard.Combat.Demo.csproj -c Release --no-build
