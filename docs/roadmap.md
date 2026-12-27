# Roadmap

Este roadmap refleja las fases definidas para llevar OptimizerGL de proyecto personal a un repositorio público portable. Las fases 0, 1 y 2 están completadas e integradas en este repositorio; las demás están pendientes o en diseño.

## Fase 0 — Modelo legal y de distribución (completada, 2026-12-23)

Entregables:

- [x] Repositorio público separado con nombre **OptimizerGL**.
- [x] `README.md`, `DISCLAIMER.md`, `TRADEMARKS.md`.
- [x] `LICENSE` MIT para código/documentación propios.
- [x] `THIRD-PARTY-NOTICES.md` + `LICENSES/` con textos completos.
- [x] Política de assets y propiedad intelectual (lista negra, shims, fuentes, DLLs de referencia).
- [x] Modelo de distribución portable y flujo de primera ejecución.
- [x] Política de versiones, huellas y cachés.
- [x] Política de privacidad y seguridad.
- [x] Checklist previo a publicación.

Ver [`fase-0-modelo-legal.md`](fase-0-modelo-legal.md).

## Fase 1 — Motor portable (completada e integrada, 2026-12-23)

Objetivo: que el motor pueda ejecutarse desde una carpeta portable arbitraria sin rutas fijas ni estado global.

Tareas:

- [x] Renombrar ensamblados/namespaces/ejecutable a OptimizerGL (ejecutable/ensamblado host `OptimizerGL`; namespaces internos y `RimWorld.Engine` se mantienen con alias visible `OptimizerGL`).
- [x] CLI explícita: `--game-dir`, `--assets-dir`, `--data-dir`, `--logs-dir`, `--portable`, `--portable-root` (y variables `OPTIMIZERGL_*`).
- [x] Resolver `assets/`, `data/`, `logs/`, `cache/`, `temp/` relativos a la raíz portable (`config/` del launcher queda para la fase 3).
- [x] Reemplazar `PersistentDataPath` global por `data/` portable (con opción de carpeta de usuario o ruta explícita).
- [x] Código del motor, shims, tools y scripts públicos integrados en este repositorio (`src/`, `shims/`, `tools/`, `scripts/build.sh`, `scripts/run.sh`), sin rutas personales ni archivos del juego. Los scripts internos de pruebas personales no se copiaron.
- [x] Compilar sin `libs/` versionada: `Brutal.Core.Logging.dll` se toma de la copia del juego vía `GameDir`/`RimWorldGameDir`/`BrutalCoreLoggingDll` y no se copia al output.
- [x] Corregir `.texture-meta.tsv` y cachés para usar rutas relativas/portables (validado moviendo la carpeta portable).
- [x] Manejo robusto de rutas con espacios y acentos; carpeta movida y carga de partida/planeta en modo portable validadas.
- [x] Logs y errores claros si falta la copia del juego o un asset.

Criterio de aceptación: copiar la carpeta portable a otra ruta y ejecutar sin recompilar ni editar archivos. **Validado** en el árbol de desarrollo (incluida ruta con espacios y `ñ`, y carga de partida + planeta) y en el binario compilado desde este repositorio público (menú en modo portable). Queda repetir la prueba en una instalación limpia cuando exista el empaquetado (fase 5).

Ver [`cli-y-rutas.md`](cli-y-rutas.md) para el contrato de CLI, rutas y compilación.

## Fase 2 — Extractor local de assets (completada e integrada, 2026-12-23)

Objetivo: que un usuario con solo su copia de RimWorld genere `assets/` localmente.

Tareas:

- [x] Herramienta C# multiplataforma `tools/AssetExtractor` (sin Python/bash/UnityPy externos para el usuario final).
- [x] Validación de la copia: `Version.txt`, `Assembly-CSharp.dll`, `Data/Core`, DLC, `Assets.zip` y versión soportada exacta.
- [x] Cálculo de `gameFingerprint` y `assets/manifest.json`.
- [x] Extracción/conversión local de texturas (DDS/BC7/BC4 + PNG, overlays Unity y extras de bundles), sonidos, textos y fuentes desde la copia del usuario; fuente abierta LiberationSans incluida en el repo.
- [x] Tolerancia a DLC ausentes y archivos faltantes; reporte claro con `missingDlc`, avisos y `--verify`.
- [x] Progreso por consola/log y `--force` para borrar/rehacer assets generados.
- [x] Idempotencia: si la huella y los conteos coinciden, no re-extrae (~2 s).
- [x] Verificación de que nunca escribe en la carpeta del juego (solo lectura; salida bajo `assets/`).

Criterio de aceptación: copia del juego → `assets/manifest.json` válido y juego ejecutable. **Validado** en el árbol de desarrollo: extracción completa (8727 PNG, 8717 DDS, 2437 sonidos Core, 3733 sonidos DLC, 10 textos, 4 fuentes) con 0 fallos; el motor arrancó al menú, cargó `Recién llegados1.rws` y entró al planeta con esos assets, sin errores ni `[missing]`; `--verify` OK, idempotencia ~2 s y reconstrucción `--force` OK. Queda probar el flujo completo en empaquetado/instalación limpia (fase 5).

Ver [`extractor.md`](extractor.md).

## Fase 3 — Launcher

Objetivo: interfaz mínima y robusta para validar, extraer y lanzar.

Estado: **completada en su alcance mínimo e integrada** (`launcher/OptimizerGL.Launcher`, Avalonia 11.3.24; ver [`launcher.md`](launcher.md)). Incluye validación de copia, extracción de assets, lanzamiento que cierra el launcher al abrir el motor, pestaña **Versiones** con puntos verde/amarillo/rojo/gris y sección **Mods** para buscar/descargar desde Steam Workshop con SteamCMD y eliminar mods instalados.

Tareas:

- [x] Aviso visible del proyecto no oficial y texto obligatorio de Ludeon en la cabecera de la UI.
- [ ] Primer inicio con aceptación bloqueante del aviso legal.
- [x] Selector de carpeta de RimWorld y validación (incluye versión, archivos del juego, DLC y assets).
- [x] Tabla de versiones soportadas (catálogo embebido `versions.json`) y mensaje claro si la copia no coincide.
- [x] Historial **Versiones** con puntos verde (verificada), amarillo (nueva/sin probar), rojo (no compatible) y gris (en desarrollo).
- [x] Ejecución del extractor si hace falta (botón «Extraer / actualizar assets»).
- [x] Sección **Mods**: búsqueda en Steam Workshop, alta por ID/URL, descarga con SteamCMD a la carpeta `Mods`, listado y eliminación con confirmación.
- [x] Actualizaciones de mods: comprobación al iniciar (metadatos públicos de Workshop), **Actualizar / Ignorar / Más tarde**, versiones ignoradas persistentes, restablecer ignoradas, respaldo del mod anterior e instalación atómica.
- [x] Actualización del launcher: consulta de GitHub Releases, confirmación **Actualizar / Ignorar / Más tarde**, versión ignorada persistente, verificación SHA-256, extracción segura, respaldo y aplicación al cerrar con reinicio (Linux).
- [x] Recordar la última copia y carpeta de mods en `config/launcher.json`.
- [x] Botones: Jugar, re-extraer assets, abrir logs/configuración/datos; el launcher se cierra al iniciar el motor.
- [x] Mostrar errores y logs si el motor falla; no cerrar en silencio.
- [ ] Opciones de modo portable vs carpeta de usuario, resolución/fullscreen e idioma en la UI.
- [ ] Importar Prefs/saves existentes sin sobrescribir sin confirmación.
- [ ] Borrar cachés desde la UI.
- [ ] Perfiles múltiples.
- [x] Criterio mínimo cumplido: usuario nuevo elige carpeta, extrae assets y juega sin tocar terminal; quedan las mejoras opcionales anteriores.

## Fase 4 — Compatibilidad y actualizaciones

Objetivo: comportamiento predecible cuando Ludeon actualiza el juego.

Tareas:

Estado: **completada e integrada**. Ver [`compatibilidad.md`](compatibilidad.md).

- [x] Tabla de versiones soportadas con huellas (`CompatibilityCatalog.KnownFingerprints` + `versions.json`; huella verificada de `1.7.5041 rev1065` con los 5 DLC).
- [x] Verificación de versión, manifiesto, huella, DLC y conteos de assets al arrancar en launcher y motor (`OptimizerGL.Compat`); `--compat-check`; códigos de error y `data/logs/compatibility.log`.
- [x] Invalidación de cachés por huella/versión/extractor/motor/schema (`data/cache/<namespace>/{glcache,atlascache}`), recuperación de cachés corruptas con aviso y botón **Borrar cachés** en el launcher.
- [x] Parches Harmony defensivos: `PatchAudit` distingue críticos/opcionales, registra `[compat][patch-missing]`/`[compat][patch-failed]`, escribe `data/logs/patches.log` y falla con código 4 si un crítico falta; perfiladores opcionales también registran objetivos faltantes.
- [x] Pruebas de regresión con datos sintéticos y matrices de arranque/carga (selftest del launcher, `--compat-check`, copia real +5 DLC, fallos de manifiesto/huella/versión, caché corrupta y namespace).
- [x] Documento de compatibilidad y notas de release por versión de RimWorld (`docs/compatibilidad.md` con códigos, matriz y recuperación).
- [x] Revisión de shims/parches para reducir acoplamiento innecesario: auditoría de parches del host, separación de críticos/opcionales, validación centralizada en `OptimizerGL.Compat` y eliminación de fallos silenciosos; los shims de runtime mantienen su alcance documentado.

Criterio de aceptación: una copia con versión no soportada, huella no verificada, manifiesto inválido o assets incompletos muestra un error claro y no toca saves/prefs.

## Fase 5 — Empaquetado y pruebas

Objetivo: releases portables completas y verificables.

Estado: **completada para Linux x64 en formato AppImage** (ver [`empaquetado.md`](empaquetado.md) y [`notas-de-release.md`](notas-de-release.md)). Windows/macOS y `.tar.gz` quedan fuera del alcance inicial.

Tareas:

- [x] Publicación self-contained de .NET 10 para Linux x64 (motor, extractor y launcher).
- [x] Incluir librerías nativas necesarias (OpenTK/GLFW/OpenGL, SkiaSharp, Avalonia) y sus licencias en el AppImage.
- [x] Empaquetado AppImage para Linux con icono (`resources/OptimizerGL.png`), desktop, AppRun y actualización del propio AppImage.
- [x] Verificar que el paquete no incluya `assets/`, `libs/`, DLLs del juego, saves, prefs, logs, archivos locales de depuración ni configuración local (chequeo automático en `package-appimage.sh`).
- [x] Incluir `DISCLAIMER.md`, `TRADEMARKS.md`, `LICENSE`, `THIRD-PARTY-NOTICES.md`, `LICENSES/` y documentación bajo `usr/share/doc/OptimizerGL/`.
- [x] Matriz de pruebas: AppImage limpio, ruta con espacios/acentos, Core-only/combinaciones no catalogadas (rechazo explícito), AppImage movido, cachés vacías/corruptas (fase 4), versión no soportada y ejecución offline/sin red para motor/extractor.
- [x] Hashes SHA-256 de artefactos (`dist/*.sha256`, `dist/SHA256SUMS`).
- [x] Notas de release con versión de RimWorld soportada y aviso obligatorio de Ludeon (`dist/RELEASE_NOTES-<versión>.md` + plantilla en docs).

Criterio de aceptación: un usuario con RimWorld legítimo ejecuta el AppImage, elige su carpeta, extrae assets y juega en una instalación limpia. Publicación en GitHub pendiente de subir el artefacto de `dist/`.

## Futuro (post-publicación)

- Soporte Windows/macOS si hay interés y viabilidad técnica.
- Optimizaciones de rendimiento adicionales (ver roadmap técnico interno del motor).
- Mejoras de compatibilidad con mods y DLC.
- Documentación de usuario y guía de solución de problemas.
- Canal de donaciones opcional, general y no atado al producto, cumpliendo la EULA.
