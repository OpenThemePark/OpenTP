#!/bin/sh
# Never echo log text, file names, environment values or arbitrary paths.
set -eu
base=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
profile=${OPENTPI_PROFILE_ROOT:-${XDG_DATA_HOME:-"$HOME/.local/share"}/OpenTPI}
logs="$profile/godot/app_userdata/OpenPark/logs/godot.log"
umask 077
[ -r "$logs" ] || { echo "Lancez OpenTPI avant de créer le diagnostic." >&2; exit 1; }
file=$(mktemp "$profile/Diagnostic-XXXXXXXX.txt")
{
 printf 'OpenTPI Linux x86_64\n'
 sha256sum < "$base/game/.godot/mono/temp/bin/Debug/OpenTP.dll" | cut -d' ' -f1
 LC_ALL=C awk '
 /^ERROR:/ {err++}
 /^WARNING:/ {warn++}
 /SCRIPT ERROR/ {script++}
 /Unhandled exception/ {fatal++}
 /\[LevelLoader\] Loading / {load++}
 /\[Save\]/ {save++}
 /\[World\]/ {world++}
 /\[Advisor\]/ {advisor++}
 /\[LevelLoader\] MISS/ {missing++}
 END{printf "Erreurs %d\nAvertissements %d\nScripts %d\nExceptions %d\nChargements %d\nSauvegardes %d\nWorld %d\nConseiller %d\nRessources manquantes %d\n",err,warn,script,fatal,load,save,world,advisor,missing}' "$logs"
} > "$file"
printf 'Diagnostic enregistré dans %s\n' "$file"
