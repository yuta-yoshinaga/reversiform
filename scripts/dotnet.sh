#!/usr/bin/env bash
set -uo pipefail
sdk_version=10.0
host_dotnet=$(command -v dotnet 2>/dev/null || true)
if [[ -n $host_dotnet ]] && "$host_dotnet" --list-sdks 2>/dev/null | grep -Eq "^${sdk_version//./\\.}\\."; then
  exec "$host_dotnet" "$@"
fi
if ! command -v docker >/dev/null 2>&1; then
  if [[ -n $host_dotnet ]]; then
    echo "dotnet.sh: host dotnet does not have a ${sdk_version} SDK, and docker is unavailable" >&2
  else
    echo 'dotnet.sh: dotnet and docker are both unavailable' >&2
  fi
  exit 127
fi
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)
current=$(pwd -P)
cache_root=${XDG_CACHE_HOME:-${HOME}/.cache}
cache="$cache_root/reversiform-dotnet"
if ! mkdir -p "$cache"; then
  echo "dotnet.sh: cannot create NuGet cache: $cache" >&2
  exit 1
fi
image=${REVERSIFORM_DOTNET_IMAGE:-mcr.microsoft.com/dotnet/sdk:$sdk_version}
uid=$(id -u)
gid=$(id -g)
workdir=$repo
case "$current/" in
  "$repo/"*) workdir=$current ;;
esac
name="reversiform-dotnet-$$-${RANDOM:-0}"
cleanup() {
  docker kill "$name" >/dev/null 2>&1 || true
}
interrupted=0
trap 'interrupted=130; cleanup' INT
trap 'interrupted=143; cleanup' TERM
# IPv6 が届かない環境で NuGet の復元が止まるため。
args=(run --rm --init --name "$name" --user "$uid:$gid" -v "$repo:$repo:rw" -v "$cache:/home/dev:rw" -w "$workdir" -e HOME=/home/dev -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 -e DOTNET_SYSTEM_NET_DISABLEIPV6=1 "$image" dotnet)
docker "${args[@]}" "$@" <&0 &
docker_pid=$!
set +e
wait "$docker_pid"
status=$?
set -e
if (( interrupted )); then exit "$interrupted"; fi
exit "$status"
