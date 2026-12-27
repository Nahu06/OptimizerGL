# Compatibilidad, huellas y parches defensivos (fase 4)

**Estado:** fase 4 completada e integrada. El motor, el extractor y el launcher comparten ahora la misma lógica de huella (`src/OptimizerGL.Compat`) y la validación estricta de copia/manifiesto antes de arrancar.

## 1. Matriz de versiones y huellas verificadas

| gameVersion | gameFingerprint | Configuración | Estado |
|---|---|---|---|
| `1.7.5041 rev1065` | `sha256:57af756efd13916a0c9fb9a90e7af39e3613f43717ea5af73ba20e65880588ba` | RimWorld 1.7.5041 rev1065 + los 5 DLC oficiales (Royalty, Ideology, Biotech, Anomaly, Odyssey) | **Catalogada / soportada; validación visual pendiente** |
| Otra `1.7.x` | — | — | Nueva / sin probar (amarillo; no arranca) |
| `1.6.x` u otras líneas | — | — | No compatible (rojo) |
| `1.8+` o `dev`/`beta`/`preview`/`rc` | — | — | En desarrollo (gris) |

La huella `gameFingerprint` se calcula con el esquema `optimizergl-assets-v1`:

```text
SHA-256(
  "optimizergl-assets-v1\n"
  "version=<Version.txt>\n"
  "assembly=<sha256 de Assembly-CSharp.dll>\n"
  "coreZip=<sha256 de Assets.zip>\n"
  "dlc:<DLC>=<sha256 de Data/<DLC>/Assets.zip>\n"   (DLC presentes, en orden oficial)
  "resources=<sha256 de RimWorld*_Data/resources.assets>\n"
  "resourcesResS=<sha256 de RimWorld*_Data/resources.assets.resS>\n"
)
```

- El extractor (`tools/AssetExtractor`) y el validador (`src/OptimizerGL.Compat`) usan exactamente la misma función (`GameFingerprint.Compute`).
- Una copia con la versión correcta pero una huella que no esté en la tabla se rechaza con `compat.fingerprint_unverified`. Esto incluye copias modificadas y combinaciones de DLC todavía no validadas (por ejemplo, Core solo). Para habilitar una combinación nueva hay que probarla y agregar su huella a `CompatibilityCatalog.KnownFingerprints` y a la tabla anterior.
- El catálogo de la UI (`launcher/OptimizerGL.Launcher/versions.json`) muestra la huella de la versión verificada; la validación real la hace `OptimizerGL.Compat`.

## 2. Validación al arrancar

### 2.1 Launcher

`GameCopyValidator` usa `CompatibilityValidator.Validate(gameDir, assetsDir)` antes de habilitar **Jugar**. Comprueba:

1. `Version.txt`, `Assembly-CSharp.dll`, `Assets.zip` y `Data/Core`.
2. `assets/manifest.json`: `schema`, `extractorVersion`, `gameVersion`, `gameFingerprint`, `dlc`/`missingDlc`, conteos/tamaños y hashes SHA-256 por archivo por carpeta (`textures`, `ddsOriginals`, `sounds`, `soundsDlc`, `texts`, `fonts`) y `collisions`.
3. Huella actual de la copia de RimWorld contra la huella del manifiesto y contra el catálogo verificado.

Si falla, **Jugar** queda deshabilitado, se muestra el mensaje/código y **Extraer / actualizar assets** sigue disponible cuando la copia existe. Los errores de assets no esperados se muestran en Inicio y **Versiones**.

### 2.2 Motor

`RimWorld.Host` ejecuta la misma validación en `Program.Main` antes de `Run`:

- Si falla, escribe `[compat][error] <código>: <mensaje>` en consola y en `data/logs/compatibility.log`, y sale con código **2** sin llegar a cargar el juego ni tocar Prefs/saves.
- Si pasa, imprime `[compat] ...`, la huella y la configuración coincidente, y usa una caché aislada por namespace (ver sección 4).
- `--compat-check` ejecuta solo la validación y devuelve 0 (compatible) o 2 (incompatible), sin iniciar OpenGL ni crear datos de juego. Útil para scripts y diagnóstico.
- `data/logs/compatibility.log` registra fallos de compatibilidad y de parches críticos.

### 2.3 Códigos de error

| Código | Significado |
|---|---|
| `compat.game_missing` / `compat.game_invalid_path` | Carpeta de RimWorld inexistente o ruta inválida. |
| `compat.version_missing` / `compat.version_unreadable` | Falta o no se puede leer `Version.txt`. |
| `compat.unsupported_version` | Versión distinta de `1.7.5041 rev1065`. |
| `compat.assembly_missing` | No se encontró `Assembly-CSharp.dll`. |
| `compat.core_zip_missing` / `compat.core_data_missing` | Faltan `Assets.zip` o `Data/Core`. |
| `compat.resources_missing` | Faltan `resources.assets` y/o `resources.assets.resS`; la copia está incompleta. |
| `compat.assets_dir_missing` | No hay carpeta de assets configurada. |
| `compat.manifest_missing` | No existen assets extraídos (`assets/manifest.json`). |
| `compat.manifest_invalid` | JSON inválido o ilegible. |
| `compat.manifest_schema` | `schema` distinto de `2`; re-extraer. |
| `compat.extractor_outdated` | `extractorVersion` distinta de `3`; re-extraer. |
| `compat.manifest_game_version` | Los assets son de otra versión de RimWorld; re-extraer. |
| `compat.manifest_fingerprint_invalid` | Falta una huella SHA-256 válida en el manifiesto. |
| `compat.manifest_dlc_mismatch` | Los DLC del manifiesto no coinciden con los de la copia; re-extraer. |
| `compat.fingerprint_error` | Error de lectura al calcular la huella de la copia. |
| `compat.fingerprint_mismatch` | La copia cambió o los assets son de otra instalación; re-extraer. |
| `compat.fingerprint_unverified` | Versión soportada pero huella/combinación de DLC no verificada en el catálogo. |
| `compat.assets_incomplete` | Los conteos/tamaños o los hashes SHA-256 por archivo no coinciden con el manifiesto; re-extraer. |
| `compat.patch_failed` | Falló un parche Harmony crítico; ver `data/logs/patches.log`. |
| `compat.ok` | Copia compatible y lista para iniciar. |

## 3. Recuperación ante errores

1. Si el código es de manifiesto/huella/assets: ejecutar **Extraer / actualizar assets** en el launcher o `./scripts/extract-assets.sh "<RimWorld>"`. El extractor recalcula la huella y escribe un manifiesto nuevo; después `./scripts/extract-assets.sh ... --verify` debe dar OK.
2. Si es `compat.unsupported_version` o `compat.fingerprint_unverified`: no hay nada que re-extraer; hace falta una versión de OptimizerGL que soporte esa versión/huella. No se borran Prefs ni partidas.
3. Si es `compat.patch_failed`: revisar `data/logs/patches.log` y `data/logs/compatibility.log`. Un parche crítico faltante indica que el assembly cambió; no forzar el arranque.
4. Si hay dudas de caché: borrar cachés desde Ajustes en el launcher o eliminar `data/cache/`; nunca afecta partidas, Prefs, assets ni mods.

## 4. Cachés por huella y versión

- El motor usa `data/cache/<namespace>/glcache` y `data/cache/<namespace>/atlascache`, con:
  `namespace = <gameVersion>-<fingerprint[:16]>-x<extractorVersion>-e<engineVersion>-s<schema>`.
- Un cambio de huella, extractor, versión del motor o schema usa automáticamente otro namespace, por lo que las cachés viejas no se reutilizan. No contienen rutas absolutas, así que mover la carpeta portable no las invalida.
- Los archivos de caché corruptos o incompatibles se descartan, se registran con `[cache] ... descartado` y se reconstruyen; las escrituras usan archivo temporal + reemplazo.
- El botón **Borrar cachés** de Ajustes elimina `data/cache/` con confirmación.

## 5. Parches Harmony defensivos

`Program.ApplyPatches` usa `PatchAudit` para registrar cada objetivo antes/después de parchear:

- **Críticos** (si faltan o fallan, el motor no inicia y devuelve código 4): `UnityData.IsInMainThread`, `DirectXmlToObjectNew.CreateFieldSetterForDict` y los getters de `KeyBindingDef` (`KeyDownEvent`, `JustPressed`, `IsDown`).
- **Opcionales** (si faltan, se registra aviso y el juego continúa): parches de logging (`Log.TryOpenLogWindow`, `Messages.Message`, `Log.Error`, `Log.Message`), `ScreenshotTaker.Update`, `Text.TinyFontSupported` y los parches de ocupación de terreno de `ThingGrid`.
- Los perfiles opcionales de arranque/actualización (`StartupMethodProfiler`, `GameUpdateProfiler`) solo se activan con variables de entorno de perfilado y registran `[compat][patch-missing]`/`[compat][patch-failed]` si un objetivo no existe.
- Cada ejecución escribe `data/logs/patches.log` con `patches applied=N missing=N failed=N critical_failures=N` y una línea por parche (`id|requirement|outcome|target|message`). En consola se ve el resumen `[compat] patches ...`.

## 6. Pruebas de regresión

- `OptimizerGLLauncher --selftest` cubre: catálogo de huellas, validación con manifiesto sintético correcto, rechazo de huella no catalogada, huella distinta, schema incorrecto, manifiesto faltante, versión no soportada y aislamiento de namespace de caché.
- Matriz manual/automatizada con copias sintéticas o temporales:
  - `Version.txt` alterado, DLL/`Data/Core`/`Assets.zip` faltantes;
  - manifiesto faltante, JSON corrupto, schema/extractor viejo, huella distinta, DLC distintos, assets con conteos alterados;
  - caché vacía, corrupta o de otro namespace;
  - parche crítico faltante y parche opcional faltante;
  - ejecución offline y con la copia real `1.7.5041 rev1065 + 5 DLC`.
- En todas las pruebas de fallo se verifica que no se creen ni modifiquen Prefs/saves del usuario.
