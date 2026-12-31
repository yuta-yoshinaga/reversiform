#!/usr/bin/env bash
set -euo pipefail

fail() { printf 'package-app: %s\n' "$*" >&2; exit 1; }
[[ $# == 3 ]] || fail 'usage: scripts/package-app.sh <app-dir> <version> <out-dir>'
app_dir=$1 version=$2 out_dir=$3
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail 'version must be X.Y.Z'
[[ -d $app_dir ]] || fail "app directory not found: $app_dir"
for name in ReversiForm.exe DOTNET-LICENSE.txt DOTNET-THIRD-PARTY-NOTICES.txt; do
  [[ -f $app_dir/$name ]] || fail "missing $name"
done
[[ $(find "$app_dir" -mindepth 1 -maxdepth 1 -type f | wc -l) -eq 3 ]] || fail 'app directory must contain exactly the exe and .NET notices'
[[ $(find "$app_dir" -mindepth 1 -maxdepth 1 | wc -l) -eq 3 ]] || fail 'app directory must contain exactly the exe and .NET notices'
[[ $(od -An -N2 -tx1 "$app_dir/ReversiForm.exe" | tr -d ' \n') == 4d5a ]] || fail 'exe must start with MZ'
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
[[ -f $root/LICENSE ]] || fail 'repository LICENSE not found'
command -v python3 >/dev/null || fail 'python3 is required'
zip_name="ReversiForm-$version.zip"
mkdir -p "$out_dir" || fail "cannot create output directory: $out_dir"
python3 -I - "$app_dir" "$root/LICENSE" "$out_dir/$zip_name" "$version" <<'PY'
import sys, zipfile
from pathlib import Path
app, license_path, output = map(Path, sys.argv[1:4])
# version is intentionally checked by the shell before any output is written.
with zipfile.ZipFile(output, 'w', compression=zipfile.ZIP_DEFLATED) as archive:
    base = f'ReversiForm-{sys.argv[4]}/'
    for name, source in [
        ('LICENSE', license_path),
        ('ReversiForm.exe', app/'ReversiForm.exe'),
        ('DOTNET-LICENSE.txt', app/'DOTNET-LICENSE.txt'),
        ('DOTNET-THIRD-PARTY-NOTICES.txt', app/'DOTNET-THIRD-PARTY-NOTICES.txt'),
    ]:
        archive.write(source, base + name)
PY
(cd "$out_dir" && sha256sum "$zip_name" > "$zip_name.sha256")
