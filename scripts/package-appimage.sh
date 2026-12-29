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
VERSION="${VERSION:-0.5.0}"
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

Versión soportada de RimWorld: **1.7.5041 rev1065** (con los 5 DLC oficiales).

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
- Agrega un scheduler real de jobs administrados (workers, dependencias y Complete) para que el pathfinding y los jobs de grilla de RimWorld 1.7 corran fuera del hilo principal, como estaban diseñados; rollback con \`RIMWORLD_OPENGL_ASYNC_JOBS=off\`.
- Corrige la restricción genérica de \`GameObject.AddComponent<T>\` para que coincida con Unity (\`where T : Component\`), evitando \`VerificationException\` en filtros de sonido (low-pass) y otros componentes agregados por código genérico de Verse.
- Agrega pool de RenderTextures temporales con blit por FBO y caché keyed de páginas de atlas con BC7 CPU y adopción en arranque sin re-hornear.
- Completa la liberación de memoria de texturas: al evictar una textura se libera su RAM y se recarga sola si vuelve a usarse; \`CpuData\` de Waylith ahora refleja los datos reales de CPU/GPU para que la caché de páginas se escriba en el flujo normal del juego.
- Cablea la ruta real de archivo de cada textura (\`SourcePath\`) para que la clave de caché de Verse se genere y la caché keyed de páginas adopte/escriba en el flujo normal (antes quedaba null y se salteaba en silencio).
- Corrige \`CompressInPlace\`: codifica BC7 real cuando hay píxeles válidos, devuelve \`false\` si falla y conserva los bloques hasta que OpenGL pueda subirlos; la caché \`.bc7\` se escribe de forma atómica. La compresión síncrona de páginas de atlas usa BC3/DXT5 por defecto (mismo tamaño que BC7, ~100x más rápido de codificar; el BC7 exacto queda con \`RIMWORLD_OPENGL_BC7_ATLAS_ENCODE=bc7\`) porque el encode BC7 demoraba minutos por página grande y dejaba la ventana en negro durante el bake.
- Activa \`TextureCompressionSettings.Enabled\` con target BC7 y una nueva etiqueta de caché para que la compresión/adopción de atlas de Verse use BC7 (gate: Prefs + settings + sin \`-noCompressAtlases\`).
- Agrega batching de UI con color por vértice y coalescing de blits de atlas: menos draw calls, uploads y allocations de recording, con orden, clipping y render targets preservados.
- Conserva BC7 en texturas DDS y de mods: se indexan \`.dds\` y \`.dds.split\`, el fallback por nombre base solo aplica si es unívoco, y un PNG de mod idéntico al asset conserva el comprimido (el distinto hace override explícito).
- Jobs asíncronos solo opt-in (\`RIMWORLD_OPENGL_ASYNC_JOBS=on\`, default inline): presupuesto global de workers sin \`Parallel.ForEach\` anidado, \`IsInMainThread\` real, estados terminales claros y drenaje al cerrar.
- Cachés de mallas con revisión de contenido (UVs, colores, normales e índices) sin desactivarlas, scratch reutilizable y lista inversa de aliases dirty; modo de upload medible con \`RIMWORLD_OPENGL_MESH_BUFFER_MODE=orphan|bufferdata\`.
- Extractor transaccional (staging + swap atómico, sin borrar assets ante fallos), CRC32 y rutas seguras en ZIP, colisiones entre DLC preservadas y registradas, hashes SHA-256 por archivo en el manifiesto (schema 2) y huella completa con \`resources.assets.resS\`.
- Shaders/materiales/plantas: registro desde los ShaderDefs y GLSL originales, keywords/matrices/arrays reales en materiales, y \`CutoutPlant\` vuelve a alpha-test con profundidad por defecto sin revertir el plant batching. Estrellas, terreno temprano, blend aditivo y el modo alpha0 quedan opt-in hasta validación visual.
- Corrige el pantallazo negro del bake en 1.7.5041: el present ya no ocurre por cada blit del bake (solo en bundles de \`Present\`) y el error de Steam (\`steam_api64\` ausente en Linux) se omite sin excepción cuando la librería no está en la copia.
- El launcher puede preparar la caché de atlas sin jugar («Preparar caché de atlas», modo \`--bake-cache\` del motor: hornea, escribe la caché keyed y cierra solo) y trae un panel de optimizaciones individuales con dependencias automáticas (workers, BC7, plantas, estrellas, terreno, blend aditivo, hash de mallas, modo de upload y hilo de render), persistido en \`config/launcher.json\` y aplicado por variables de entorno.

## Requisitos y uso

- Requiere una copia legítima de RimWorld 1.7.5041 rev1065.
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
