#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GAME_DIR="${1:-${OPTIMIZERGL_GAME_DIR:-}}"
if [ -z "$GAME_DIR" ]; then
  echo "uso: scripts/package-windows.sh <carpeta-de-RimWorld>" >&2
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

VERSION="${VERSION:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/launcher/OptimizerGL.Launcher/OptimizerGL.Launcher.csproj" | head -n 1)}"
VERSION="${VERSION:-0.5.0}"
BUILD_ROOT="$ROOT/build/windows"
STAGE="$BUILD_ROOT/stage"
OUTDIR="$ROOT/dist"
OUTPUT="$OUTDIR/OptimizerGL-${VERSION}-win-x64.zip"

echo "[windows] OptimizerGL $VERSION"
rm -rf "$STAGE"
mkdir -p "$STAGE/engine" "$STAGE/extractor" "$STAGE/assets" "$OUTDIR"

echo "[windows] publicando motor self-contained (win-x64)..."
"$DOTNET" publish "$ROOT/src/RimWorld.Host/RimWorld.Host.csproj" -c Release -r win-x64 --self-contained true -p:GameDir="$GAME_DIR" -o "$STAGE/engine" "$@"
echo "[windows] publicando extractor self-contained (win-x64)..."
"$DOTNET" publish "$ROOT/tools/AssetExtractor/AssetExtractor.csproj" -c Release -r win-x64 --self-contained true -o "$STAGE/extractor" "$@"
echo "[windows] publicando launcher self-contained (win-x64)..."
"$DOTNET" publish "$ROOT/launcher/OptimizerGL.Launcher/OptimizerGL.Launcher.csproj" -c Release -r win-x64 --self-contained true -o "$STAGE" "$@"

find "$STAGE" -type f -name '*.pdb' -delete
touch "$STAGE/assets/.keep"

OPENAL_ZIP="$ROOT/build/tools/openal-soft-1.25.2-bin.zip"
mkdir -p "$(dirname "$OPENAL_ZIP")"
if [ ! -f "$OPENAL_ZIP" ]; then
  echo "[windows] descargando OpenAL Soft 1.25.2..."
  curl -fL --retry 3 --max-time 300 -o "$OPENAL_ZIP" "https://openal-soft.org/openal-binaries/openal-soft-1.25.2-bin.zip"
fi
python3 - "$OPENAL_ZIP" "$STAGE/engine" <<'PY'
import sys, zipfile
archive, dest = sys.argv[1], sys.argv[2]
targets = {
    "openal-soft-1.25.2-bin/router/Win64/OpenAL32.dll": dest + "/OpenAL32.dll",
    "openal-soft-1.25.2-bin/bin/Win64/soft_oal.dll": dest + "/soft_oal.dll",
}
with zipfile.ZipFile(archive) as zf:
    for source, target in targets.items():
        with zf.open(source) as src, open(target, "wb") as out:
            out.write(src.read())
PY
if [ ! -f "$STAGE/engine/OpenAL32.dll" ] || [ ! -f "$STAGE/engine/soft_oal.dll" ]; then
  echo "[windows][error] falta OpenAL32.dll/soft_oal.dll en el paquete" >&2
  exit 1
fi

DOCDIR="$STAGE/docs"
mkdir -p "$DOCDIR"
for file in README.md DISCLAIMER.md TRADEMARKS.md LICENSE THIRD-PARTY-NOTICES.md CONTRIBUTING.md SECURITY.md; do
  if [ -f "$ROOT/$file" ]; then
    cp "$ROOT/$file" "$DOCDIR/"
  fi
done
if [ -d "$ROOT/LICENSES" ]; then
  cp -a "$ROOT/LICENSES" "$DOCDIR/"
fi
if [ -d "$ROOT/docs" ]; then
  cp -a "$ROOT/docs" "$DOCDIR/docs"
fi
cp "$ROOT/resources/OptimizerGL.png" "$STAGE/OptimizerGL.png" 2>/dev/null || true

forbidden="$(find "$STAGE" -type f \( -iname 'Assembly-CSharp.dll' -o -iname 'Brutal.Core.Logging.dll' -o -iname 'Brutal.Core.*.dll' -o -iname 'Assets.zip' -o -iname 'EULA.txt' -o -iname 'Prefs.xml' -o -iname '*.rws' \) -print)"
if [ -n "$forbidden" ]; then
  echo "[windows][error] archivos prohibidos en el paquete:" >&2
  echo "$forbidden" >&2
  exit 1
fi
for forbidden_dir in data Saves config libs; do
  if [ -e "$STAGE/$forbidden_dir" ]; then
    echo "[windows][error] directorio prohibido en el paquete: $STAGE/$forbidden_dir" >&2
    exit 1
  fi
done
if [ ! -f "$STAGE/OptimizerGLLauncher.exe" ] || [ ! -f "$STAGE/engine/OptimizerGL.exe" ] || [ ! -f "$STAGE/extractor/AssetExtractor.exe" ]; then
  echo "[windows][error] faltan ejecutables self-contained en el paquete" >&2
  exit 1
fi
for native in libSkiaSharp.dll libHarfBuzzSharp.dll; do
  if ! find "$STAGE" -iname "$native" -print -quit | grep -q .; then
    echo "[windows][error] falta el nativo $native en el paquete" >&2
    exit 1
  fi
done

echo "[windows] generando $OUTPUT..."
rm -f "$OUTPUT" "$OUTPUT.sha256"
python3 - "$STAGE" "$OUTPUT" <<'PY'
import os, sys, zipfile
stage, output = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
    for base, dirs, files in os.walk(stage):
        dirs.sort()
        for name in sorted(files):
            path = os.path.join(base, name)
            zf.write(path, os.path.relpath(path, stage))
PY
HASH="$(sha256sum "$OUTPUT" | awk '{print $1}')"
printf '%s  %s\n' "$HASH" "$(basename "$OUTPUT")" > "$OUTPUT.sha256"
echo "[windows] listo: $OUTPUT"
echo "[windows] sha256: $HASH"
ls -lh "$OUTPUT"
