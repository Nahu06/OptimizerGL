# Modelo de distribución portable

**Estado:** diseño para las fases 1–3. Las fases **1 (motor portable)**, **2 (extractor local de assets)** y **3 (launcher)** están completadas e integradas en este repositorio (ver [`cli-y-rutas.md`](cli-y-rutas.md), [`extractor.md`](extractor.md), [`launcher.md`](launcher.md) y [`roadmap.md`](roadmap.md)).

## 1. Objetivo

Que un usuario con una copia legítima de RimWorld 1.7 pueda:

1. Descargar OptimizerGL (código o release portable).
2. Elegir la carpeta de su RimWorld.
3. Validar la versión soportada.
4. Extraer/converter los assets necesarios **en su propia carpeta**.
5. Jugar con OpenGL sin modificar su instalación original, sin permisos de administrador y sin conexión a Internet obligatoria.
6. Mover la carpeta portable a otro disco, USB o ruta con espacios/acentos sin romper nada.

## 2. Estructura portable propuesta

```text
OptimizerGL/
├── OptimizerGL                 Lanzador (script o ejecutable)
├── engine/                     Binarios propios del motor
│   ├── OptimizerGL             Ejecutable host (apphost)
│   ├── OptimizerGL.dll
│   ├── RimWorld.Engine.dll
│   ├── UnityStubs.dll, Waylith*.dll, Brutal.Vulkan.dll, OpenTK*, SkiaSharp*
│   └── runtimes/               Librerías nativas (GLFW, Skia, etc.)
├── config/                     Launcher (fase 3)
│   ├── launcher.json           Última copia de RimWorld, carpeta Mods, SteamCMD y API key opcional (local)
│   ├── launcher.json           Última copia de RimWorld elegida, opciones (sin rutas absolutas rígidas)
│   └── game-target.json        Versión soportada y opciones de extracción
├── assets/                     GENERADO LOCALMENTE — nunca se distribuye
│   ├── manifest.json           Procedencia/versión (generado por el extractor)
│   ├── .texture-meta.tsv       Índice de metadatos con rutas relativas a assets/
│   ├── textures/
│   ├── dds-originals/
│   ├── sounds/
│   ├── sounds-dlc/
│   ├── texts/
│   └── fonts/
├── data/
│   ├── Config/                 Prefs.xml, KeyPrefs.xml, ModsConfig.xml, Knowledge.xml...
│   ├── Saves/
│   ├── logs/                   runtime.log, Player.log, compatibility.log, patches.log, performance-*.tsv, missing.tsv, gui.log
│   ├── cache/
│   │   └── <namespace>/        versión-huella-extractor-motor-schema
│   │       ├── glcache/
│   │       └── atlascache/
│   └── temp/
└── LICENSES/ + THIRD-PARTY-NOTICES.md + DISCLAIMER.md
```

Notas de diseño:

- `assets/`, `data/` y los archivos de `config/` con datos del usuario quedan fuera de Git y de las releases.
- La carpeta portable puede vivir en cualquier ruta; las rutas se resuelven relativas al ejecutable/lanzador, salvo la ruta absoluta de la copia del juego que el usuario elija.
- Debe soportar rutas con espacios, Unicode/acentos, enlaces simbólicos, otro disco y unidades extraíbles.
- El launcher puede ofrecer un modo «datos en carpeta del usuario» (por ejemplo, `~/.local/share/OptimizerGL` o equivalente) además del modo portable, pero el modo portable es el principal.

## 3. Separación de la copia original

- La carpeta de RimWorld elegida se abre en **solo lectura**. OptimizerGL y el extractor nunca escriben, mueven, renombran ni borran archivos allí.
- Excepción acotada: la pestaña **Mods** del launcher puede descargar o eliminar mods únicamente dentro de la carpeta `Mods` elegida por el usuario (por defecto `<RimWorld>/Mods`), con confirmación. Nunca toca `Data`, DLLs, assets del juego, `Prefs` ni partidas.
- Se leen `Version.txt`, `Assembly-CSharp.dll`, `RimWorldWin_Data/Managed/*`, `Data/Core`, DLC y los archivos de assets necesarios.
- No se copian al repositorio ni se empaquetan en releases.
- Si el usuario actualiza o desinstala RimWorld, la carpeta `assets/` local sigue siendo válida mientras coincida la huella de versión; si no coincide, se invalida y se re-extrae.
- Si un DLC no está instalado, el extractor lo reporta y el motor se ejecuta solo con lo disponible.

## 4. Flujo de primera ejecución

1. **Aviso legal:** el launcher muestra siempre el aviso de proyecto no oficial y el texto obligatorio de Ludeon en la cabecera. La aceptación bloqueante de primer inicio queda pendiente.
2. **Elegir carpeta de RimWorld:** diálogo de carpeta o ruta manual con validación inmediata.
3. **Validar copia:**
   - existe `Assembly-CSharp.dll`, `Data/Core` y `Assets.zip`;
   - existe `Version.txt` y se clasifica contra el catálogo embebido `versions.json` (verde/amarillo/rojo/gris);
   - se detectan los DLC oficiales presentes/faltantes;
   - se comprueba `assets/manifest.json` y `assets/` (el extractor calcula la huella al extraer; ver [`versiones-y-actualizaciones.md`](versiones-y-actualizaciones.md)).
4. **Decidir extracción:**
   - el botón **Extraer / actualizar assets** ejecuta el extractor local con progreso en la pestaña Registro; si el manifiesto está al día, el extractor no re-extrae;
   - el botón **Jugar** exige que los assets estén listos.
5. **Configuración básica:** hoy se guardan copia del juego, carpeta de mods, ruta de SteamCMD y API key opcional en `config/launcher.json`. Resolución/fullscreen, idioma e importación de Prefs/saves desde la UI quedan pendientes.
6. **Botón Jugar:** lanza el motor con rutas explícitas y **cierra el launcher si el motor sigue vivo**; si falla, deja el launcher abierto con el error y el registro disponible.

## 5. Flujo de ejecuciones siguientes

- El launcher recuerda la última copia del juego, la carpeta de mods, las versiones de mods ignoradas y la última versión del launcher ignorada (en `config/launcher.json`); la carpeta de datos es siempre `<raíz portable>/data`.
- Verifica que la copia del juego y `assets/manifest.json` existan y coincidan con la versión soportada.
- Si RimWorld cambió de versión, **no** borra saves ni prefs: informa «versión no soportada» y ofrece re-extraer o esperar una actualización de OptimizerGL.
- Las cachés se guardan por huella de versión y pueden borrarse sin afectar partidas ni prefs.

## 6. Contrato de datos y cachés

- **Prefs/Saves:** viven en `data/` (`data/Config/Prefs.xml`, `data/Saves/`) porque el juego usa `Application.persistentDataPath`. La importación desde la ruta normal de Unity/RimWorld debe ser copia, nunca mover ni modificar el original. Antes de sobrescribir algo existente, pedir confirmación y hacer backup.
- **Logs:** `data/logs/`; rotación simple; incluir versión de OptimizerGL, huella del juego, backend OpenGL y errores. Los logs pueden contener rutas personales: avisar al usuario antes de compartirlos.
- **Cachés:**
  - `data/cache/<namespace>/glcache/`: binarios de programas GLSL, clave por hash de shaders y contexto GL; namespace por versión/huella/extractor/motor/schema.
  - `data/cache/<namespace>/atlascache/`: páginas de atlas comprimidas, clave por tamaño, orden, fuentes/stamps y geometría. La clave usa rutas **relativas** de assets, no absolutas.
  - `assets/.texture-meta.tsv`: índice de metadatos de texturas (cabeceras DDS/PNG), con rutas **relativas a `assets/`**. Al cargar un índice viejo con rutas absolutas dentro de assets, el motor lo reescribe en formato relativo; las entradas absolutas externas se descartan y se reconstruyen.
- **Temp:** `data/temp/` para archivos temporales del runtime.
- Al mover la carpeta portable, assets, datos y cachés se mueven juntos y siguen siendo válidos; nunca se guardan rutas absolutas de la ubicación anterior.

## 7. Requisitos de seguridad y privacidad

- Sin telemetría, sin analytics y sin conexión obligatoria a Internet.
- Sin elevación de privilegios (no pedir administrador/root).
- Sin escritura en la carpeta del juego, salvo la subcarpeta `Mods` elegida cuando el usuario descarga, actualiza o elimina mods desde el launcher.
- Sin descarga de binarios ni assets desde servidores del proyecto: los assets se derivan de la copia local del usuario.
- Validar rutas y archivos antes de extraer; no seguir enlaces simbólicos fuera de las carpetas esperadas; limitar tamaños y reportar archivos corruptos sin crashear.
- Ver [`privacidad-y-seguridad.md`](privacidad-y-seguridad.md).

## 8. Responsabilidades por fase

| Fase | Responsable de |
|---|---|
| Fase 1 | **Completada e integrada.** El motor acepta `--game-dir`, `--assets-dir`, `--data-dir`, `--portable`, `--portable-root`, `--logs-dir`; resuelve assets/datos/cachés relativos a la raíz portable; `.texture-meta.tsv` y claves de caché usan rutas relativas. Ver [`cli-y-rutas.md`](cli-y-rutas.md). |
| Fase 2 | **Completada e integrada.** `tools/AssetExtractor` (C#) valida la copia, genera `assets/` + `manifest.json`, tolera DLC ausentes, es idempotente y soporta `--verify`/`--force`. Ver [`extractor.md`](extractor.md). |
| Fase 3 | **Completada en alcance mínimo e integrada.** `launcher/OptimizerGL.Launcher` (Avalonia): validación de copia, extracción de assets, lanzamiento con cierre automático, pestaña Versiones (verde/amarillo/rojo/gris), Mods vía Steam Workshop/SteamCMD con actualizaciones e ignoradas, autoactualización del launcher desde GitHub Releases con SHA-256 y confirmación (Actualizar/Ignorar/Más tarde) y Registro. Ver [`launcher.md`](launcher.md). |
| Fase 4 | Huellas, tabla de versiones soportadas, invalidación de cachés, mensajes de error y diagnóstico. |
| Fase 5 | **Completada para Linux x64 en AppImage.** Self-contained .NET 10 (motor, extractor, launcher), librerías nativas y licencias, AppImage con icono/desktop, pruebas de instalación limpia, hashes y notas de release. Raíz portable por defecto del AppImage: `${XDG_DATA_HOME:-$HOME/.local/share}/OptimizerGL` (configurable con `OPTIMIZERGL_PORTABLE_ROOT`). Ver [`empaquetado.md`](empaquetado.md). |

## 9. Estado actual del proyecto de desarrollo

La fase 1 ya resolvió en el árbol de desarrollo:

- Ejecutable host renombrado a `OptimizerGL` (el ensamblado interno `RimWorld.Engine` mantiene su nombre por ahora).
- Modo portable con `engine/`, `assets/`, `data/` y cachés relativas; validado moviendo la carpeta a otra ruta y a una ruta con espacios y acentos, e incluso cargando una partida y el planeta.
- Compilación sin `libs/` versionada: `Brutal.Core.Logging.dll` se toma de la copia del juego mediante la propiedad MSBuild `GameDir`/`RimWorldGameDir` (o `BrutalCoreLoggingDll`) y no se copia al output; en tiempo de ejecución se carga desde la carpeta `Managed` de la copia del usuario.
- `.texture-meta.tsv` reescrito con rutas relativas y claves de caché de atlas portables.
- Errores claros si falta la carpeta del juego o la de assets.

La integración pública de las fases 1 y 2 ya está hecha: el código del motor/host/shims/tools, el extractor y los scripts `scripts/build.sh`, `scripts/extract-assets.sh` y `scripts/run.sh` están en este repositorio y no contienen rutas personales. Los scripts internos de pruebas del árbol de desarrollo (con rutas personales) **no** se copiaron.

La integración pública de la fase 3 ya está hecha: `launcher/OptimizerGL.Launcher` (incluidas actualizaciones de mods y del launcher con confirmación), `scripts/launcher.sh`, `scripts/build.sh` actualizado (motor + extractor + launcher), licencias de Avalonia/HarfBuzzSharp y documentación del launcher, sin `bin/`, `obj/`, `data/`, `config/launcher.json`, respaldos ni mods descargados.

Todavía queda pendiente:

- Mejoras opcionales del launcher: aceptación bloqueante del aviso, opciones de resolución/idioma, importación de Prefs/saves, borrar cachés desde la UI y perfiles múltiples.
- La revisión legal de shims/descompilados y la decisión sobre consulta/autorización a Ludeon indicadas en [`checklist-antes-de-publicar.md`](checklist-antes-de-publicar.md).
- Compatibilidad/actualizaciones (fase 4) y empaquetado self-contained/pruebas de instalación limpia (fase 5).

Nada de `build/`, `libs/`, assets, datos locales ni scripts personales debe trasladarse al repositorio público: ver [`politicas-de-assets-y-propiedad-intelectual.md`](politicas-de-assets-y-propiedad-intelectual.md).
