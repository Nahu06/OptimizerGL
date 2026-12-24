#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DLL="$ROOT/src/RimWorld.Host/bin/Release/net10.0/OptimizerGL.dll"
if [ ! -f "$DLL" ]; then
  echo "no se encontró $DLL" >&2
  echo "compilá primero con: scripts/build.sh <carpeta-de-RimWorld>" >&2
  exit 2
fi
if [ "$#" -eq 0 ]; then
  echo "uso: scripts/run.sh --game-dir <carpeta-de-RimWorld> [opciones]" >&2
  echo "  o:   scripts/run.sh <carpeta-de-RimWorld> [opciones]" >&2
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
exec "$DOTNET" "$DLL" --portable --portable-root "$ROOT" "$@"
