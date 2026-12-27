# Launcher (fases 3–4)

**Estado:** fases 3–4 completadas e integradas en este repositorio (`launcher/OptimizerGL.Launcher`). El launcher es una aplicación gráfica Avalonia/C# para elegir la copia de RimWorld, validar versión/assets, extraer assets, abrir el juego y gestionar versiones y mods.

## 1. Compilar y abrir

```bash
./scripts/build.sh "/ruta/a/RimWorld"
./scripts/launcher.sh
```

- `scripts/build.sh` compila el motor, el extractor y el launcher.
- `scripts/launcher.sh` abre la GUI con la raíz del repositorio como raíz portable (`OPTIMIZERGL_PORTABLE_ROOT`).
- Modo diagnóstico sin ventana: `./scripts/launcher.sh --selftest` (prueba catálogo de versiones, parseo de IDs de Workshop, lectura/borrado e instalación atómica de mods temporal, análisis de actualizaciones de mods, comparación de versiones/paquetes de actualización del launcher y construcción del comando del motor).
- Ayuda: `./scripts/launcher.sh --help`.

## 2. Pestañas

### Inicio

- Selector de carpeta de RimWorld (diálogo o ruta escrita) + botón **Comprobar**.
- Valida `Version.txt`, `Assembly-CSharp.dll`, `Data/Core`, `Assets.zip`, DLC oficiales, `assets/manifest.json`, huella de la copia contra el manifiesto y el catálogo verificado, y conteos/tamaños de assets mediante `OptimizerGL.Compat`.
- Muestra estado de la versión con punto de color, notas, problemas y DLC detectados/faltantes.
- **Extraer / actualizar assets**: ejecuta `AssetExtractor` en segundo plano con una barra de progreso por fases basada en contadores reales y salida en la pestaña Registro. Si el extractor informa un error, se muestra el detalle en Inicio y Registro; si el manifiesto está al día, el extractor no re-extrae.
- **Jugar**: solo se habilita con versión soportada, assets listos, huella verificada (`sha256:57af756e...` para `1.7.5041 rev1065` + 5 DLC) y conteos correctos. Inicia el motor con `--portable --portable-root <raíz> --game-dir <RimWorld> --frames 2147483647` (sin límite práctico de frames) y, si el proceso sigue vivo tras el arranque, **el launcher se cierra automáticamente**. Si el motor falla, el launcher queda abierto mostrando el error y las rutas de `data/logs/runtime.log` y `data/logs/compatibility.log`.

### Versiones

Pestaña **Versiones** con leyenda e historial:

| Punto | Estado | Significado |
|---|---|---|
| Verde | Catalogada / pendiente validación | Huella aceptada por el extractor/motor (`1.7.5041 rev1065`); validación visual y de rendimiento pendiente. |
| Amarillo | Nueva / sin probar | Build nueva detectada (por ejemplo otra build `1.7.x`) que todavía no se validó. |
| Rojo | No compatible | Versión conocida como incompatible (por ejemplo `1.6.4871 rev586`). |
| Gris | En desarrollo | Versión futura/en desarrollo (por ejemplo `1.8+` o builds `beta`/`preview`/`dev`). |

- Arriba se muestra **Tu copia detectada** con el estado real de la carpeta elegida (se clasifica dinámicamente: cualquier build `1.7.x` distinta de `1.7.5041 rev1065` aparece en amarillo). También muestra la huella SHA-256 de la copia y la configuración verificada, o el código de incompatibilidad concreto.
- Debajo, el **Historial** con las entradas del catálogo (`launcher/OptimizerGL.Launcher/versions.json`, embebido en el binario); la entrada verde incluye la huella verificada.
- Solo la versión con punto verde y huella catalogada es aceptada por el extractor, el launcher y el motor; las demás se rechazan con mensaje claro sin tocar Prefs/saves. Ver [`compatibilidad.md`](compatibilidad.md).

### Mods

- **Carpeta de mods:** por defecto `<RimWorld>/Mods` (la carpeta correspondiente de la copia elegida), editable con diálogo o ruta manual. Solo se escribe dentro de esa carpeta `Mods`; el resto de la copia de RimWorld no se toca.
- **SteamCMD:** detecta `steamcmd` en `PATH`, en la ruta configurada en Ajustes o en `data/tools/steamcmd/steamcmd.sh`. Si no existe, el botón **Instalar SteamCMD** descarga la versión oficial de Valve (`steamcmd_linux.tar.gz`) en `data/tools/steamcmd` (Linux).
- **Explorar/descargar desde Steam Workshop:**
  - **Buscar:** usa la API oficial `IPublishedFileService/QueryFiles` (app `294100`) y requiere una **Steam Web API key** gratuita, configurable en Ajustes.
  - **Ver / agregar por ID o URL:** acepta un ID numérico o una URL `steamcommunity.com/sharedfiles/filedetails/?id=...` y consulta `ISteamRemoteStorage/GetPublishedFileDetails` (público, sin key).
  - **Abrir Workshop en navegador:** abre la búsqueda de Steam Workshop en el navegador del sistema.
  - **Descargar:** usa SteamCMD con `force_install_dir`/`HOME` aislados bajo `data/` y `workshop_download_item 294100 <id>` con login anónimo; al terminar valida `About/About.xml`, copia el contenido descargado de forma atómica a `<carpetaMods>/<id>`, conserva un respaldo del mod anterior en `data/mod-backups/<id>/` y limpia la copia temporal de SteamCMD. Si la carpeta existe, pide confirmación para reemplazarla.
- **Actualizaciones de mods:**
  - Al iniciar (si está activada la opción en Ajustes) y con el botón **Buscar actualizaciones** se consultan solo los mods instalados en carpetas numéricas de Steam Workshop mediante `GetPublishedFileDetails`, sin descargar nada.
  - La primera vez que se ve un mod existente sin registro se toma su `time_updated` remoto como base; a partir de ahí, si Workshop publica un cambio, aparece como actualización pendiente.
  - Si hay actualizaciones al iniciar, el launcher muestra un diálogo con **Actualizar**, **Ignorar** y **Más tarde**. **Actualizar** descarga e instala los mods con SteamCMD (pidiendo confirmación si falta SteamCMD); **Ignorar** registra la versión remota ignorada en `config/launcher.json` y no vuelve a avisar hasta que ese mod cambie de nuevo; **Más tarde** no guarda nada.
  - En la tarjeta **Actualizaciones de mods** también se listan las pendientes con botones **Actualizar** e **Ignorar** por mod, **Actualizar todas** y **Restablecer ignoradas** para volver a mostrar las ignoradas.
  - Cada actualización pide confirmación (salvo la que ya viene del diálogo de inicio), valida el contenido nuevo antes de reemplazar, conserva el respaldo anterior y nunca borra el mod viejo si la descarga o validación fallan.
- **Mods instalados:** escanea las subcarpetas de la carpeta de mods, lee `About/About.xml` (`name`, `packageId`, `modVersion`, `authors`) y muestra archivos/tamaño. **Eliminar** pide confirmación y borra solo la carpeta del mod dentro de la carpeta de mods.
- Los mods descargados son contenido de terceros de Steam Workshop: no se incluyen en el repositorio ni en releases; cada usuario es responsable de cumplir la licencia de cada mod y los términos de Steam.

### Ajustes

- Carpeta de RimWorld, carpeta de Mods, ruta de SteamCMD y Steam Web API key.
- Sección **Actualizaciones**: versión actual del launcher, casillas **Buscar actualizaciones de mods al iniciar** y **Buscar actualizaciones de OptimizerGL al iniciar** (activadas por defecto), y botón **Buscar actualizaciones de OptimizerGL**.
- Los ajustes se guardan en `config/launcher.json` dentro de la raíz portable (ignorado por Git). La Steam Web API key se guarda localmente en texto plano; no se envía a OptimizerGL.
- Accesos directos para abrir configuración, logs y datos, y botón **Borrar cachés** (elimina `data/cache/` con confirmación; no afecta partidas, Prefs, assets ni mods).

### Actualización del launcher

- Consulta la última release pública de `Nahu06/OptimizerGL` en la API de GitHub (`releases/latest`). La versión actual del launcher es `0.3.8` (definida en el `.csproj`).
- Si hay una versión más nueva, muestra el mismo diálogo de confirmación con **Actualizar**, **Ignorar** y **Más tarde**. **Ignorar** guarda `ignoredLauncherVersion` y evita el aviso automático de esa versión; el botón manual de Ajustes vuelve a preguntar aunque esté ignorada. **Más tarde** solo pospone.
- Paquete esperado en la release:
  - **Dentro del AppImage** (`APPIMAGE` definido): asset `OptimizerGL-<versión>-x86_64.AppImage`; se verifica SHA-256 y cabecera ELF, se respalda el AppImage actual en `data/updates/backups/` y se reemplaza de forma atómica al cerrar el launcher.
  - **Modo repositorio/desarrollo** (sin `APPIMAGE`): asset cuyo nombre empiece por `OptimizerGL-launcher` y termine en `.zip`, `.tar.gz` o `.tgz`, con `OptimizerGLLauncher.dll` en la raíz o dentro de una única carpeta; se reemplaza el directorio del launcher con respaldo.
  - En ambos casos el asset debe publicar su SHA-256 en el campo `digest` (`sha256:...`) o en un asset hermano `<nombre>.sha256`/`<nombre>.sha256.txt`; sin checksum verificable no se aplica la actualización.
- Descarga a `data/updates/<versión>-<fecha>/download/`, verifica el SHA-256, extrae de forma segura (sin rutas `..`/absolutas ni enlaces) a `.../stage/` y prepara la aplicación al cerrar el launcher.
- Al confirmar **Actualizar**, el launcher lanza un script de actualización desacoplado (`data/updates/apply-update.sh`), se cierra, espera a que termine el proceso, respalda el directorio actual en `data/updates/backups/<versión>-<fecha>/`, reemplaza los archivos del launcher, limpia el staging y vuelve a abrir el launcher con `OPTIMIZERGL_PORTABLE_ROOT`. Los logs quedan en `data/updates/apply.log`.
- No se modifican `config/launcher.json`, `assets/`, `data/` del juego (salvo `data/updates`), partidas, Prefs ni mods. La aplicación automática está implementada para Linux; en el AppImage se reemplaza el propio archivo AppImage (respaldo incluido). Ver [`empaquetado.md`](empaquetado.md).
- Mientras no existan releases públicas en GitHub, la comprobación devuelve «Todavía no hay releases públicas de OptimizerGL en GitHub» sin afectar el uso normal.

### Registro

Salida de actividad del launcher, extracción de assets, búsquedas y descargas/instalaciones/borrados de mods.

## 3. Comportamiento "cerrarse al abrir el juego"

1. El launcher valida versión soportada y assets listos.
2. Construye el comando del motor y lanza el proceso con `Process.Start` (`WorkingDirectory` = raíz portable, argumentos `--portable --portable-root ... --game-dir ... --frames 2147483647`).
3. Espera ~400 ms: si el proceso terminó inmediatamente, muestra error y queda abierto; si sigue vivo, cierra la ventana del launcher (`Close()`).
4. El motor continúa como proceso independiente y escribe sus logs en `data/logs/` (`runtime.log`, `Player.log`, `performance-*.tsv`, `missing.tsv`).

## 4. Estructura y datos

```text
config/launcher.json          ajustes del launcher (local, ignorado por Git)
data/tools/steamcmd/          SteamCMD descargado (si se instaló desde el launcher)
data/steamcmd/prefix/         force_install_dir de SteamCMD
data/steamcmd/home/           HOME aislado para SteamCMD
data/mod-backups/<id>/        respaldos de mods reemplazados/actualizados
data/updates/                 paquetes preparados, backups y apply.log del launcher
data/cache/<namespace>/       glcache y atlascache aisladas por versión/huella/extractor/motor/schema
data/logs/                    logs del motor (runtime.log, compatibility.log, patches.log) y diagnósticos
assets/                       assets extraídos localmente
<RimWorld>/Mods/              carpeta de mods por defecto (editable)
```

## 5. Privacidad, red y legalidad

- El launcher no tiene telemetría. Motor, extractor y juego funcionan offline.
- Si las comprobaciones automáticas están activas (por defecto), al iniciar el launcher consulta la API pública de releases de GitHub y, si hay mods numéricos de Workshop instalados, los metadatos públicos de Steam Workshop (`GetPublishedFileDetails`). Son consultas de solo lectura para avisar de actualizaciones; se pueden desactivar en Ajustes. La comprobación de mods envía solo los IDs numéricos de los mods instalados a Steam; no se envían rutas, partidas, Prefs ni telemetría.
- Solo se descarga algo con acción explícita del usuario: actualizar mods (SteamCMD desde el CDN oficial de Valve y el ítem de Workshop), buscar en Steam Workshop (API oficial con la key opcional), o confirmar una actualización del launcher (asset y checksum desde GitHub).
- No se eluden licencias ni DRM; se requiere una copia legítima de RimWorld.
- El launcher muestra siempre el aviso de proyecto no oficial y el texto obligatorio de Ludeon Studios en la cabecera.
- Escribir en `<RimWorld>/Mods` es una excepción explícita y limitada a esa subcarpeta; nunca se modifican `Data`, `Assembly-CSharp.dll`, assets del juego ni partidas.

## 6. Validación realizada

- Build público `./scripts/build.sh "<RimWorld>"`: motor + extractor + launcher con **0 errores**.
- `OptimizerGLLauncher.dll --selftest`: **selftest ok** (clasificación verde/amarillo/rojo/gris, IDs de Workshop, escaneo/borrado de mod temporal, comando de lanzamiento seguro).
- GUI probada en escritorio (capturas): pestaña Inicio, pestaña Versiones con los cuatro colores e historial, pestaña Mods y diálogo de confirmación de actualización con **Actualizar / Ignorar / Más tarde**.
- API de Steam: `GetPublishedFileDetails` devolvió HugsLib (`818773962`, 2,3 MB) correctamente.
- Flujo real de mods en raíz temporal aislada: descarga/instalación de SteamCMD oficial, `workshop_download_item 294100 818773962` con login anónimo, copia a `Mods/818773962`, lectura de `About/About.xml` (`UnlimitedHugs.HugsLib`, 63 archivos, 2,3 MB) y borrado seguro.
- Actualizaciones automatizadas: lógica de actualización de mods (base, pendientes, ignoradas, marcar actualizado) y comparación de versiones/selector de asset cubiertas por `--selftest`; flujo real de descarga/verificación SHA-256/extracción del launcher contra un feed local, rechazo de SHA-256 inválido y aplicación del script de reemplazo con respaldo y reinicio probados en una raíz temporal aislada.
- Compatibilidad fase 4: `--selftest` valida catálogo de huellas, manifiesto sintético correcto, rechazo de huella no catalogada, huella distinta, schema incorrecto, manifiesto faltante, versión no soportada y aislamiento de namespace de caché. La GUI muestra el estado de huella/conteos y el botón **Borrar cachés**.
- No se ejecutó una partida desde el launcher durante la validación automatizada (para no tocar saves/prefs del usuario); el cierre al iniciar el motor está implementado y cubierto por el selftest del comando, pendiente de pulsación manual final.

## 7. Límites conocidos

- Linux es la plataforma inicial; la instalación automática de SteamCMD es para Linux (en Windows/macOS hay que configurar una ruta manual).
- La búsqueda en Workshop requiere Steam Web API key; agregar por ID/URL y descargar con SteamCMD funcionan sin key.
- No gestiona orden de carga, dependencias ni reglas de mods como RimSort; solo descarga, actualiza y elimina carpetas de mods. Las actualizaciones de Workshop no se pueden fijar a una versión anterior; el respaldo local sirve para recuperar la carpeta previa manualmente.
- En modo AppImage la actualización reemplaza el AppImage completo (launcher + motor + extractor); en modo repositorio/desarrollo actualiza el directorio del launcher. Ambas rutas verifican SHA-256 y conservan respaldo.
- No importa automáticamente `Prefs`/`Saves` de la ruta de Unity/RimWorld; el launcher usa `data/` y permite copiarlos manualmente.
- No hay perfiles múltiples ni aceptación bloqueante del disclaimer (el aviso está siempre visible en la cabecera).
- La compatibilidad de mods con OptimizerGL no está garantizada; depende de las APIs/shaders que use cada mod.
- Si Steam cambia SteamCMD o la API, la sección Mods puede requerir actualización; el resto del launcher y el motor siguen funcionando offline.
