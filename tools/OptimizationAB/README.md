# A/B de optimizaciones

Compara cada optimización contra el baseline con **todas apagadas**:

- corre `Phase6.RegressionTests` inline y async y `OptimizerGLLauncher --selftest` con el entorno del perfil;
- carga un guardado automáticamente (`Saves/autostart.rws`) en una raíz de datos aislada, con pausa al cargar;
- mide FPS, ms, GPU ms, draws, flush y fases desde el TSV de rendimiento;
- captura una screenshot PNG al final y calcula el diff de píxeles contra el baseline;
- revisa `runtime.log` buscando errores nuevos o fatales.

## Uso

```bash
scripts/optimizations-ab.sh --variants baseline --tests-only
scripts/optimizations-ab.sh --variants baseline,renderThread --seconds 24
scripts/optimizations-ab.sh --variants all --seconds 24
```

Los resultados quedan en `artifacts/opt-ab/<fecha>/`:

- `report.md` / `report.json` / `report.tsv`
- `cases/<perfil>/phase6-inline.log`, `phase6-async.log`, `selftest.log`
- `cases/<perfil>/logs/runtime.log` y `performance-*.tsv`
- `cases/<perfil>/screenshot.png`, `diff.png`, `diff_8x.png` y `comparison.png`

## Pruebas del harness

```bash
python3 -m unittest discover -s tools/OptimizationAB -p 'test_*.py' -v
```

Notas:

- Antes de ejecutar los perfiles compila host, Phase6, extractor y launcher; usá `--no-build` solo si ya compilaste explícitamente.
- El juego se ejecuta en ventana `1280x720` sobre `DISPLAY` (o `--display`), con `-noCompressAtlases` cuando el perfil apaga la compresión de atlas.
- La captura usa `--stop-after-play <segundos>` y `--screenshot <ruta>` del host, que espera a que el mapa esté cargado y en pausa.
- El valor predeterminado de `--seconds` es 24. El harness descarta la primera muestra estable y exige al menos `--min-samples` muestras (3 por defecto) para aceptar las métricas; calcula mediana e IQR de FPS, frame y GPU.
- Una captura PNG faltante, un log ausente o muestras insuficientes invalidan `game_ok` y `visual_ok`; no se marca una corrida como válida por omitir la comparación visual.
- La comparación visual es orientativa: hay animaciones de UI/agua/motas que generan ~0.5-1% de píxeles distintos entre dos corridas iguales. El umbral por defecto es 2% de píxeles con diferencia >8 y media <1.5; además se guarda `diff.png` para inspección.
- `plantBatching` activa también `mapShaderSpecialization` en el harness mientras exista esa dependencia heredada.
- `--tests-only` omite el juego y solo corre Phase6/selftest.
