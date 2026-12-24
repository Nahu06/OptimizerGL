# Privacidad y seguridad

## 1. Principios

- **Local por diseño:** OptimizerGL ejecuta el juego con archivos locales del usuario. No requiere conexión a Internet para funcionar.
- **Sin telemetría:** no hay analytics, crash reporting automático, identificadores únicos, ni envío de datos a servidores del proyecto.
- **Sin cuentas:** el launcher no pide usuario, contraseña de Steam ni datos de pago. La sección Mods puede usar una Steam Web API key gratuita opcional para buscar en Workshop; se guarda solo localmente en `config/launcher.json` y se envía únicamente a la API oficial de Steam.
- **Sin permisos elevados:** no requiere administrador/root ni instala servicios.
- **Copia del juego en solo lectura:** OptimizerGL no modifica el juego. La única excepción es la sección **Mods** del launcher, que solo escribe dentro de la carpeta `Mods` elegida por el usuario (por defecto `<RimWorld>/Mods`) cuando este descarga o elimina mods.
- **Sin DRM bypass:** no se implementan emuladores de Steam, cracks ni parches de licencia.

## 2. Datos que se guardan localmente

| Dato | Ubicación | Finalidad |
|---|---|---|
| `Prefs.xml`, `Saves/` | `data/` | Preferencias y partidas del usuario |
| Logs | `data/logs/` | Diagnóstico y soporte (`runtime.log`, `Player.log`, `compatibility.log`, `patches.log`, etc.) |
| Cachés (`glcache`, `atlascache`, metadatos) | `data/cache/<namespace>/` | Rendimiento de arranque/carga, aisladas por versión/huella/extractor/motor/schema |
| Assets extraídos | `assets/` | Ejecutar el juego sin releer el empaquetado original |
| Configuración del launcher | `config/launcher.json` | Recordar copia del juego, carpeta de mods, ruta de SteamCMD y Steam Web API key opcional (local) |
| SteamCMD (opcional) | `data/tools/steamcmd/` y `data/steamcmd/` | Herramienta oficial de Valve y prefijo aislado para descargar mods de Workshop |
| Respaldos de mods actualizados | `data/mod-backups/<id>/` | Copia del mod anterior antes de reemplazarlo |
| Actualizaciones del launcher | `data/updates/` | Paquete preparado, respaldo del launcher anterior y `apply.log` |
| `assets/manifest.json` | `assets/` | Procedencia, versión y hashes |

Todos estos datos permanecen en la máquina del usuario. El proyecto no los sube ni los recopila. En el AppImage, `assets/`, `data/` y `config/launcher.json` se guardan por defecto en `${XDG_DATA_HOME:-$HOME/.local/share}/OptimizerGL` (o en `OPTIMIZERGL_PORTABLE_ROOT` si se define); el AppImage en sí no incluye datos de usuario.

## 3. Logs

Los logs pueden contener información sensible: rutas con nombre de usuario, nombre de la copia del juego, nombres de mods, mensajes del juego, detalles de GPU/drivers y, en caso de error, fragmentos de datos del juego.

Recomendaciones para el usuario antes de compartir un log:

- Revisar y eliminar rutas personales, nombres de usuario e IDs.
- No adjuntar partidas (`*.rws`), `Prefs.xml`, archivos de `Data/` ni DLLs.
- Compartir solo la parte relevante o el `[startup]`/error solicitado.

El launcher ya permite abrir la carpeta de logs desde Ajustes. Copiar un diagnóstico sanitizado queda como mejora pendiente.

## 4. Red

- El motor y el extractor no usan red.
- El launcher tiene comprobaciones automáticas de actualizaciones activadas por defecto y desactivables en Ajustes: al iniciar consulta la API pública de releases de GitHub (`Nahu06/OptimizerGL`) y, si hay mods numéricos de Steam Workshop instalados, los metadatos públicos de Workshop (`GetPublishedFileDetails`). Son consultas de solo lectura que no incluyen telemetría; la comprobación de mods envía únicamente los IDs numéricos de los mods instalados a la API pública de Steam, sin rutas, partidas, Prefs ni identificadores de usuario.
- La sección **Mods** usa la API oficial de Steam Workshop (`GetPublishedFileDetails` pública; `QueryFiles` solo si hay API key), descarga SteamCMD desde el CDN oficial de Valve si el usuario confirma instalarlo y descarga el mod elegido con SteamCMD (login anónimo). Solo hace red cuando el usuario busca, actualiza o descarga mods.
- La actualización del launcher consulta GitHub Releases y solo descarga el asset si el usuario elige **Actualizar**; exige un SHA-256 publicado (`digest` o asset `.sha256`) y lo verifica antes de extraer y aplicar. No se aplica ninguna actualización sin confirmación.
- El launcher no descarga DLLs, assets ni parches desde servidores del proyecto distintos de las releases oficiales del propio OptimizerGL en GitHub.
- No se incluye auto-update silencioso: siempre hay confirmación con **Actualizar / Ignorar / Más tarde** y las versiones ignoradas se recuerdan localmente.
- No se implementa emulación de Steam ni bypass de DRM: SteamCMD es la herramienta oficial de Valve y los mods son contenido de terceros bajo responsabilidad del usuario.

## 5. Manejo de archivos y validación

El extractor (fase 2) y el launcher (fase 3) implementados cumplen:

- Validar que las rutas estén dentro de la copia del juego o de la carpeta portable esperada.
- No seguir enlaces simbólicos que apunten fuera de las carpetas permitidas.
- Rechazar rutas ZIP con `..`, absolutas o con unidad antes de escribir (implementado en `ZipReader`).
- Limitar tamaños y cantidades de archivos para evitar agotar disco o memoria con archivos corruptos.
- Reportar archivos faltantes o corruptos con mensajes claros y sin crashear.
- Escribir en `assets/` y `data/` de forma atómica o con archivos temporales para no dejar estados a medias (el manifiesto usa `manifest.json.tmp` → `manifest.json`).
- No ejecutar código ni scripts provenientes de la copia del juego o de los mods.
- Mantener la copia del juego en solo lectura; el extractor solo escribe bajo `assets/`.
- El launcher solo escribe en la raíz portable, `config/launcher.json`, `data/tools/steamcmd`, `data/steamcmd` y en la carpeta `Mods` elegida cuando el usuario descarga, reemplaza o elimina un mod.
- Al eliminar un mod, el launcher valida que la carpeta esté dentro de la carpeta `Mods` y pide confirmación explícita; al reemplazar o actualizar un mod instalado también pide confirmación y conserva un respaldo del mod anterior.
- Las actualizaciones del launcher se extraen con validación de rutas (sin `..`, rutas absolutas ni enlaces), se aplican al cerrar el proceso con un respaldo previo y verifican SHA-256; los archivos de configuración, assets, partidas y mods no se reemplazan.
- El extractor y la sección Mods no envían datos a servidores de OptimizerGL; el motor no usa red.
- La validación de compatibilidad (fase 4) es local: lee la copia del juego y `assets/manifest.json`, calcula SHA-256 y escribe solo `data/logs/compatibility.log` y `data/logs/patches.log`; no envía datos ni modifica el juego. Los errores se detectan antes de cargar Prefs/saves.

## 6. Dependencias y cadena de suministro

- Las dependencias se restauran por NuGet con versiones fijadas en los `.csproj`.
- No se publican binarios de dependencias modificados.
- Antes de una release se debe verificar que los paquetes y sus licencias coincidan con [`../THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md).
- Las releases deben incluir hashes (SHA-256) de los artefactos publicados.

## 7. Reporte de vulnerabilidades

Ver [`../SECURITY.md`](../SECURITY.md). No abrir issues públicos para vulnerabilidades explotables; usar GitHub Security Advisories o el canal privado indicado por el responsable. No adjuntar archivos propietarios de RimWorld ni partidas en el reporte.

## 8. Alcance

Quedan fuera del alcance de seguridad de OptimizerGL:

- Vulnerabilidades del juego RimWorld o de sus DLLs (reportarlas a Ludeon Studios).
- Mods de terceros y código que el usuario cargue en el juego.
- Configuraciones inseguras de drivers o del sistema operativo.
