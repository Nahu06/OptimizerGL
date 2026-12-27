# Preguntas frecuentes

## ¿OptimizerGL incluye RimWorld?

No. OptimizerGL no contiene el juego, ni `Assembly-CSharp.dll`, ni assets, ni DLC. El usuario debe tener una copia legítima de RimWorld y elegir su carpeta. El motor carga el juego desde esa copia.

## ¿Es un crack o un bypass de Steam/GOG?

No. No elude DRM, no emula Steam, no incluye claves ni parches de licencia. Solo ejecuta una copia legítima y completa del juego usando OpenGL en lugar de Unity/Vulkan.

## ¿Modifica mi instalación de RimWorld?

No. La carpeta del juego se abre en modo de solo lectura. Los assets extraídos, las cachés, Prefs y saves viven en la carpeta portable de OptimizerGL. La única excepción es la sección **Mods** del launcher: si vos descargás o eliminás mods, solo escribe dentro de la carpeta `Mods` elegida (por defecto `<RimWorld>/Mods`), con confirmación.

## ¿Por qué no incluyen los assets ya extraídos para que sea más fácil?

Porque los assets, textos, fuentes propietarias y DLLs de RimWorld son propiedad de Ludeon Studios y sus licenciantes. La EULA prohíbe compartirlos o extraerlos y distribuirlos por separado. El extractor local (`./scripts/extract-assets.sh "<carpeta-de-RimWorld>"`) los genera en tu `assets/` desde tu copia legítima; el launcher también ofrece el botón **Extraer / actualizar assets**.

## ¿Necesito conexión a Internet para jugar?

Para jugar no: una vez descargado OptimizerGL y con tu copia del juego, el motor y el extractor funcionan offline. El launcher no incluye telemetría. Si dejás activadas las comprobaciones automáticas de actualizaciones (Ajustes), al iniciar consulta metadatos públicos de GitHub Releases y Steam Workshop; podés desactivarlas. Solo se descarga algo con tu confirmación (actualizar mods/launcher, instalar SteamCMD o buscar en Workshop).

## ¿Dónde se guardan mis partidas y preferencias?

En la carpeta portable (`data/`). La importación de Prefs/saves existentes desde la interfaz del launcher todavía está pendiente; por ahora se pueden copiar manualmente a `data/Config/Prefs.xml` y `data/Saves/` sin modificar los originales.

## ¿Funciona en Windows o macOS?

La plataforma inicial es Linux con OpenGL y .NET 10. Windows/macOS están fuera del alcance inicial y se evaluarán más adelante. El código usa .NET/OpenTK/SkiaSharp, que son multiplataforma, pero el empaquetado, las librerías nativas y las pruebas deben hacerse por plataforma.

## ¿Funciona con mods?

El objetivo es cargar mods normales de RimWorld desde la copia del usuario, pero cada mod puede usar APIs o shaders no cubiertos. La pestaña **Mods** del launcher permite buscar/descargar mods de Steam Workshop con SteamCMD a la carpeta `Mods` y eliminar los instalados; no gestiona orden de carga ni dependencias. Los mods tienen sus propias licencias, el proyecto no los distribuye ni garantiza compatibilidad con todos.

## ¿Funciona con todos los DLC?

El extractor detecta qué DLC oficiales (`Royalty`, `Ideology`, `Biotech`, `Anomaly`, `Odyssey`) están instalados, extrae solo lo presente y lista los ausentes en `missingDlc`. El soporte de cada DLC debe validarse por versión.

## ¿Qué pasa si Ludeon actualiza RimWorld?

Puede romper OptimizerGL. El motor está acoplado al assembly y a los datos de la versión 1.7.5041 rev1065. El launcher y el motor validan versión, manifiesto, huella verificada (`sha256:57af756e...` con los 5 DLC), DLC y conteos de assets antes de arrancar; si algo no coincide, muestran un error claro con código (`compat.*`), no arrancan a medias y no borran partidas ni prefs. Hace falta adaptar el motor y publicar una actualización; ver [`compatibilidad.md`](compatibilidad.md).

## ¿Por qué el nombre OptimizerGL?

Es el nombre propio del proyecto. No usa marcas de Ludeon Studios y deja claro que es un motor de render OpenGL independiente, no una versión oficial de RimWorld.

## ¿Es oficial de Ludeon Studios?

No. Es un proyecto independiente, no afiliado, patrocinado ni respaldado por Ludeon Studios Inc. Ver [`../DISCLAIMER.md`](../DISCLAIMER.md).

## ¿Es gratis? ¿Puedo venderlo o ponerle publicidad?

El proyecto se distribuye gratis bajo licencia MIT para su código propio. La EULA de Ludeon restringe la explotación comercial de Obras Derivadas, la publicidad y las donaciones atadas al producto. No se debe vender ni comercializar. Si en el futuro se aceptan donaciones, deben ser generales, no atadas a la entrega de un producto o servicio y sin presión.

## ¿Puedo contribuir?

Sí, siempre que cumplas [`../CONTRIBUTING.md`](../CONTRIBUTING.md) y la política de assets: nada de archivos del juego, descompilados, DLLs propietarias ni DRM. Los aportes se licencian bajo MIT.

## ¿OptimizerGL es legal?

OptimizerGL no distribuye contenido de Ludeon y exige una copia legítima, pero la EULA tiene cláusulas sobre modificación, obras derivadas y descompilación que conviene revisar. Este repositorio no es asesoramiento legal; ver [`../DISCLAIMER.md`](../DISCLAIMER.md) y [`fase-0-modelo-legal.md`](fase-0-modelo-legal.md).

## Todavía no hay release, ¿qué puedo hacer?

Clonar el repositorio, compilar con `./scripts/build.sh "<carpeta-de-RimWorld>"` y abrir `./scripts/launcher.sh`, o generar el AppImage con `./scripts/package-appimage.sh "<carpeta-de-RimWorld>"` y ejecutar `dist/OptimizerGL-<versión>-x86_64.AppImage`. Las fases 1–5 están completas localmente; el AppImage está listo en `dist/` pero todavía no se publicó una release en GitHub. Ver [`launcher.md`](launcher.md), [`extractor.md`](extractor.md), [`compatibilidad.md`](compatibilidad.md) y [`empaquetado.md`](empaquetado.md).

## ¿OptimizerGL y los mods se actualizan solos?

El launcher puede comprobar actualizaciones al iniciar y preguntar con **Actualizar / Ignorar / Más tarde**. En **Mods** consulta cambios de los mods de Steam Workshop instalados (carpetas numéricas), descarga con SteamCMD si confirmás y guarda un respaldo del mod anterior en `data/mod-backups/`. **Ignorar** evita el aviso de esa versión hasta que el mod cambie de nuevo; **Restablecer ignoradas** vuelve a mostrarlas. Para el launcher consulta las releases públicas de GitHub, verifica SHA-256 y aplica la actualización al cerrarlo con respaldo previo; **Ignorar** recuerda esa versión para el aviso automático (el botón manual de Ajustes vuelve a preguntar). Todo se puede desactivar en Ajustes.

## ¿SteamCMD es seguro o viola algo?

SteamCMD es la herramienta oficial de Valve para descargar contenido de Steam Workshop; el launcher la usa con login anónimo para ítems públicos y nunca pide tu contraseña de Steam. No es un bypass de DRM, pero su uso queda sujeto a los términos de Valve y a la licencia de cada mod. Algunos mods privados o restringidos pueden no descargarse en modo anónimo; en ese caso se pueden descargar desde el cliente de Steam o copiar manualmente a `Mods`.

## ¿Por qué a veces no arranca aunque tenga RimWorld 1.7.5041 rev1065?

OptimizerGL valida la huella SHA-256 de toda la copia (assembly, `Assets.zip` de Core y DLC, `resources.assets`) y exige que coincida con el manifiesto y con el catálogo verificado, además de que los conteos de assets sean correctos. Una copia modificada, una combinación de DLC no probada o assets de otra instalación se rechazan con `compat.fingerprint_unverified`, `compat.fingerprint_mismatch` o `compat.assets_incomplete`. No es un fallo de tu partida: no se tocan Prefs ni saves; re-extraé assets si el manifiesto está viejo o esperá una versión que soporte esa configuración. Ver [`compatibilidad.md`](compatibilidad.md).

## ¿Dónde están los diagnósticos de compatibilidad y caché?

En `data/logs/compatibility.log` (errores de versión/huella/parches), `data/logs/patches.log` (parches Harmony aplicados/faltantes) y `data/logs/runtime.log`. Las cachés viven en `data/cache/<namespace>/` y se pueden borrar desde Ajustes con **Borrar cachés**; se reconstruyen solas.

## ¿Cómo uso el AppImage?

Ejecutalo con permisos de ejecución (`chmod +x OptimizerGL-0.3.8-x86_64.AppImage`) y abrilo con doble clic o desde terminal. El launcher usa `${XDG_DATA_HOME:-$HOME/.local/share}/OptimizerGL` para `assets/`, `data/` y `config/`; podés cambiarlo con `OPTIMIZERGL_PORTABLE_ROOT=/ruta/portable`. No requiere .NET instalado. Si tu sistema no tiene FUSE, usá `./OptimizerGL-0.3.8-x86_64.AppImage --appimage-extract-and-run`. Ver [`empaquetado.md`](empaquetado.md).
