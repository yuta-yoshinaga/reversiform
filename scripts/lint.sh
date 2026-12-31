#!/usr/bin/env bash
set -euo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
"$root/scripts/dotnet.sh" build "$root/tools/WinFormsBuildCheck/WinFormsBuildCheck.csproj" --no-incremental -warnaserror
exec "$root/scripts/dotnet.sh" build "$root/ReversiForm.Tests/ReversiForm.Tests.csproj" --no-incremental -warnaserror
