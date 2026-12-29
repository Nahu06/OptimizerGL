# M0 ReferenceRenderer y M16 OracleHarness v2

## Estado

Este documento es el contrato de integración para la reescritura desde cero. **M0 todavía no está activo** y no se declara paridad visual. La base A/B existente fue endurecida estáticamente; la ejecución gráfica queda pendiente hasta disponer de un DISPLAY con GLX funcional.

Base: RimWorld 1.7.5041 rev1065, commit `6e4ecff`, rama `rewrite-opts-from-zero`.

## M0 — ReferenceRenderer

### Invariantes

- `RIMWORLD_OPENGL_REFERENCE=1` selecciona un renderer inline independiente.
- El modo referencia no reutiliza `GlGraphics` como implementación del oráculo: reutilizarlo heredaría flags, defaults, bakes, batching y cache optimizados.
- El selector de referencia tiene precedencia sobre `RIMWORLD_OPENGL_RENDER_THREAD`; headless permanece separado.
- El orden de dibujo es `(CameraPass, RenderQueue, Sequence)`, sin culling, batching, bake, specialization ni state-skips agresivos.
- Cada textura y estado se aplica explícitamente según `ShaderDefRegistry`; no se reutilizan cachés de binding como verdad visual.
- `GL.GetError() == 0` al final de cada flush en modo oracle; cualquier error detiene la validación.
- `--verify-mesh-versions` puede comprobar todos los arrays, incluidos `Vertices`, sin activar ese costo en juego normal.

### Archivos propuestos

```text
src/RimWorld.Engine/Rendering/ReferenceRenderer.cs
src/RimWorld.Engine/Rendering/ReferenceRenderer.Meshes.cs
src/RimWorld.Engine/Rendering/ReferenceRenderer.Ui.cs
src/RimWorld.Host/ReferenceMode.cs
```

`GlGraphics.cs` y `Program.cs` ya superan 2000 líneas; no se agrandan con el renderer. Los proyectos SDK incluyen los `.cs` nuevos automáticamente.

### Integración necesaria

1. `ReferenceMode` lee el flag y expone una factoría y un adaptador de metadatos.
2. `Program.Run` selecciona referencia antes de la rama `RenderThreadDisabled`, conservando intactas las ramas headless, inline y recording existentes.
3. Se añade un contrato pequeño de captura y metadatos para el renderer independiente; `IGraphics` actual no declara `CaptureScreenshot`.
4. La captura y las métricas deben quedar atómicamente relacionadas con un `Present` o con un barrier explícito. El flujo actual captura el back buffer antes de `Present`.
5. El harness debe quitar `RIMWORLD_OPENGL_REFERENCE` del entorno heredado en perfiles optimizados y fijarlo explícitamente en cada lado.

## M16 — OracleHarness v2

### Escenas

| Escena | Contenido | Disponibilidad inicial |
|---|---|---|
| S1 | Colonia base, pausa, `ortho=60` | `Recién llegados1.rws` |
| S2 | Zoom `ortho=12`, terreno, muros, UI y peones | mismo save con cámara/zoom |
| S3 | Noche con lámparas y HDR | requiere save o escenario específico |
| S4 | Interior/exterior, techos, niebla y sombras | mismo save con cámara/zoom |
| S5 | Bosque, otoño y viento | requiere save o escenario específico |
| S6 | Agua y contaminación | requiere save o escenario específico |
| S7 | Planeta, cielo, nubes y mundo | requiere save o escenario específico |

No se inventan escenas S3/S5/S6/S7 con el save base: se marcan `NO_CUBIERTO` hasta tener una configuración verificable.

### Verificación

- Warm-up descartado y mediana/IQR de al menos 3–5 intervalos estables.
- Calibración automática `M0 vs M0` para piso de ruido.
- Tres frames consecutivos y paneo ida/vuelta para detectar flicker.
- `mean_abs_diff`, `changed_pct_gt2`, `changed_pct_gt8`, `max_channel_diff`, PSNR, SSIM, ROI mapa/UI y `diff_8x.png`.
- Panel `M0 | M_k | diff8x` y reporte JSON/Markdown/TSV.
- Aserción de activación real: una optimización sin evidencia de ejecución se reporta `INACTIVO`, nunca `OK`.
- `GL.GetError() == 0`, tests Phase6 inline/async y launcher selftest en verde.
- Aceptación P0/P1; P2 solo con revisión explícita del usuario.

### Implementado en la base A/B actual

- Build automático de host, Phase6, extractor y launcher salvo `--no-build`.
- Dependencia `plantBatching -> mapShaderSpecialization`.
- Descarte de warm-up, mediana e IQR de FPS/frame/GPU.
- Fallo si faltan log, screenshot o muestras mínimas.
- `changed_pct_gt2`, PSNR, SSIM opcional, `diff_8x.png` y `comparison.png`.
- Propagación de errores de captura PNG y normalización de `BakeTiles`.

### Pendiente para M16 completo

- Nuevas escenas y argumentos deterministas de cámara/zoom.
- Capturas temporales y paneo anti-flicker.
- Calibración baseline-vs-baseline.
- Telemetría de activación por módulo y gate `GL.GetError()`.
- ROI mapa/UI, serialización de PSNR/SSIM en todos los reportes y verificación de versiones de mallas.
- Migración del harness endurecido a `tools/OracleHarness/` cuando M0 exista, para comparar contra el oráculo y no contra un baseline heredado.

## Regla de avance

Un módulo solo avanza con tests estáticos en verde y, cuando exista GLX, comparación contra M0 en las escenas relevantes. Mientras GLX esté bloqueado, se permite trabajo de diseño, compilación y tests no gráficos, pero no se declara paridad visual ni se activa una optimización por defecto.
