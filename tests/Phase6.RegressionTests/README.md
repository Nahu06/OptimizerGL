# Phase6.RegressionTests

Suite de regresión console para el proyecto nuevo. No usa un framework externo: devuelve 0 si todas las comprobaciones pasan y 1 si falla alguna.

Cubre:

- jerarquía de `GameObject`/`Transform`, ciclos, transforms compoundos y `Awake` único;
- `Resources.FindObjectsOfTypeAll`, `RectOffset`, estado GUI y `TextFocus`;
- Jobs inline y, con la variable de entorno correspondiente, async;
- conteos y metadatos de shaders, keywords globales y almacenamiento de matrices;
- metadatos de texturas/aliases y BC7 CPU;
- lectura de píxeles Unity: ida y vuelta bottom-up, orientación, regiones, recorte y mipmaps CPU;
- confirmación de `GpuBaked`: blit `false`, `true` y fallo posterior con fallback CPU;
- overlays DDS contra píxeles, incluidas mismas dimensiones pero contenido diferente.

## Ejecutar

Desde la raíz del proyecto:

```bash
/home/nahuel/.dotnet/dotnet build tests/Phase6.RegressionTests/Phase6.RegressionTests.csproj -c Release --nologo -p:BrutalCoreLoggingDll='/home/nahuel/Escritorio/rimworld vulkan/RimWorld/Brutal.Core.Logging.dll'
/home/nahuel/.dotnet/dotnet tests/Phase6.RegressionTests/bin/Release/net10.0/Phase6.RegressionTests.dll
RIMWORLD_OPENGL_ASYNC_JOBS=on RIMWORLD_OPENGL_JOB_WORKERS=2 /home/nahuel/.dotnet/dotnet tests/Phase6.RegressionTests/bin/Release/net10.0/Phase6.RegressionTests.dll --async
```

Los PNG de `fixtures` se copian al output del test. No se requiere display para esta suite; la validación OpenGL real está documentada en `docs/09-fase-5-render.md` y `docs/12-verificacion-final.md`.

La revalidación final del 2026-12-27 terminó con `ALL PHASE6 CHECKS PASSED` en inline y async; evidencia en `artifacts/phase7/final-phase6-inline.log` y `artifacts/phase7/final-phase6-async.log`.

## Límites

Esta suite no reemplaza A/B visual, medición de FPS, validación de shaders GLSL originales, adopción GPU ni pruebas de mods. Es una regresión de los comportamientos implementados, no una afirmación de paridad total.
