# Extractor local de assets (fase 2)

**Estado:** extractor integrado en este repositorio (`tools/AssetExtractor`). El perfil soportado actual es `1.7.5041 rev1065`. La extracción completa rev1065 y el manifiesto se revalidaron localmente con los 5 DLC; la validación visual del motor sigue siendo un pendiente independiente. El extractor se ejecuta localmente, lee la copia legítima de RimWorld del usuario y genera `assets/` + `assets/manifest.json`. No descarga nada ni escribe en la carpeta del juego.

> **Nota histórica:** las referencias a `1.7.5028 rev893` en conteos, colisiones y mapeos específicos son de la build anterior y no aplican a rev1065. rev893 ya no está soportada.

## 1. Uso

```bash
# Compilar motor + extractor (necesita la copia para el host)
./scripts/build.sh "/ruta/a/RimWorld"

# Generar assets/ en la raíz del repo (o en la ruta indicada)
./scripts/extract-assets.sh "/ruta/a/RimWorld"

# Opciones útiles
./scripts/extract-assets.sh "/ruta/a/RimWorld" --verify
./scripts/extract-assets.sh "/ruta/a/RimWorld" --force
./scripts/extract-assets.sh "/ruta/a/RimWorld" --assets-dir "/otra/ruta/assets"
```

Opciones del ejecutable `AssetExtractor`:

```text
uso: AssetExtractor <carpeta-de-RimWorld> [opciones]
  --game-dir <ruta>       carpeta de la copia legítima de RimWorld
  --assets-dir <ruta>     carpeta de salida (por defecto ./assets)
  --portable              usa <raíz>/assets
  --portable-root <ruta>  raíz portable (o OPTIMIZERGL_PORTABLE_ROOT)
  --force                 re-extrae aunque el manifiesto esté al día
  --verify                valida manifiesto/assets sin extraer
  --help                  muestra la ayuda
```

Variables: `OPTIMIZERGL_GAME_DIR`, `OPTIMIZERGL_ASSETS_DIR`, `OPTIMIZERGL_PORTABLE_ROOT`, `OPTIMIZERGL_PORTABLE`.

`scripts/extract-assets.sh` define `OPTIMIZERGL_ASSETS_DIR=<raíz>/assets` si no lo pasaste; un `--assets-dir` explícito tiene prioridad.

## 1.1 Progreso y errores para el launcher

El extractor emite eventos estructurados con el prefijo `[extract-progress] ` y un JSON con `phase`, `current`, `total` y `message`. Son contadores de trabajo realizado (archivos, texturas Unity, mappings de bundles y pasos de finalización), no un temporizador ni un porcentaje inventado. El launcher muestra el progreso **por fase** con la barra y el detalle de fase; cuando una fase no tiene total conocido queda indeterminada. Los errores con prefijo `[extract][error] ` se capturan por separado y se muestran en Inicio y en Registro. Una extracción con fallos devuelve código nonzero y no reemplaza los assets existentes.

## 2. Validación de la copia

Antes de extraer se verifica:

- `Version.txt` = `1.7.5041 rev1065` (versión soportada). Otra versión aborta con código 2 y mensaje claro.
- `Assembly-CSharp.dll` (raíz o `RimWorld*_Data/Managed`).
- `Data/Core`.
- `Assets.zip` de Core.
- DLC oficiales detectados por `Data/<DLC>/Assets.zip`: `Royalty`, `Ideology`, `Biotech`, `Anomaly`, `Odyssey`. Los ausentes abortan la extracción con código no cero (la única configuración soportada es con los 5 DLC).
- Obligatorios: `RimWorld*_Data/resources.assets` + `resources.assets.resS` para los overlays Core y extras; si faltan se aborta con código 2.
- Bundles `Data/<DLC>/AssetBundles/resources_<dlc>` para 3 texturas extra de DLC; si faltan se aborta con código 2.

La huella `gameFingerprint` es SHA-256 de: esquema del extractor + `Version.txt` + SHA-256 de `Assembly-CSharp.dll`, `Assets.zip` de Core, `Assets.zip` de cada DLC y `resources.assets` + `resources.assets.resS`. Desde la fase 4 la función vive en `src/OptimizerGL.Compat/GameFingerprint.cs` y la comparten extractor, launcher y motor; ver [`compatibilidad.md`](compatibilidad.md).

## 3. Qué extrae

### Sonidos, textos y fuentes

- Core `Assets.zip`: `Resources/Sounds/**/*.ogg` → `sounds/`; `Resources/Text/**` → `texts/`; `Resources/Backstories/**` → `texts/Backstories/**`; `Resources/Fonts/**` → `fonts/`.
- DLC `Data/<DLC>/Assets.zip`: `Sounds/**/*.ogg` → `sounds-dlc/<DLC>/`.
- Se copia la fuente abierta incluida en el repo `resources/fonts/LiberationSans.ttf` (SIL OFL 1.1) a `fonts/LiberationSans.ttf`. El motor mapea `Arial_small` a `LiberationSans` y resuelve `Calibri_tiny.TTF` por extensión; no se crean alias propietarios.
- Los ZIP usan compresión Store, Deflate o Zstd (método 93) y se leen con lector propio + `ZstdSharp.Port` (MIT).

### Texturas

Para cada entrada `.dds` / `.dds.split` de Core (`Resources/Textures/...`) y DLC (`Textures/...`):

1. Se guarda el DDS original en `dds-originals/<ruta-relativa>` conservando la ruta de la textura (por ejemplo `dds-originals/Things/Plant/TreePine/TreePineA.psd.dds.split`). Si dos archivos de distintos ZIP comparten la misma ruta con contenido distinto, se detecta la colisión: el archivo del ZIP procesado después queda en la ruta canónica y el anterior se conserva en `dds-originals/dlc/<Archivo>/<ruta>` y `textures/dlc/<Archivo>/<ruta>`; el detalle queda en `manifest.collisions`. El conteo de colisiones debe verificarse para cada build; no se reutiliza un valor fijo de una versión anterior.
2. Se reconstruye el payload Waylith con `DdsJoin` (`BC7`/`BC4`) y se decodifica el mip 0 con `BCnEncoder.Net` (MIT); también se soportan DDS RGBA8 DXGI 28. BC4 se replica a `R,G,B,1`.
3. Se codifica PNG en `textures/<ruta>` con las reglas de nombre: `.psd` → `.png`, `.png` se conserva, `.jpg` → `.jpg.png`, resto agrega `.png`.

### Overlays Core desde `resources.assets`

- Se parsea el `SerializedFile` v22 de `resources.assets` y sus objetos `Texture2D` (layout de Unity 2022.3), leyendo píxeles de `resources.assets.resS` o inline.
- Formatos soportados: DXT1/BC1 (10), DXT5/BC3 (12), RGBA32 (4), RGB24 (3), BC7 (25), Alpha8 (1).
- Para nombres duplicados gana la primera textura válida. Se invierte verticalmente como hacía la exportación limpia de Unity usada en el build original.
- Si existe un PNG extraído con basename exacto `<nombre>.png`, se sobrescribe con la versión de Unity; la cantidad de nombres debe verificarse para rev1065.
- Los extras Core que no están en `Assets.zip` se validan para rev1065 al extraer; no se reutilizan mapeos de una build anterior sin comprobar su existencia.

### Extras desde bundles UnityFS

- Se parsean los bundles `Data/Odyssey/AssetBundles/resources_odyssey` y `Data/Anomaly/AssetBundles/resources_anomaly` (UnityFS, bloques LZ4/LZ4HC con descompresor LZ4 propio, `SerializedFile` con type trees embebidos).
- Se extraen 3 texturas que no están en los ZIP:
  - `Terrain/Misc/BridgeSpaceProps_Right.png` (Odyssey)
  - `Terrain/Misc/HeavyBridgeSpaceProps_Right.png` (Odyssey)
  - `Things/Mote/TwistingMonolithLights.png` (Anomaly)

## 4. Salida esperada (RimWorld 1.7.5041 rev1065 + 5 DLC; validada localmente)

| Carpeta | Archivos | Tamaño aprox. |
|---|---:|---:|
| `textures/` | 8732 | 321 MB |
| `dds-originals/` | 8722 | 816 MB |
| `sounds/` | 2437 | 143 MB |
| `sounds-dlc/` | 3733 | 227 MB |
| `texts/` | 10 | 2,8 MB |
| `fonts/` | 4 | 3,5 MB |

`assets/.texture-meta.tsv` no lo genera el extractor: lo crea el motor en el primer arranque (índice de cabeceras DDS/PNG con rutas relativas). Por eso el primer arranque tras extraer puede tardar más (índice + cachés de shaders/atlas); los siguientes reutilizan las cachés.

## 5. Manifiesto

`assets/manifest.json`:

```json
{
  "schema": 2,
  "engineVersion": "0.4.0",
  "extractorVersion": "3",
  "gameVersion": "1.7.5041 rev1065",
  "gameFingerprint": "sha256:57af756efd13916a0c9fb9a90e7af39e3613f43717ea5af73ba20e65880588ba",
  "sourceGameDir": "/ruta/elegida/por/el/usuario",
  "extractedAt": "<fecha-de-extracción>",
  "dlc": ["Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey"],
  "missingDlc": [],
  "assets": {
    "textures": { "count": 8732, "bytes": 320950586, "files": { "ruta/relativa.png": "sha256..." } },
    "ddsOriginals": { "count": 8722, "bytes": 815829146, "files": { "ruta/relativa.dds.split": "sha256..." } },
    "sounds": { "count": 2437, "bytes": 143310089 },
    "soundsDlc": { "count": 3733, "bytes": 227095834 },
    "texts": { "count": 10, "bytes": 2771482 },
    "fonts": { "count": 4, "bytes": 3514156 }
  }
}
```

`sourceGameDir` es local; sanitizalo antes de compartir el manifiesto. El archivo se escribe de forma atómica (`manifest.json.tmp` → `manifest.json`) al finalizar; si la extracción falla no queda un manifiesto válido.

## 6. Idempotencia y verificación

- Si `manifest.json` existe, coincide `schema`/`extractorVersion`/`gameVersion`/`gameFingerprint` y los conteos/tamaños y hashes SHA-256 por archivo coinciden, el extractor termina con «assets al día» sin re-extraer.
- La extracción es transaccional: se escribe en `assets.staging-<guid>` y al final se hace swap atómico con `assets` (respaldo temporal + borrado). Si falla cualquier paso no se reemplazan los assets existentes ni quedan restos de staging.
- `--force` fuerza una extracción nueva en staging y swap atómico.
- `--verify` no escribe nada: devuelve 0 si manifiesto y assets (incluidos hashes por archivo) coinciden; 1 si falta o no coincide.
- Si cambia la copia del juego (huella distinta), la versión no coincide o faltan/modifican archivos, se re-extrae automáticamente (salvo `--verify`).
- La extracción devuelve código no cero si falla cualquier textura, overlay, bundle o si falta cualquier asset/DLC/bundle requerido; no deja un manifiesto válido en ese caso.

## 7. Seguridad y privacidad

- La carpeta del juego se abre en solo lectura; el extractor solo escribe en la carpeta de staging y en `assets/`.
- Se rechazan rutas ZIP con `..`, absolutas, con unidad (`C:`) o con NUL al abrir el ZIP; se verifica el CRC32 de cada entrada leída.
- El destino de assets no puede ser la raíz del sistema, la carpeta personal, el cwd, la carpeta del juego ni la raíz portable (ni contenerlas).
- Sin red, sin telemetría, sin ejecución de código del juego ni de assets.
- Los errores de lectura/decodificación/CRC se informan por consola con `[extract][warn]`/`[extract][error]` y hacen que la extracción devuelva código no cero sin reemplazar assets existentes.

## 8. Rendimiento y límites conocidos

- Extracción completa probada (los 5 DLC, disco local): ~3 min 6 s desde el árbol de desarrollo y ~3 min 8,5 s desde el repo público con `scripts/extract-assets.sh`; la mayor parte es decodificación BC7/BC4 + codificación PNG secuencial.
- Integración pública validada: `scripts/build.sh` compila host + extractor (0 errores); `scripts/extract-assets.sh --help` OK; extracción completa pública con 0 fallos/avisos y manifiesto idéntico al de desarrollo (salvo `extractedAt`); `--verify` OK.
- Los PNG reconstruidos pueden diferir en ±1/255 en algunos canales respecto de un build previo por redondeo del decodificador BC; los archivos, nombres y tamaños coinciden y no hay diferencias visibles.
- Cada DDS de `dds-originals/` conserva su ruta relativa y el motor lo resuelve por ruta completa (nunca solo por nombre base); si una textura no tiene DDS o sus dimensiones no coinciden, se usa el PNG correspondiente.
- Soporte fijado a **RimWorld 1.7.5041 rev1065**; no extrae mods de la comunidad ni assets de versiones no verificadas. La extracción completa de rev1065 se validó con 15.199 entradas ZIP, 3.469 texturas Unity y 3 extras de bundles, sin errores; el manifiesto coincide con la referencia local. Esto no valida el render del motor.
- El código del extractor es C# multiplataforma; el empaquetado actual usa `SkiaSharp.NativeAssets.Linux.NoDependencies` (Linux inicial). Para Windows/macOS habrá que agregar los nativos de SkiaSharp correspondientes en la fase 5.
- Los 7 extras Core y 3 extras de bundle son mapeos conocidos de esta versión; si un DLC no está instalado, sus extras no se generan y se listan como faltantes.
