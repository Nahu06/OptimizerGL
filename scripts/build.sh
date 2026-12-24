#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GAME_DIR="${1:-${OPTIMIZERGL_GAME_DIR:-}}"
if [ -z "$GAME_DIR" ]; then
  echo "uso: scripts/build.sh <carpeta-de-RimWorld>" >&2
  echo "  o definí OPTIMIZERGL_GAME_DIR=/ruta/a/RimWorld" >&2
  exit 2
fi
if [ ! -d "$GAME_DIR" ]; then
  echo "no existe la carpeta de RimWorld: $GAME_DIR" >&2
  exit 2
fi
if [ "$#" -gt 0 ]; then
  shift
fi
DOTNET="${DOTNET:-}"
if [ -z "$DOTNET" ]; then
  if command -v dotnet >/dev/null 2>&1; then
    DOTNET="dotnet"
  elif [ -x "$HOME/.dotnet/dotnet" ]; then
    DOTNET="$HOME/.dotnet/dotnet"
  else
    echo "no se encontró dotnet (.NET 10). Instalalo o definí DOTNET=/ruta/a/dotnet" >&2
    exit 2
  fi
fi
"$DOTNET" build "$ROOT/src/RimWorld.Host/RimWorld.Host.csproj" -c Release -p:GameDir="$GAME_DIR" "$@"
"$DOTNET" build "$ROOT/tools/AssetExtractor/AssetExtractor.csproj" -c Release
exec "$DOTNET" build "$ROOT/launcher/OptimizerGL.Launcher/OptimizerGL.Launcher.csproj" -c Release
