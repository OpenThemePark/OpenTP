#!/bin/sh
set -eu
base=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
export DOTNET_ROOT="$base/runtime" DOTNET_MULTILEVEL_LOOKUP=0 DOTNET_CLI_TELEMETRY_OPTOUT=1
export PATH="$DOTNET_ROOT:$PATH"
profile=${OPENTPI_PROFILE_ROOT:-${XDG_DATA_HOME:-"$HOME/.local/share"}/OpenTPI}
export XDG_DATA_HOME="$profile" OPENTPI_MODS="${OPENTPI_MODS:-$profile/mods}"
umask 077
mkdir -p "$profile/godot/app_userdata/OpenPark/shader_cache" "$OPENTPI_MODS" "${XDG_CACHE_HOME:-$HOME/.cache}" "${XDG_CONFIG_HOME:-$HOME/.config}"
cd "$base/game"
exec "$base/engine/godot" --path . --rendering-method gl_compatibility --windowed --resolution 1280x720 "$@"
