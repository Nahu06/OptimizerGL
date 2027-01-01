# OptimizerGL

**OptimizerGL** es un motor y runtime OpenGL no oficial para ejecutar tu copia legítima de **RimWorld 1.7** en Linux, sin Unity ni Vulkan. Carga el `Assembly-CSharp.dll` y los datos de tu instalación, usa su propio host, shims de compatibilidad y renderizador, y no modifica el juego original.

Desarrollado por **Nahu06**. Contacto: [u/nahu06 en Reddit](https://www.reddit.com/user/nahu06).

> **Aviso legal de Ludeon Studios Inc.**
>
> “Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.”
>
> OptimizerGL es un proyecto independiente y no oficial. No está afiliado, patrocinado ni respaldado por Ludeon Studios Inc. «RimWorld» y «Ludeon Studios» son marcas de Ludeon Studios Inc. Ver [`DISCLAIMER.md`](DISCLAIMER.md).

## ¿Qué es OptimizerGL?

Un runtime alternativo que reemplaza la capa de presentación de Unity/Waylith por OpenGL y ejecuta el juego real a partir de una copia proporcionada por el usuario.

**No es** una copia pirata, un crack, un emulador de Steam/DRM ni una distribución de RimWorld. OptimizerGL no incluye ni redistribuye:

- `Assembly-CSharp.dll` ni ninguna DLL de RimWorld, Ludeon o Waylith/Brutal.
- Texturas, sprites, DDS, sonidos, músicas, textos, traducciones, XML de datos, fuentes ni DLC del juego.
- Partidas (`Saves`), `Prefs.xml`, claves, logs de usuarios ni datos personales.
- Arte, logos o marcas de Ludeon Studios.

Para usarlo necesitás una copia legítima de RimWorld. El launcher te pide la carpeta del juego, valida la versión, extrae los assets **localmente** en tu carpeta portable y lo ejecuta con OptimizerGL.

## Características

- **Motor OpenGL propio:** renderizador, shaders, texturas, atlas, UI, audio y entrada para ejecutar RimWorld 1.7.
- **Launcher gráfico:** selecciona tu copia de RimWorld, valida versión y assets, extrae los assets con un clic y arranca el juego; se cierra automáticamente al iniciar el motor.
- **Historial de versiones:** pestaña **Versiones** con estados de compatibilidad (verificada, sin probar, no compatible, en desarrollo).
- **Gestor de mods:** explora Steam Workshop, agrega por ID o URL, descarga con SteamCMD, actualiza o elimina mods instalados con confirmación y respaldo. Solo escribe en la carpeta `Mods` que elijas.
- **Actualizaciones con confirmación:** comprueba mods y nuevas versiones de OptimizerGL, pregunta **Actualizar / Ignorar / Más tarde**, verifica SHA-256 y conserva respaldo antes de reemplazar.
- **Extracción local de assets:** convierte texturas DDS/BC7, PNG, sonidos, textos y fuentes desde tu propia copia del juego; nunca descarga assets.
- **Portable:** assets, datos, cachés, Prefs y partidas quedan en una carpeta local que podés mover o guardar donde quieras.
- **Validación de compatibilidad:** verifica versión, manifiesto, DLC, huella de la copia y assets antes de arrancar, con errores claros y sin tocar Prefs ni partidas.
- **Sin telemetría:** el motor y el uso normal del launcher no envían datos ni requieren Internet. Las comprobaciones de actualizaciones son opcionales y las descargas solo ocurren con tu confirmación.
- **AppImage Linux x64:** paquete autocontenido con motor, extractor y launcher; no requiere .NET instalado.

## Requisitos

- Linux x64 (AppImage) o Windows 10/11 x64 (ZIP portable).
- GPU con **OpenGL 3.3 core o superior** y su driver del fabricante (en Windows, Intel HD 4600 necesita el driver de Intel, no el “Microsoft Basic Display Adapter”).
- Una copia legítima de **RimWorld 1.7.5041 rev1065** con los DLC oficiales.
- Para compilar desde el código: .NET 10 SDK.

## Descarga y uso

Descargá el AppImage desde la sección de [releases del repositorio](https://github.com/Nahu06/OptimizerGL/releases/latest).

```bash
chmod +x OptimizerGL-0.5.0-x86_64.AppImage
./OptimizerGL-0.5.0-x86_64.AppImage
```

1. En **Inicio**, elegí la carpeta de tu copia de RimWorld.
2. Pulsá **Extraer / actualizar assets** la primera vez.
3. Pulsá **Jugar**.

El AppImage guarda `assets/`, `data/` y `config/` por defecto en `${XDG_DATA_HOME:-$HOME/.local/share}/OptimizerGL`. Podés usar otra carpeta portable con `OPTIMIZERGL_PORTABLE_ROOT=/ruta/portable`. Si tu sistema no tiene FUSE, ejecutalo con `--appimage-extract-and-run`.

### Windows (ZIP portable)

1. Descargá `OptimizerGL-0.5.0-win-x64.zip` desde la sección de [releases del repositorio](https://github.com/Nahu06/OptimizerGL/releases/latest) y descomprimilo en una carpeta propia (por ejemplo `C:\Juegos\OptimizerGL`) — no en `Program Files`, porque el launcher escribe ahí al lado del exe.
2. Ejecutá `OptimizerGLLauncher.exe`. Como el paquete no está firmado, SmartScreen puede avisar «editor desconocido»: elegí **Más información → Ejecutar de todas formas**.
3. En **Inicio**, elegí la carpeta de tu copia de RimWorld.
4. Pulsá **Extraer / actualizar assets** la primera vez (tarda un rato; trabaja localmente, sin descargar nada del juego).
5. Pulsá **Jugar**.

El ZIP es autocontenido (no requiere .NET instalado) y portable: `assets/`, `data/` y `config/` quedan junto al exe, así que podés mover la carpeta entera. También podés definir otra raíz con la variable de entorno `OPTIMIZERGL_PORTABLE_ROOT`. Los mods de Steam Workshop se gestionan desde el launcher (descarga automática de SteamCMD para Windows).

El launcher recuerda la carpeta del juego, las versiones de mods ignoradas y la configuración en `config/launcher.json`. Los logs y diagnósticos quedan en `data/logs/`.

## Compilar desde el código

Requisitos: .NET 10 SDK y una copia legítima de RimWorld (solo se usa para compilar y validar; no se copia al resultado).

```bash
# Compilar motor + extractor + launcher
./scripts/build.sh "/ruta/a/RimWorld"

# Abrir el launcher
./scripts/launcher.sh

# Generar el AppImage self-contained en dist/
./scripts/package-appimage.sh "/ruta/a/RimWorld"
```

También se pueden usar directamente el extractor y el motor:

```bash
./scripts/extract-assets.sh "/ruta/a/RimWorld"
./scripts/run.sh --game-dir "/ruta/a/RimWorld"
```

## Privacidad y seguridad

- La copia original de RimWorld se usa en solo lectura. La única excepción es la carpeta `Mods` elegida cuando descargás, actualizás o eliminás mods desde el launcher.
- No se incluye telemetría, auto-update silencioso ni descarga de assets o DLLs del juego desde servidores del proyecto.
- Los mods y SteamCMD son contenido/herramientas de terceros: cada usuario es responsable de cumplir sus licencias y los términos de Steam.
- Las actualizaciones verifican SHA-256 y requieren confirmación explícita.

Más detalles en [`docs/privacidad-y-seguridad.md`](docs/privacidad-y-seguridad.md).

## Estructura del repositorio

```text
OptimizerGL/
├── src/
│   ├── RimWorld.Engine/       Motor OpenGL, texturas, render, cachés, audio
│   ├── RimWorld.Host/         Host, CLI, parches Harmony defensivos
│   └── OptimizerGL.Compat/    Huella y validación de compatibilidad compartida
├── shims/                     Shims de UnityEngine, Waylith y Brutal.Vulkan
├── launcher/                  Launcher gráfico Avalonia
├── tools/                     Extractor local de assets y herramientas
├── resources/                 Fuente Liberation Sans, icono y desktop entry
├── scripts/                   Compilación, extracción, ejecución y AppImage
├── docs/                      Documentación técnica y guías
├── LICENSES/                  Licencias de terceros y de .NET
├── README.md
├── DISCLAIMER.md
├── LICENSE
├── THIRD-PARTY-NOTICES.md
└── TRADEMARKS.md
```

## Documentación

- [`DISCLAIMER.md`](DISCLAIMER.md) — aviso legal, no afiliación, marcas y garantías.
- [`docs/launcher.md`](docs/launcher.md) — uso del launcher, pestañas Versiones y Mods, ajustes y actualizaciones.
- [`docs/compatibilidad.md`](docs/compatibilidad.md) — validación de copia, huellas y diagnóstico de errores.
- [`docs/empaquetado.md`](docs/empaquetado.md) — AppImage, layout, actualización y requisitos de empaquetado.
- [`docs/cli-y-rutas.md`](docs/cli-y-rutas.md) — opciones de línea de comandos y rutas portables.
- [`docs/extractor.md`](docs/extractor.md) — extractor local de assets y manifiesto.
- [`docs/ab-matrix.md`](docs/ab-matrix.md) — matriz A/B OpenGL aislada, casos opt-in y reportes.
- [`docs/privacidad-y-seguridad.md`](docs/privacidad-y-seguridad.md) — datos locales, red y reporte de vulnerabilidades.
- [`docs/faq.md`](docs/faq.md) — preguntas frecuentes.

## Licencias

| Componente | Licencia |
|---|---|
| Código y documentación original de OptimizerGL | MIT (`LICENSE`) |
| OpenTK 4.9.4 | MIT |
| OpenTK.Redist.GLFW (GLFW) | zlib/libpng |
| SkiaSharp 2.88.9 y nativos Linux | MIT (con avisos de Skia y terceros) |
| Lib.Harmony 2.4.3 | MIT |
| Mono.Cecil 0.11.6 | MIT |
| BCnEncoder.Net 2.3.0 | MIT OR Unlicense |
| CommunityToolkit.HighPerformance 8.4.0 | MIT |
| ZstdSharp.Port 0.9.1 / Zstandard | MIT / BSD-3-Clause |
| Avalonia 11.3.24 y paquetes Avalonia.* | MIT |
| HarfBuzzSharp 8.3.1.1 y nativos | MIT |
| MicroCom.Runtime 0.11.0 / Tmds.DBus.Protocol | MIT |
| Liberation Sans (`resources/fonts`) | SIL Open Font License 1.1 |
| .NET 10 runtime/SDK | MIT |
| RimWorld, `Assembly-CSharp.dll`, assets, fuentes, DLC | Propiedad de Ludeon Studios Inc. y licenciantes |
| `Brutal.Core.*.dll` / runtime Waylith | Propiedad de Ludeon Studios Inc. / licenciantes |

Los textos completos están en [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md) y [`LICENSES/README.md`](LICENSES/README.md).

## Nota legal

OptimizerGL no distribuye contenido de Ludeon y requiere una copia legítima del juego. No es un bypass de DRM ni un emulador de Steam. Este repositorio no constituye asesoramiento legal; ver [`DISCLAIMER.md`](DISCLAIMER.md).

---

## English summary

**OptimizerGL** is an unofficial, independent OpenGL runtime for a user-supplied, legitimately purchased copy of RimWorld 1.7 on Linux. It does **not** include or redistribute any RimWorld code, assemblies, assets, fonts, saves, or Ludeon/Waylith binaries, and it does not bypass Steam or any DRM. It is not affiliated with, sponsored by, or endorsed by Ludeon Studios Inc. “RimWorld” and “Ludeon Studios” are trademarks of Ludeon Studios Inc.

It includes a graphical launcher, local asset extraction from the user's own game copy, version compatibility history, Steam Workshop mod management via SteamCMD with confirmation and backups, verified updates, checksum validation and a self-contained Linux x64 AppImage. Original OptimizerGL code and documentation are licensed under MIT; third-party components retain their own licenses (see [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)).
