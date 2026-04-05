#!/bin/bash
# Run OpenTWI (Theme Park Inc reimplementation)
set -e

export PATH="/home/linuxbrew/.linuxbrew/opt/dotnet@8/bin:$PATH"
export DOTNET_ROOT="/home/linuxbrew/.linuxbrew/opt/dotnet@8/libexec"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
export OPENTPI_DATA="${OPENTPI_DATA:-$SCRIPT_DIR/OGData/Data}"
# Log level: TRACE (default/all), INFO, WARNING, ERROR
export OPENTPI_LOGLEVEL="${OPENTPI_LOGLEVEL:-TRACE}"

cd "$(dirname "$0")/source"

# Ensure libdl.so exists for Veldrid Vulkan bindings (glibc only ships libdl.so.2)
BINDIR="OpenTWI/bin/Debug/net8.0"
if [ ! -f "$BINDIR/libdl.so" ]; then
    cp /usr/lib64/libdl.so.2 "$BINDIR/libdl.so" 2>/dev/null || \
    ln -sf /usr/lib64/libdl.so.2 "$BINDIR/libdl.so" 2>/dev/null || true
fi

exec dotnet run --project OpenTWI "$@"
