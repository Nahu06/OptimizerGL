# Empaquetado (fase 5)

**Estado:** fase 5 completada para **Linux x64 en formato AppImage** y **Windows x64 en ZIP portable** (desde la 0.5.0). macOS queda fuera del alcance.

## 1. Requisitos

- .NET 10 SDK (`dotnet`).
- Una copia legítima de RimWorld 1.7.5041 rev1065 + 5 DLC (solo se usa para compilar el host y validar; no se incluye en el paquete).
- `curl` para descargar `appimagetool` oficial si no está instalado.
- `binfmt_misc`/FUSE no es necesario para construir (se usa `APPIMAGE_EXTRACT_AND_RUN=1`); para ejecutar el AppImage se recomienda FUSE o `--appimage-extract-and-run`.

## 2. Construcción

```bash
./scripts/package-appimage.sh "/ruta/a/RimWorld"
```

- Compila y publica de forma **self-contained** (`linux-x64`) el motor (`src/RimWorld.Host`), el extractor (`tools/AssetExtractor`) y el launcher (`launcher/OptimizerGL.Launcher`).
- Genera `dist/OptimizerGL-<versión>-x86_64.AppImage` (versión leída de `OptimizerGL.Launcher.csproj`, actualmente `0.3.8`).
- Descarga `appimagetool` oficial en `build/tools/appimagetool-x86_64.AppImage` si hace falta (ignorado por Git).
- Genera también:
  - `dist/OptimizerGL-<versión>-x86_64.AppImage.sha256` (formato `hash  archivo`, consumible por el actualizador)
  - `dist/SHA256SUMS`
  - `dist/RELEASE_NOTES-<versión>.md` con el aviso obligatorio de Ludeon y la versión soportada.
- `dist/` y `build/` están en `.gitignore`; los artefactos no se versionan.

## 3. Layout del AppDir

```text
OptimizerGL.AppDir/
├── AppRun                         entrada del AppImage
├── OptimizerGL.desktop            entrada de escritorio
├── OptimizerGL.png                icono (512x512, resources/OptimizerGL.png)
├── .DirIcon -> OptimizerGL.png
├── OptimizerGLLauncher -> launcher/OptimizerGLLauncher
├── engine/                        host OptimizerGL self-contained
├── extractor/                     AssetExtractor self-contained
├── launcher/                      launcher Avalonia self-contained
└── usr/share/
    ├── applications/OptimizerGL.desktop
    ├── icons/hicolor/512x512/apps/OptimizerGL.png
    └── doc/OptimizerGL/           LICENSE, DISCLAIMER, TRADEMARKS,
                                    THIRD-PARTY-NOTICES, LICENSES/, docs/...
```

`AppRun`:

1. Exporta `OPTIMIZERGL_APP_DIR=$APPDIR` para que el launcher encuentre `engine/OptimizerGL` y `extractor/AssetExtractor`.
2. Si `OPTIMIZERGL_PORTABLE_ROOT` no está definido, usa
   `${XDG_DATA_HOME:-$HOME/.local/share}/OptimizerGL` como raíz portable escribible (`assets/`, `data/`, `config/`).
3. Ejecuta `$APPDIR/launcher/OptimizerGLLauncher` pasando los argumentos (`--selftest`, `--help`, etc.).

El launcher no necesita .NET instalado en el sistema para arrancar; el motor y el extractor se lanzan con sus apphosts self-contained incluidos. Al pulsar **Jugar** dentro de un AppImage, el launcher copia `engine/` a `<raíz portable>/data/runtime/engine` (una vez por versión, ~98 MB) y lanza el motor desde esa copia escribible: así el proceso del juego sigue vivo cuando el launcher se cierra y el punto de montaje del AppImage se desmonta.

## 4. Exclusión de contenido prohibido

El script falla si encuentra en el AppDir:

- `Assembly-CSharp.dll`, `Brutal.Core.Logging.dll` o `Brutal.Core.*.dll`;
- `Assets.zip`, `EULA.txt`, `Prefs.xml`, `*.rws`;
- archivos locales de depuración/configuración;
- directorios `assets/`, `data/`, `Saves/`, `config/` o `libs/` en la raíz del AppDir.

El paquete sí incluye las DLLs propias de OptimizerGL, las dependencias de .NET/Avalonia/OpenTK/SkiaSharp y sus licencias en `usr/share/doc/OptimizerGL/LICENSES/`.

## 5. Actualización del AppImage

Cuando el launcher corre dentro de un AppImage (`APPIMAGE` definido por el runtime):

- `LauncherUpdateService` busca en la release un asset `OptimizerGL-<versión>-x86_64.AppImage` y su SHA-256 (`digest` o asset hermano `.sha256`).
- Verifica SHA-256, comprueba que el archivo sea un ELF válido, lo marca ejecutable y lo prepara en `data/updates/<versión>-<fecha>/download/`.
- Con confirmación **Actualizar / Ignorar / Más tarde**, al cerrar el launcher un script desacoplado espera el PID, respalda el AppImage actual en `data/updates/backups/<versión>-<fecha>.AppImage`, copia el nuevo a un temporal en el mismo directorio, hace `mv` atómico, conserva el respaldo y vuelve a abrir el AppImage con `OPTIMIZERGL_PORTABLE_ROOT`.
- Si el reemplazo falla, el AppImage original queda intacto. Log en `data/updates/apply.log`.
- En modo repositorio/desarrollo (sin `APPIMAGE`) se mantiene el paquete `OptimizerGL-launcher-<versión>.zip/.tar.gz` que reemplaza el directorio del launcher.

Para publicar una release en GitHub: subir el AppImage, su `.sha256` (y opcionalmente `SHA256SUMS` y `RELEASE_NOTES-<versión>.md`); GitHub puede exponer además el `digest` SHA-256 del asset.

## 6. Pruebas de la fase 5

- Construcción del AppImage con `scripts/package-appimage.sh`: 0 errores; `appimagetool` oficial; sin advertencias de permisos tras `chmod -R a+rX`.
- `OptimizerGL-0.3.8-x86_64.AppImage --selftest` (directo y con `--appimage-extract-and-run`): OK.
- Motor incluido en el AppImage: `engine/OptimizerGL ... --compat-check` contra la copia real: `compat.ok` con huella `sha256:57af756e...`.
- Extractor incluido: `extractor/AssetExtractor --help` OK.
- Verificación del AppDir: sin archivos/directorios prohibidos; icono, desktop, licencias y documentación presentes.
- AppImage movido/copiado a una ruta con espacios y acentos (`/tmp/.../Ruta con espacios ñ/`): `--selftest` funciona; el motor incluido en el AppImage funciona con `--compat-check` desde un cwd limpio.
- Actualización AppImage probada con feed HTTP local: descarga de `OptimizerGL-0.3.8-x86_64.AppImage`, SHA-256 verificado, validación ELF, respaldo del AppImage anterior, reemplazo atómico, limpieza del descargado y reinicio; hash final coincide.
- Matriz de compatibilidad: `--compat-check` de la copia real + fallos sintéticos (versión no soportada, manifiesto faltante/inválido/schema, extractor viejo, versión de juego, huella distinta, DLC distinto, assets incompletos, huella no catalogada). Una copia Core-only o una combinación de DLC no catalogada se rechaza explícitamente con `compat.fingerprint_unverified`.
- Cachés vacías/corruptas y namespace por huella: validadas en fase 4 con el mismo código incluido en el paquete.
- Launcher en AppImage con raíz portable temporal: arranque GUI, `--selftest`, lectura de configuración y assets; sin tocar Prefs/saves del usuario. Arranque offline con comprobaciones automáticas y feed inválido: sin crash y cierre limpio.
- Hashes finales verificados con `sha256sum -c` y notas de release con aviso legal/versión soportada generadas en `dist/`.
- Hashes: ver `dist/SHA256SUMS` y `dist/OptimizerGL-0.3.8-x86_64.AppImage.sha256`.

## 7. Limitaciones conocidas

- Linux x64 (AppImage) y Windows x64 (ZIP portable). No se genera `.tar.gz`.
- El CI `windows-smoke` (launcher + extractor + selftest en `windows-latest`) falla hoy en el paso de `actions/checkout` (`couldn't find remote ref <sha>`); el publish win-x64 local sí funciona. El motor no se publica en CI porque necesita la copia de RimWorld.
- El AppImage requiere FUSE para ejecutarse normalmente en algunos sistemas; alternativa: `--appimage-extract-and-run`.
- El AppImage es autocontenido pero sigue usando la copia legítima de RimWorld del usuario y sus assets extraídos localmente (no se incluyen en el paquete).
- La actualización automática del AppImage reemplaza el archivo AppImage; si está en una ubicación de solo lectura (por ejemplo `/opt` sin permisos), se debe mover a una carpeta escribible o actualizar manualmente con el respaldo.

## 8. Windows (ZIP portable)

```bash
./scripts/package-windows.sh "/ruta/a/RimWorld"
```

- Publica de forma **self-contained** (`win-x64`, cruzado desde Linux o Windows) el motor, el extractor y el launcher; genera `dist/OptimizerGL-<versión>-win-x64.zip` (+ `.sha256`).
- Layout del ZIP: `OptimizerGLLauncher.exe` en la raíz, `engine/` y `extractor/` con sus apphosts y nativos (`glfw3.dll`, `libSkiaSharp.dll`, `libHarfBuzzSharp.dll`), `OpenAL32.dll` + `soft_oal.dll` de OpenAL Soft 1.25.2 dentro de `engine/`, `assets/` vacío (marcador de raíz portable) y documentación en `docs/`.
- El escaneo de archivos prohibidos es el mismo que el del AppImage; si falta un ejecutable o un nativo clave, el script corta.
- Uso: descomprimir en una carpeta escribible (no `Program Files`), ejecutar `OptimizerGLLauncher.exe` (SmartScreen esperado por no estar firmado), elegir la carpeta de RimWorld, extraer assets y jugar. `assets/`, `data/` y `config/` quedan junto al exe (`OPTIMIZERGL_PORTABLE_ROOT` permite otra raíz).
- Requiere GPU con OpenGL 3.3 core o superior y el driver del fabricante. El motor pide 4.5 y degrada a 4.3/3.3 si el driver no llega; con el “Microsoft Basic Display Adapter” (OpenGL 1.1) no arranca. Verificado en Windows 11 26H2 con Intel HD 4600 tras instalar el driver Intel 15.40.
- SteamCMD en Windows: el launcher descarga `steamcmd_win64.zip` oficial en `data/tools/steamcmd` y lo usa para mods de Workshop (login anónimo, app 294100).
- Actualizador en Windows: selecciona el asset `win-x64` de la release y lo aplica al salir con un script `.cmd` (respaldo en `data/updates/backups/`, robocopy preservando `data/`, `config/` y `assets/` del usuario).
