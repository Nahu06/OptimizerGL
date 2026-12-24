#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [ "$#" -eq 0 ]; then
  echo "uso: scripts/extract-assets.sh <carpeta-de-RimWorld> [opciones]" >&2
  echo "  por defecto los assets se generan en: $ROOT/assets" >&2
  exit 2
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
export OPTIMIZERGL_ASSETS_DIR="${OPTIMIZERGL_ASSETS_DIR:-$ROOT/assets}"
exec "$DOTNET" run --project "$ROOT/tools/AssetExtractor/AssetExtractor.csproj" -c Release -- "$@"
