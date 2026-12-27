# Matriz A/B OpenGL

La matriz compara el proyecto actual con `OptimizerGL-next` usando **la misma copia de RimWorld, los mismos assets y la misma configuración estricta de huella**. No usa Vulkan y no toma el motor antiguo de `Rimworld OpenGL 1.7` como baseline.

## Ejecución

```bash
./scripts/ab-matrix.sh \
  --reference-root "/home/nahuel/Escritorio/OptimizerGL-next" \
  --game-dir "/home/nahuel/Escritorio/RimWorld Vulkan" \
  --assets-dir "/home/nahuel/Escritorio/OptimizerGL-next/data/rev1065/assets"
```

Los valores de referencia, juego y assets son los valores por defecto de este entorno; también se pueden definir con `OPTIMIZERGL_REFERENCE_ROOT`, `OPTIMIZERGL_GAME_DIR` y `OPTIMIZERGL_ASSETS_DIR`. Los binarios deben estar compilados en Release en ambos árboles. El runner no recompila ni modifica el proyecto de referencia.

Para ver los casos disponibles:

```bash
./scripts/ab-matrix.sh --list-cases
```

Para ejecutar solamente una parte:

```bash
./scripts/ab-matrix.sh --only phase6-inline,host-headless-3,extractor-error
```

## Casos incluidos

| Caso | Qué comprueba | Naturaleza |
|---|---|---|
| `phase6-inline` | GameObjects, GUI/TextFocus, jobs inline, metadatos de shaders, texturas, BC7, DDS y lectura CPU de píxeles | automatizado |
| `phase6-async` | Las mismas regresiones con jobs asíncronos opt-in | automatizado |
| `host-headless-1` / `host-headless-3` | Compatibilidad, startup, ciclo de vida y `missing: 0` | automatizado; no demuestra render |
| `compat-rev1065` | Huella, manifiesto, DLC y assets con la misma configuración en ambos lados | automatizado |
| `compat-rev893-reject` | Rechazo negativo de rev893; no es una baseline ejecutable | automatizado |
| `extractor-verify` | Verificación real del manifiesto y de los assets | automatizado |
| `extractor-error` | Error `[extract][error]` y código nonzero sin crear el destino | automatizado |
| `opengl-gltest` | Contexto OpenGL y dibujo real | **opt-in con `--include-visual`; requiere revisión visual** |
| `opengl-startup` | Startup OpenGL con timeout controlado | **opt-in con `--include-visual`; requiere revisión visual** |
| `mods-isolated` | Mods copiados a runtimes aislados | **opt-in con `--include-mods --mods-dir <carpeta>`** |

Los casos headless usan `-noCompressAtlases` para evitar que la compresión BC7 de atlas demore el diagnóstico. Eso no desactiva las pruebas unitarias BC7 y no constituye una medición de rendimiento ni una validación de render.

## Aislamiento y continuación ante fallos

Cada caso y cada lado tiene su propio directorio bajo `artifacts/ab/<execution>/cases/<caso>/`:

```text
data/       datos y cachés del runtime
logs/       logs del host y Harmony
home/       HOME aislado
tmp/        TMPDIR aislado
stdout.log  salida estándar
stderr.log  salida de error
```

El runner guarda además el comando, el código de salida, la duración y un resultado por lado. Un fallo, un timeout o un binario faltante no detienen los casos siguientes. `LD_LIBRARY_PATH` se vacía para no heredar la configuración interna de Vibe. Los mods opcionales se copian desde la carpeta explícita `--mods-dir`; nunca se toma por defecto el `Mods` de la instalación de RimWorld.

## Reportes

Al terminar se generan los tres archivos en la carpeta de ejecución:

- `report.json`: resultados completos, comandos, logs y resumen.
- `report.md`: tabla legible y detalle por lado.
- `report.tsv`: tabla para hojas de cálculo.

Estados por lado:

| Estado | Significado |
|---|---|
| `pass` | El criterio automatizado del caso se cumplió |
| `fail` | El proceso falló o no cumplió el criterio |
| `timeout` | Se agotó el timeout y no se clasificó como startup visual controlado |
| `manual` | El proceso OpenGL necesita revisión visual; **no es un pase** |
| `skipped` | No se ejecutó por binario, ruta, display o configuración faltante |

El código de salida del runner es `0` solo si todos los casos seleccionados pasaron, `1` si hubo fallos o timeouts y `2` si quedaron casos manual, skipped o sin validar.

## Límites

- Abrir una ventana o terminar con código `0` no demuestra que el render sea correcto. Los casos visuales deben revisarse con capturas o inspección visual; el pantallazo negro previo sigue siendo un pendiente independiente.
- No se declare paridad visual, compatibilidad total de mods, FPS o adopción GPU a partir de esta matriz.
- Los mods con `WaylithClr` pueden fallar por `FieldAccessException`/`initonly static`; no se implementó un bypass global para ocultarlos.
- No se ejecutan mods de prueba en las instalaciones originales.

## Validación de esta sesión

- Reporte local: `artifacts/ab/20261227-002518-45685/report.md`. Los 8 casos automatizados pasaron en ambos lados (16/16 resultados `pass`).
- Se probó además la continuación del runner con fallos forzados y con timeouts; ambos casos siguientes se ejecutaron y el reporte quedó generado.
- La extracción completa rev1065 terminó con `rc=0`, `--verify` con `rc=0`, 15.199 entradas ZIP, 3.469 texturas Unity y 3 extras de bundles. Los contadores por fase fueron monótonos y el manifiesto coincide con la referencia local.
- No se ejecutaron los casos `opengl-gltest` ni `opengl-startup`: el pantallazo negro previo sigue pendiente y una ventana abierta no se cuenta como validación visual.
