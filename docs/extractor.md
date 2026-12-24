# Extractor local de assets (fase 2)

**Estado:** fase 2 completada e integrada en este repositorio (`tools/AssetExtractor`). El extractor se ejecuta localmente, lee la copia legítima de RimWorld del usuario y genera `assets/` + `assets/manifest.json`. No descarga nada ni escribe en la carpeta del juego.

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

## 2. Validación de la copia

Antes de extraer se verifica:

- `Version.txt` = `1.7.5028 rev893` (versión soportada). Otra versión aborta con código 2 y mensaje claro.
- `Assembly-CSharp.dll` (raíz o `RimWorld*_Data/Managed`).
- `Data/Core`.
- `Assets.zip` de Core.
- DLC oficiales detectados por `Data/<DLC>/Assets.zip`: `Royalty`, `Ideology`, `Biotech`, `Anomaly`, `Odyssey`. Los ausentes se listan en `missingDlc` y se toleran sin abortar.
- Opcional: `RimWorld*_Data/resources.assets` + `resources.assets.resS` para los overlays Core y extras; si faltan se avisa y se continúa solo con lo extraído de los ZIP.
- Bundles `Data/<DLC>/AssetBundles/resources_<dlc>` para 3 texturas extra de DLC; si faltan se avisa.

La huella `gameFingerprint` es SHA-256 de: esquema del extractor + `Version.txt` + SHA-256 de `Assembly-CSharp.dll`, `Assets.zip` de Core, `Assets.zip` de cada DLC encontrado y `resources.assets` (si existe). Desde la fase 4 la función vive en `src/OptimizerGL.Compat/GameFingerprint.cs` y la comparten extractor, launcher y motor; ver [`compatibilidad.md`](compatibilidad.md).

## 3. Qué extrae

### Sonidos, textos y fuentes

- Core `Assets.zip`: `Resources/Sounds/**/*.ogg` → `sounds/`; `Resources/Text/**` → `texts/`; `Resources/Backstories/**` → `texts/Backstories/**`; `Resources/Fonts/**` → `fonts/`.
- DLC `Data/<DLC>/Assets.zip`: `Sounds/**/*.ogg` → `sounds-dlc/<DLC>/`.
- Se copia la fuente abierta incluida en el repo `resources/fonts/LiberationSans.ttf` (SIL OFL 1.1) a `fonts/LiberationSans.ttf`. El motor mapea `Arial_small` a `LiberationSans` y resuelve `Calibri_tiny.TTF` por extensión; no se crean alias propietarios.
- Los ZIP usan compresión Store, Deflate o Zstd (método 93) y se leen con lector propio + `ZstdSharp.Port` (MIT).

### Texturas

Para cada entrada `.dds` / `.dds.split` de Core (`Resources/Textures/...`) y DLC (`Textures/...`):

1. Se guarda el DDS original en `dds-originals/<ruta-relativa>` conservando la ruta de la textura (por ejemplo `dds-originals/Things/Plant/TreePine/TreePineA.psd.dds.split`); no hay colisiones entre texturas de distintas carpetas o DLC con el mismo nombre base.
2. Se reconstruye el payload Waylith con `DdsJoin` (`BC7`/`BC4`) y se decodifica el mip 0 con `BCnEncoder.Net` (MIT); también se soportan DDS RGBA8 DXGI 28. BC4 se replica a `R,G,B,1`.
3. Se codifica PNG en `textures/<ruta>` con las reglas de nombre: `.psd` → `.png`, `.png` se conserva, `.jpg` → `.jpg.png`, resto agrega `.png`.

### Overlays Core desde `resources.assets`

- Se parsea el `SerializedFile` v22 de `resources.assets` y sus objetos `Texture2D` (layout de Unity 2022.3), leyendo píxeles de `resources.assets.resS` o inline.
- Formatos soportados: DXT1/BC1 (10), DXT5/BC3 (12), RGBA32 (4), RGB24 (3), BC7 (25), Alpha8 (1).
- Para nombres duplicados gana la primera textura válida. Se invierte verticalmente como hacía la exportación limpia de Unity usada en el build original.
- Si existe un PNG extraído con basename exacto `<nombre>.png`, se sobrescribe con la versión de Unity (3323 nombres en 1.7.5028).
- Se agregan 7 texturas Core que no están en `Assets.zip`, con destinos conocidos de 1.7.5028:
  - `UI/Widgets/ArrowRight.png`
  - `Terrain/Surfaces/SoftSand.png`
  - `Things/Mote/Cloudy_C.png`
  - `Things/Mote/FoodBitMeat.png`
  - `Things/Mote/PsycastSkipFlash.png`
  - `Things/Mote/SpeechSymbols/SparkSlaveRebellion.png`
  - `UI/Overlays/SelectionBracketGUI.png`

### Extras desde bundles UnityFS

- Se parsean los bundles `Data/Odyssey/AssetBundles/resources_odyssey` y `Data/Anomaly/AssetBundles/resources_anomaly` (UnityFS, bloques LZ4/LZ4HC con descompresor LZ4 propio, `SerializedFile` con type trees embebidos).
- Se extraen 3 texturas que no están en los ZIP:
  - `Terrain/Misc/BridgeSpaceProps_Right.png` (Odyssey)
  - `Terrain/Misc/HeavyBridgeSpaceProps_Right.png` (Odyssey)
  - `Things/Mote/TwistingMonolithLights.png` (Anomaly)

## 4. Salida esperada (RimWorld 1.7.5028 rev893 + 5 DLC)

| Carpeta | Archivos | Tamaño aprox. |
|---|---:|---:|
| `textures/` | 8727 | 321 MB |
| `dds-originals/` | 8717 | 857 MB |
| `sounds/` | 2437 | 143 MB |
| `sounds-dlc/` | 3733 | 227 MB |
| `texts/` | 10 | 2,8 MB |
| `fonts/` | 4 | 3,5 MB |

`assets/.texture-meta.tsv` no lo genera el extractor: lo crea el motor en el primer arranque (índice de cabeceras DDS/PNG con rutas relativas). Por eso el primer arranque tras extraer puede tardar más (índice + cachés de shaders/atlas); los siguientes reutilizan las cachés.

## 5. Manifiesto

`assets/manifest.json`:

```json
{
  "schema": 1,
  "engineVersion": "0.3.2",
  "extractorVersion": "2",
  "gameVersion": "1.7.5028 rev893",
  "gameFingerprint": "sha256:...",
  "sourceGameDir": "/ruta/elegida/por/el/usuario",
  "extractedAt": "2026-12-23T22:20:24Z",
  "dlc": ["Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey"],
  "missingDlc": [],
  "assets": {
    "textures": { "count": 8727, "bytes": 320998730 },
    "ddsOriginals": { "count": 8717, "bytes": 857427209 },
    "sounds": { "count": 2437, "bytes": 143310089 },
    "soundsDlc": { "count": 3733, "bytes": 227095834 },
    "texts": { "count": 10, "bytes": 2771482 },
    "fonts": { "count": 4, "bytes": 3514156 }
  }
}
```

`sourceGameDir` es local; sanitizalo antes de compartir el manifiesto. El archivo se escribe de forma atómica (`manifest.json.tmp` → `manifest.json`) al finalizar; si la extracción falla no queda un manifiesto válido.

## 6. Idempotencia y verificación

- Si `manifest.json` existe, coincide `schema`/`extractorVersion`/`gameVersion`/`gameFingerprint` y los conteos/tamaños por carpeta coinciden, el extractor termina con «assets al día» sin re-extraer (~2 s en la copia probada).
- `--force` borra las carpetas generadas (`textures`, `dds-originals`, `sounds`, `sounds-dlc`, `texts`, `fonts`), `.texture-meta.tsv` y el manifiesto, y vuelve a extraer.
- `--verify` no escribe nada: devuelve 0 si manifiesto y assets coinciden; 1 si falta o no coincide.
- Si cambia la copia del juego (huella distinta), la versión no coincide o faltan archivos, se re-extrae automáticamente (salvo `--verify`).

## 7. Seguridad y privacidad

- La carpeta del juego se abre en solo lectura; el extractor solo escribe en `assets/`.
- Se rechazan rutas ZIP con `..`, absolutas o con unidad (`C:`) antes de escribir.
- Sin red, sin telemetría, sin ejecución de código del juego ni de assets.
- Los errores de lectura/decodificación se informan por consola con `[extract][warn]` y no dejan el manifiesto como válido si la extracción no terminó.

## 8. Rendimiento y límites conocidos

- Extracción completa probada (los 5 DLC, disco local): ~3 min 6 s desde el árbol de desarrollo y ~3 min 8,5 s desde el repo público con `scripts/extract-assets.sh`; la mayor parte es decodificación BC7/BC4 + codificación PNG secuencial.
- Integración pública validada: `scripts/build.sh` compila host + extractor (0 errores); `scripts/extract-assets.sh --help` OK; extracción completa pública con 0 fallos/avisos y manifiesto idéntico al de desarrollo (salvo `extractedAt`); `--verify` OK.
- Los PNG reconstruidos pueden diferir en ±1/255 en algunos canales respecto de un build previo por redondeo del decodificador BC; los archivos, nombres y tamaños coinciden y no hay diferencias visibles.
- Cada DDS de `dds-originals/` conserva su ruta relativa y el motor lo resuelve por ruta completa (nunca solo por nombre base); si una textura no tiene DDS o sus dimensiones no coinciden, se usa el PNG correspondiente.
- Soporte fijado a **RimWorld 1.7.5028 rev893**; no extrae mods de la comunidad ni assets de versiones no verificadas.
- El código del extractor es C# multiplataforma; el empaquetado actual usa `SkiaSharp.NativeAssets.Linux.NoDependencies` (Linux inicial). Para Windows/macOS habrá que agregar los nativos de SkiaSharp correspondientes en la fase 5.
- Los 7 extras Core y 3 extras de bundle son mapeos conocidos de esta versión; si un DLC no está instalado, sus extras no se generan y se listan como faltantes.
