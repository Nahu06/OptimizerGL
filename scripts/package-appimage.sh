#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GAME_DIR="${1:-${OPTIMIZERGL_GAME_DIR:-}}"
if [ -z "$GAME_DIR" ]; then
  echo "uso: scripts/package-appimage.sh <carpeta-de-RimWorld>" >&2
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

if [ ! -f "$ROOT/resources/OptimizerGL.png" ] || [ ! -f "$ROOT/resources/OptimizerGL.desktop" ]; then
  echo "faltan resources/OptimizerGL.png o resources/OptimizerGL.desktop" >&2
  exit 2
fi

VERSION="${VERSION:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/launcher/OptimizerGL.Launcher/OptimizerGL.Launcher.csproj" | head -n 1)}"
VERSION="${VERSION:-0.3.2}"
BUILD_ROOT="$ROOT/build/appimage"
APPDIR="$BUILD_ROOT/OptimizerGL.AppDir"
OUTDIR="$ROOT/dist"
OUTPUT="$OUTDIR/OptimizerGL-${VERSION}-x86_64.AppImage"

echo "[appimage] OptimizerGL $VERSION"
rm -rf "$APPDIR"
mkdir -p "$APPDIR" "$OUTDIR"

echo "[appimage] publicando motor self-contained (linux-x64)..."
"$DOTNET" publish "$ROOT/src/RimWorld.Host/RimWorld.Host.csproj" -c Release -r linux-x64 --self-contained true -p:GameDir="$GAME_DIR" -o "$APPDIR/engine" "$@"
echo "[appimage] publicando extractor self-contained (linux-x64)..."
"$DOTNET" publish "$ROOT/tools/AssetExtractor/AssetExtractor.csproj" -c Release -r linux-x64 --self-contained true -o "$APPDIR/extractor" "$@"
echo "[appimage] publicando launcher self-contained (linux-x64)..."
"$DOTNET" publish "$ROOT/launcher/OptimizerGL.Launcher/OptimizerGL.Launcher.csproj" -c Release -r linux-x64 --self-contained true -o "$APPDIR/launcher" "$@"

find "$APPDIR" -type f -name '*.pdb' -delete

DOCDIR="$APPDIR/usr/share/doc/OptimizerGL"
mkdir -p "$DOCDIR" "$APPDIR/usr/share/applications" "$APPDIR/usr/share/icons/hicolor/512x512/apps"
for file in README.md DISCLAIMER.md TRADEMARKS.md LICENSE THIRD-PARTY-NOTICES.md CONTRIBUTING.md SECURITY.md; do
  if [ -f "$ROOT/$file" ]; then
    cp "$ROOT/$file" "$DOCDIR/"
  fi
done
cp -a "$ROOT/LICENSES" "$DOCDIR/"
if [ -d "$ROOT/docs" ]; then
  cp -a "$ROOT/docs" "$DOCDIR/"
fi
install -m 644 "$ROOT/resources/OptimizerGL.desktop" "$APPDIR/OptimizerGL.desktop"
install -m 644 "$ROOT/resources/OptimizerGL.desktop" "$APPDIR/usr/share/applications/OptimizerGL.desktop"
install -m 644 "$ROOT/resources/OptimizerGL.png" "$APPDIR/OptimizerGL.png"
install -m 644 "$ROOT/resources/OptimizerGL.png" "$APPDIR/usr/share/icons/hicolor/512x512/apps/OptimizerGL.png"
ln -sf launcher/OptimizerGLLauncher "$APPDIR/OptimizerGLLauncher"
ln -sf OptimizerGL.png "$APPDIR/.DirIcon"

cat > "$APPDIR/AppRun" <<'EOF'
#!/bin/sh
set -eu
APPDIR="${APPDIR:-$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)}"
export OPTIMIZERGL_APP_DIR="$APPDIR"
if [ -z "${OPTIMIZERGL_PORTABLE_ROOT:-}" ]; then
  DATA_HOME="${XDG_DATA_HOME:-$HOME/.local/share}"
  export OPTIMIZERGL_PORTABLE_ROOT="$DATA_HOME/OptimizerGL"
fi
mkdir -p "$OPTIMIZERGL_PORTABLE_ROOT"
exec "$APPDIR/launcher/OptimizerGLLauncher" "$@"
EOF
chmod 755 "$APPDIR/AppRun"
chmod 755 "$APPDIR/launcher/OptimizerGLLauncher" "$APPDIR/engine/OptimizerGL" "$APPDIR/extractor/AssetExtractor"

forbidden="$(find "$APPDIR" -type f \( -name 'Assembly-CSharp.dll' -o -name 'Brutal.Core.Logging.dll' -o -name 'Brutal.Core.*.dll' -o -name 'Assets.zip' -o -name 'EULA.txt' -o -name 'Prefs.xml' -o -name '*.rws' -o -name 'Dev' \) -print)"
if [ -n "$forbidden" ]; then
  echo "[appimage][error] archivos prohibidos en el paquete:" >&2
  echo "$forbidden" >&2
  exit 1
fi
for forbidden_dir in assets data Saves config libs; do
  if [ -e "$APPDIR/$forbidden_dir" ]; then
    echo "[appimage][error] directorio prohibido en el paquete: $APPDIR/$forbidden_dir" >&2
    exit 1
  fi
done
if [ ! -x "$APPDIR/launcher/OptimizerGLLauncher" ] || [ ! -x "$APPDIR/engine/OptimizerGL" ] || [ ! -x "$APPDIR/extractor/AssetExtractor" ]; then
  echo "[appimage][error] faltan ejecutables self-contained en el AppDir" >&2
  exit 1
fi

TOOL="${APPIMAGETOOL:-$ROOT/build/tools/appimagetool-x86_64.AppImage}"
if [ ! -x "$TOOL" ]; then
  if command -v appimagetool >/dev/null 2>&1; then
    TOOL="$(command -v appimagetool)"
  else
    mkdir -p "$(dirname "$TOOL")"
    echo "[appimage] descargando appimagetool oficial..."
    curl -fL --retry 3 --max-time 180 -o "$TOOL" "https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage"
    chmod 755 "$TOOL"
  fi
fi

chmod -R a+rX "$APPDIR"

echo "[appimage] generando $OUTPUT..."
rm -f "$OUTPUT" "$OUTPUT.sha256"
ARCH=x86_64 VERSION="$VERSION" APPIMAGE_EXTRACT_AND_RUN=1 "$TOOL" "$APPDIR" "$OUTPUT"
chmod 755 "$OUTPUT"

HASH="$(sha256sum "$OUTPUT" | awk '{print $1}')"
BASE="$(basename "$OUTPUT")"
printf '%s  %s\n' "$HASH" "$BASE" > "$OUTPUT.sha256"
(cd "$OUTDIR" && sha256sum "$BASE" > SHA256SUMS)

cat > "$OUTDIR/RELEASE_NOTES-${VERSION}.md" <<EOF
# OptimizerGL ${VERSION}

Versión soportada de RimWorld: **1.7.5028 rev893** (con los 5 DLC oficiales).

## Paquete

- \`${BASE}\`
- SHA-256: \`${HASH}\`

## Aviso obligatorio de Ludeon Studios Inc.

> “Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.”

OptimizerGL es un proyecto independiente y no oficial. No está afiliado, patrocinado ni respaldado por Ludeon Studios Inc. «RimWorld» y «Ludeon Studios» son marcas de Ludeon Studios Inc.

## Cambios

- Corrige las texturas equivocadas, plantas invisibles y efectos blancos: los DDS originales se guardan ahora con su ruta completa (sin colisiones de nombre base) y el motor los resuelve por ruta, usando el PNG correspondiente cuando no hay DDS.
- Revierte el sistema de texturas lazy y el loteo/caché de atlas de la 0.3.1, que dejaba invisibles las plantas y otros objetos dentro de la colonia: vuelve la carga inmediata (eager) y el blit individual de atlas del comportamiento estable.
- Conserva las correcciones que sí funcionaban: texturas por ruta completa sin colisiones, ventana inicial desde Prefs, iconos nítidos sin mipmaps generados, marcador de runtime por archivos completos y sonidos de DLC.

## Requisitos y uso

- Requiere una copia legítima de RimWorld 1.7.5028 rev893.
- El AppImage no incluye assets, DLLs del juego, partidas, Prefs ni logs.
- Al ejecutarlo, el launcher usa por defecto \`\${XDG_DATA_HOME:-\$HOME/.local/share}/OptimizerGL\` para \`assets/\`, \`data/\` y \`config/\`; se puede cambiar con \`OPTIMIZERGL_PORTABLE_ROOT\`.
- Los datos de usuario, partidas y Prefs existentes no se modifican.
- Ver \`docs/launcher.md\`, \`docs/compatibilidad.md\` y \`docs/empaquetado.md\` dentro del paquete para configuración, compatibilidad y diagnóstico.

## Contenido del paquete

- Launcher Avalonia self-contained.
- Motor OptimizerGL self-contained para Linux x64.
- Extractor local de assets self-contained.
- Licencias, avisos legales y documentación.
EOF

echo "[appimage] listo: $OUTPUT"
echo "[appimage] sha256: $HASH"
ls -lh "$OUTPUT" "$OUTPUT.sha256" "$OUTDIR/RELEASE_NOTES-${VERSION}.md"
