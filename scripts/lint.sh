#!/usr/bin/env bash
set -euo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)
"$root/scripts/dotnet.sh" build "$root/ReversiForm/ReversiForm.csproj" --no-incremental -warnaserror
"$root/scripts/dotnet.sh" build "$root/ReversiForm.Tests/ReversiForm.Tests.csproj" --no-incremental -warnaserror
"$root/scripts/dotnet.sh" build "$root/tools/UpdateTest/UpdateTest.csproj" --no-incremental -warnaserror
