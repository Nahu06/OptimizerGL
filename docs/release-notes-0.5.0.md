# OptimizerGL 0.5.0

Versión soportada de RimWorld: **1.7.5041 rev1065** (con los 5 DLC oficiales).

## Paquetes

- `OptimizerGL-0.5.0-x86_64.AppImage` — Linux x64. Requiere FUSE (o `--appimage-extract-and-run`).
- `OptimizerGL-0.5.0-win-x64.zip` — Windows x64 portable: descomprimir y ejecutar `OptimizerGLLauncher.exe`. Sin firmar: Windows puede mostrar el aviso de SmartScreen («editor desconocido»).

Ambos paquetes son autocontenidos (no requieren .NET instalado) y no incluyen assets, DLLs, partidas ni Prefs del juego: se usa tu copia legítima de RimWorld.

## Cambios

### Rendimiento y render
- Batching fiel al orden de dibujo para plantas CutoutPlant, cutouts opacos (Cutout/CutoutComplex/CutoutSkin, con el modelo horneado en los vértices) y terreno crudo por material, cruzando solo items opacos con profundidad.
- Sombras estáticas en orden natural por cola de render: la sombra de una pared ahora se impone correctamente sobre árboles y objetos.
- Doble buffer de texturas por generación: al repoblar una página de atlas, los frames en vuelo siguen muestreando la copia que les correspondía.
- `meshContentHash` eliminado por completo (costaba ~10 ms/frame y era redundante con los snapshots de mallas por versión).
- Bake de terreno y de light overlay quedan **apagados por defecto**: el de terreno se veía borroso y el de light overlay parpadeaba al alternar entre crudo y horneado. Se pueden reactivar desde Ajustes.
- `terrainCellCulling` apagado por defecto: su ahorro medido era ~0 y el recálculo de ocupación completo causaba stalls de 45–98 ms. La ocupación ahora se actualiza incrementalmente por celda (O(1) por evento), lista para reactivarlo.
- El launcher suma un panel de optimizaciones ampliado (14 opciones que antes solo iban por variable de entorno) más toggles de calidad: caché de shaders, texturas DDS, layout de texto, compresión genérica, MSAA y anisotropía.
- Captura de pantalla PNG y modo `--stop-after-play` en el motor, con harness A/B de optimizaciones (`scripts/optimizations-ab.sh`) que compara fps, draws, errores y diff visual contra un baseline sin optimizaciones.

- La ventana OpenGL degrada con gracia (4.5 → 4.3 → 3.3 core) en vez de morir cuando el driver no soporta 4.5 (p. ej. Intel Haswell en Windows): mínimo requerido OpenGL 3.3 core.

### Windows (nuevo)
- Publicación `win-x64` autocontenida y ZIP portable con lanzador, motor y extractor.
- SteamCMD para Windows: descarga automática de `steamcmd_win64.zip` para gestionar mods de Workshop.
- Actualizador para Windows: selecciona el paquete win-x64 y lo aplica al salir (respaldo previo, conserva datos y configuración).
- OpenAL Soft bundlado en el motor para audio en Windows sin drivers Creative.

### Aviso obligatorio de Ludeon Studios Inc.

> “Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.”

OptimizerGL es un proyecto independiente y no oficial. No está afiliado, patrocinado ni respaldado por Ludeon Studios Inc. «RimWorld» y «Ludeon Studios» son marcas de Ludeon Studios Inc.

## Verificación

- SHA-256 publicados junto a cada paquete (archivos `.sha256`).
- Ningún paquete incluye assets, DLLs de RimWorld, partidas, Prefs ni logs.
- Licencias y avisos en la documentación incluida en cada paquete.
