# CLI, rutas y compilación portable (fase 1)

**Estado:** fase 1 completada e integrada en este repositorio. El código del motor/host/shims/tools está en `src/`, `shims/` y `tools/`, y los scripts públicos están en `scripts/build.sh` y `scripts/run.sh`.

## 1. Ejecutable

El host se compila con nombre de ensamblado/ejecutable **OptimizerGL**:

- `engine/OptimizerGL` (apphost de .NET en el paquete portable)
- `engine/OptimizerGL.dll` (invocable con `dotnet OptimizerGL.dll`)

Los ensamblados internos `RimWorld.Engine` y los namespaces actuales se mantienen por ahora para no romper los shims; el nombre visible del producto y del ejecutable es OptimizerGL.

## 2. Opciones de línea de comandos

```text
uso: OptimizerGL [<gameDir>] [opciones]
  --game-dir <ruta>       carpeta de la copia legítima de RimWorld
  --assets-dir <ruta>     carpeta con textures/, texts/, sounds/, fonts/ y dds-originals/
  --data-dir <ruta>       carpeta de datos (Config/Prefs.xml, Saves/, logs, cachés)
  --logs-dir <ruta>       carpeta de logs y diagnósticos
  --portable              usa <raíz>/assets y <raíz>/data junto al motor
  --portable-root <ruta>  fija la raíz portable (por defecto se detecta desde engine/)
  --frames <N>            cantidad de frames a ejecutar
  --headless              modo sin ventana OpenGL
  --compat-check          valida versión, manifiesto y huella sin iniciar el juego
  --textures <ruta>       override legado de la carpeta de texturas
  --dump <tipo...>        volcado de metadatos de un tipo del juego
  --difftest              prueba interna de parseo XML
  --gltest                prueba interna de OpenGL
  --help                  muestra esta ayuda
```

Detalles:

- `<gameDir>` posicional se mantiene por compatibilidad con el harness de desarrollo.
- `--game-dir`, `--assets-dir`, `--data-dir`, `--logs-dir`, `--portable-root` y `--frames` aceptan tanto `--flag valor` como `--flag=valor`.
- Si no se pasa `--frames`, el host usa `1200` (límite de pruebas); el launcher siempre pasa `--frames 2147483647` para que el juego no se cierre por ese límite.
- Precedencia para rutas: opción CLI > variable de entorno > modo portable > valor por defecto de desarrollo.

## 3. Variables de entorno de rutas

- `OPTIMIZERGL_GAME_DIR`
- `OPTIMIZERGL_ASSETS_DIR`
- `OPTIMIZERGL_DATA_DIR`
- `OPTIMIZERGL_LOGS_DIR`
- `OPTIMIZERGL_PORTABLE_ROOT`
- `OPTIMIZERGL_PORTABLE` (`1`, `on`, `true`, `yes`)

Las variables históricas `RIMWORLD_OPENGL_*` para opciones de render/perfilado siguen funcionando y no se usan para rutas.

## 4. Modo portable (`--portable`)

### Detección de la raíz

Si no se pasa `--portable-root` ni `OPTIMIZERGL_PORTABLE_ROOT`:

1. Si el ejecutable está en una carpeta llamada `engine/`, la raíz portable es la carpeta padre.
2. Si está en una subcarpeta dentro de `engine/` (por ejemplo `engine/bin/...`), se busca el ancestro `engine/` y se toma su padre.
3. Si no se detecta `engine/`, la raíz es la carpeta del ejecutable.

### Resolución de rutas

| Dato | Ruta por defecto en modo portable |
|---|---|
| Assets | `<raíz>/assets` |
| Texturas | `<assets>/textures` |
| Textos | `<assets>/texts` |
| Sonidos | `<assets>/sounds` |
| Sonidos DLC | `<assets>/sounds-dlc` |
| Fuentes | `<assets>/fonts` |
| DDS originales | `<assets>/dds-originals` |
| Datos (`PersistentDataPath`) | `<raíz>/data` |
| Prefs/Config del juego | `<data>/Config/Prefs.xml` |
| Saves | `<data>/Saves/` |
| Logs | `<data>/logs/` |
| Cachés | `<data>/cache/<namespace>/glcache`, `<data>/cache/<namespace>/atlascache` |
| Temporales | `<data>/temp/` |

El motor crea `data/`, `data/logs/`, `data/cache/` y `data/temp/` si no existen. No crea ni modifica la carpeta del juego.

### Layout portable esperado

```text
<raíz>/
├── engine/       binarios de OptimizerGL (apphost, DLLs propias, dependencias, runtimes/)
├── assets/       generado localmente desde la copia del usuario (nunca versionado)
└── data/         Config/, Saves/, logs/, cache/, temp/ (nunca versionado)
```

`assets/.texture-meta.tsv` guarda rutas relativas a `assets/`. Las claves de caché de atlas usan la ruta relativa + stamp del archivo, por lo que mover la carpeta completa no invalida las cachés.

## 5. Modo legacy (sin `--portable`)

Para no romper el harness de desarrollo ni las Prefs/saves existentes:

- Assets por defecto: `<directorio actual>/build` (o `<dir del ejecutable>` si allí existe `textures/`).
- Datos por defecto: `~/.config/unity3d/Ludeon Studios/RimWorld OpenGL 1.7`.
- Logs/diagnósticos por defecto: `<directorio actual>/artifacts`.
- Cachés: bajo `<datos>/cache/` (las cachés viejas en `<datos>/glcache` y `<datos>/atlascache` no se borran, simplemente se regeneran en la nueva ubicación).

El lanzador público deberá usar modo portable o rutas explícitas; el modo legacy es solo compatibilidad de desarrollo.

## 6. Compilación sin `libs/` versionada

El proyecto de desarrollo usaba `libs/Brutal.Core.Logging.dll` copiada de la copia del juego. Ahora:

- `Directory.Build.props` define:
  - `RimWorldGameDir` (también acepta `GameDir`);
  - `BrutalCoreLoggingDll`, que por defecto es `$(RimWorldGameDir)/Brutal.Core.Logging.dll` si hay carpeta de juego, o `libs/Brutal.Core.Logging.dll` como fallback local.
- `shims/Waylith/Waylith.csproj` referencia `BrutalCoreLoggingDll` con `<Private>false</Private>`, por lo que la DLL del juego **no se copia al output**.
- En tiempo de ejecución, `Brutal.Core.Logging.dll` se carga desde la carpeta `Managed` de la copia del usuario (o desde la raíz del juego si `Assembly-CSharp.dll` está allí).

Ejemplos:

```bash
# Compilar usando la copia del usuario mediante el script público
./scripts/build.sh "/ruta/a/RimWorld"

# Equivalente con dotnet directo
dotnet build src/RimWorld.Host/RimWorld.Host.csproj -c Release \
  -p:GameDir="/ruta/a/RimWorld"

# O indicar explícitamente la DLL de referencia
dotnet build src/RimWorld.Host/RimWorld.Host.csproj -c Release \
  -p:BrutalCoreLoggingDll="/ruta/a/RimWorld/Brutal.Core.Logging.dll"
```

Si falta `Brutal.Core.Logging.dll` (no se pasó `GameDir`/`BrutalCoreLoggingDll` y no existe `libs/`), MSBuild falla con un mensaje claro antes de compilar.

El repositorio público no incluye `libs/` ni DLLs de Ludeon/Waylith. Ver [`politicas-de-assets-y-propiedad-intelectual.md`](politicas-de-assets-y-propiedad-intelectual.md).

Para generar los assets locales (fase 2) y luego ejecutar en modo portable usando la raíz del repositorio (con `assets/` y `data/` ignorados por Git):

```bash
./scripts/extract-assets.sh "/ruta/a/RimWorld"
./scripts/run.sh --game-dir "/ruta/a/RimWorld"
```

El extractor tiene su propio contrato en [`extractor.md`](extractor.md).

## 7. Logs y errores

- Al arrancar se imprime un bloque `[paths]` con modo, juego, managed, assets, datos, caché, logs y temp.
- Si falta la carpeta de RimWorld: `no existe la carpeta de RimWorld: <ruta>` y salida con código 2 (sin abrir ventana).
- Si falta `Assembly-CSharp.dll`: error indicando la carpeta revisada.
- Si faltan assets o `<assets>/textures`: la validación de compatibilidad devuelve `compat.manifest_missing` o `compat.assets_incomplete` con indicación de usar **Extraer / actualizar assets** o `--assets-dir`/`--portable`.
- Si faltan `dds-originals/`, `texts/`, `sounds/`, `sounds-dlc/` o `fonts/`: se emiten avisos `[paths][warn]` y el motor intenta continuar con lo disponible (siempre que el manifiesto y los conteos de assets sean coherentes).
- Si no se pueden crear las carpetas de datos: error claro y salida con código 2.
- **Compatibilidad (fase 4):** antes de iniciar el juego se valida versión, manifiesto, huella, DLC y conteos de assets. Si falla, se imprime `[compat][error] <código>: <mensaje>`, se registra en `<logs>/compatibility.log` y se sale con código 2 sin tocar Prefs/saves. `--compat-check` hace solo esa validación (0 compatible / 2 incompatible).
- **Parches Harmony:** los críticos faltantes o fallidos se registran en `<logs>/patches.log` y `compatibility.log`, y el motor sale con código 4 antes de crear el juego. Los opcionales faltantes se registran como `[compat][patch-missing]` y el juego continúa.
- El namespace de caché `data/cache/<namespace>/` se imprime como `[compat] cache=...` y se deriva de versión + huella + extractor + motor + schema.
- En modo portable, `runtime.log`, `Player.log`, `compatibility.log`, `patches.log`, `performance-*.tsv`, `missing.tsv` y `gui.log` se escriben en `<data>/logs/`.

## 8. Validación realizada

- Compilación con `libs/` retirada y `-p:GameDir=... -t:Rebuild`: 0 errores; output sin `Brutal.Core.*.dll`.
- **Integración pública**: `./scripts/build.sh "<RimWorld>"` desde la raíz de `OptimizerGL/` compila con 0 errores; sin argumentos muestra uso, y con una carpeta sin `Brutal.Core.Logging.dll` falla con el mensaje claro de MSBuild.
- **Binario compilado desde el repo público** ejecutado en modo portable con `assets/` y `data/` locales: `menu-ready` en ~14,0 s, `[paths] modo=portable`, sin errores; `.texture-meta.tsv` relativo (0 rutas absolutas). El binario de prueba se eliminó junto con `bin/`/`obj/` antes de dejar el repo limpio.
- Modo legacy en caliente: 22 hits / 0 misses de shaders y 10 hits de atlas.
- Modo portable primera ejecución (fase 1): crea `data/cache/{glcache,atlascache}` (desde la fase 4, bajo `data/cache/<namespace>/`) y reescribe `.texture-meta.tsv` con 0 rutas absolutas.
- Carpeta portable movida a otra ruta: 22/0 hits de shaders, 10 hits de atlas, sin errores.
- Carpeta portable movida a ruta con espacios y `ñ`: 22/0 hits de shaders, 10 hits de atlas.
- Carga de partida y planeta desde la carpeta portable con espacios/acentos: `menu-ready`, `play-ready` y `world-ready` alcanzados, con cachés en hit.
- Errores de carpeta de juego/assets faltantes verificados con mensajes claros.
- Prefs y saves del usuario intactos (hashes verificados antes/después).

### Validación de la fase 2 (extractor)

- `./scripts/build.sh "<RimWorld>"` compila host + `AssetExtractor` con 0 errores (incluye paquetes `BCnEncoder.Net`, `ZstdSharp.Port` y fuente embebida `LiberationSans.ttf`).
- `./scripts/extract-assets.sh "<RimWorld>"` extracción completa en el árbol de desarrollo: 8727 PNG, 8717 DDS, 2437 sonidos Core, 3733 sonidos DLC, 10 textos y 4 fuentes; 0 fallos, 0 avisos; manifiesto `schema` 1 verificado.
- `--verify` sobre los assets generados: OK; `--force` regenera; ejecución sin `--force`: «assets al día» en ~2 s.
- Versión falsa en `Version.txt`: rechazo con código 2 y mensaje claro.
- Motor con los assets del extractor: menú OK (57,3 s de primera vez con índice/cachés fríos; 17,2 s en caliente), carga de `Recién llegados1.rws` + planeta OK (53,6 s total) con 0 `[missing]`/errores y fuentes `Arial_small` → Liberation Sans.
- Detalle completo en [`extractor.md`](extractor.md).

Ver también [`modelo-de-distribucion-portable.md`](modelo-de-distribucion-portable.md), [`versiones-y-actualizaciones.md`](versiones-y-actualizaciones.md), [`compatibilidad.md`](compatibilidad.md) y [`roadmap.md`](roadmap.md).
