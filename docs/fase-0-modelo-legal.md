# Fase 0 — Modelo legal y de distribución

**Estado:** completada (2026-12-23).
**Alcance:** decisiones legales, de licencias y de distribución del proyecto **OptimizerGL** antes de publicar código o binarios. No incluye todavía código del motor ni el launcher.

> Este documento no es asesoramiento legal. Resume decisiones de ingeniería y políticas de distribución; el responsable del proyecto debe validar la situación con la EULA vigente de Ludeon Studios y, si corresponde, con un profesional legal antes de publicar.

## 1. Objetivo

Publicar OptimizerGL como un motor/runtime portable y gratuito que el usuario ejecuta con **su propia copia legítima de RimWorld**, sin distribuir contenido de Ludeon Studios y sin eludir DRM, y con reglas claras para que el repositorio pueda mantenerse a largo plazo.

## 2. Modelo de tres capas

OptimizerGL separa tres tipos de materiales:

| Capa | Ejemplos | Titularidad / licencia | ¿Se publica en el repo o en releases? |
|---|---|---|---|
| **A. Código y documentación originales** | host, motor OpenGL, shims de compatibilidad, herramientas, launcher, docs, scripts | Autores de OptimizerGL — MIT (`LICENSE`) | **Sí** |
| **B. Dependencias de código abierto** | OpenTK, GLFW, SkiaSharp, Lib.Harmony, Mono.Cecil, .NET | Sus autores — MIT, zlib/libpng, BSD y otras permisivas | **Sí, como referencias NuGet y avisos**; los binarios solo si la licencia lo permite y con sus textos |
| **C. Materiales del juego aportados por el usuario** | `Assembly-CSharp.dll`, `Data/Core`, DLC, `Assets.zip`, DLL `Brutal.Core.*`, texturas, sonidos, textos, fuentes propietarias | Ludeon Studios Inc. y licenciantes | **No, nunca**; se leen de la copia del usuario o se generan localmente |

La licencia MIT de OptimizerGL se aplica solo a la capa A. No otorga derechos sobre la capa C ni sobre las marcas de Ludeon.

## 3. Qué se publica y qué nunca se publica

### Se publica

- Código fuente original y documentación.
- Scripts y herramientas para validar la copia del usuario, extraer/converter assets localmente y lanzar el motor.
- Especificaciones de formatos propios (`manifest.json`, huellas de versión, estructura portable).
- Tests con datos sintéticos o generados por el propio proyecto (nunca assets del juego).
- `LICENSE`, `THIRD-PARTY-NOTICES.md`, `LICENSES/`, `DISCLAIMER.md`, `TRADEMARKS.md`.
- Avisos de Ludeon requeridos por la EULA.

### Nunca se publica

- Cualquier archivo copiado de la instalación de RimWorld: `Assembly-CSharp.dll`, `RimWorldWin_Data/`, `Assets.zip`, `Data/`, `EULA.txt`, `Brutal.Core.*.dll`, `Brutal.Vulkan.dll`, `Waylith.*`, etc.
- Assets extraídos o convertidos: `build/textures`, `build/textures-unity`, `build/dds-originals`, `build/sounds`, `build/sounds-dlc`, `build/texts`, `build/fonts` con fuentes propietarias.
- DLLs de referencia copiadas a `libs/` (en el proyecto actual, `libs/Brutal.Core.*.dll` provienen de la copia del juego y están ignoradas por Git).
- Partidas (`Saves/`), `Prefs.xml`, configuraciones de usuario, logs, capturas con datos personales.
- Descompilados, volcados de metadatos o superficie de API extraída del assembly del juego (`artifacts/decompiled*`, `docs/superficie17`, etc.) sin revisión legal previa.
- Cualquier binario que incorpore código o datos de Ludeon/Waylith.

El detalle operativo está en [`politicas-de-assets-y-propiedad-intelectual.md`](politicas-de-assets-y-propiedad-intelectual.md).

## 4. Análisis de la EULA de RimWorld

La EULA de Ludeon (archivo `EULA.txt` de la copia del usuario, versión analizada: última actualización 7 de abril de 2022) establece, entre otros puntos:

1. **Licencia limitada y revocable.** Comprar RimWorld otorga una licencia personal para instalar y usar el Software conforme a la EULA.
2. **No compartir, vender ni modificar el Software sin autorización previa.** «You can't sell, share, or modify any part of the Software unless we agree to it in advance». También prohíbe extraer partes del juego y distribuirlas por separado.
3. **Obras Derivadas (mods, herramientas, contenido).** Se permite crearlas si cumplen la EULA, mostrando el aviso obligatorio:

   > “Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.”

4. **Marcas de Ludeon.** No deben usarse de forma que dañen su reputación, solo en conexión con la Obra Derivada, sin alterarlas, y no pueden usarse en nombres de dominio, sitios web ni otros títulos de forma confusa.
5. **Mods gratuitos y sin publicidad.** Los mods deben distribuirse gratis, sin explotación comercial, sin publicidad ni llamadas a la acción; pueden aceptarse donaciones generales no atadas a la entrega de un producto o servicio y sin presión.
6. **Solo con copia completa y registrada.** Los mods deben funcionar únicamente con una copia completa y registrada del Software, no de forma independiente ni con otro software, y no pueden distribuirse junto con el juego base o expansiones como una «versión modeada».
7. **Descompilación con límites.** Se permite descompilar y mirar código/arte/sonido «para aprendizaje» o como base/referencia para un Mod, pero no extraer recursos y redistribuirlos por separado.
8. **Titularidad.** Ludeon conserva toda la propiedad del Software; todo uso no permitido expresamente está prohibido.
9. **Actualizaciones.** Ludeon no está obligado a mantener compatibilidad con herramientas de terceros y puede cambiar el Software o la EULA.

### Decisiones de OptimizerGL a partir de la EULA

- No se distribuye ningún archivo del juego ni asset extraído: se cumple la prohibición de compartir/extraer y de distribuir el Software.
- El launcher exige una copia legítima y completa del usuario y no funciona como un juego independiente: el motor carga `Assembly-CSharp.dll` y los datos de esa copia.
- No se vende ni se comercializa el proyecto; no hay publicidad ni llamadas a la acción dentro del motor; si en el futuro se aceptan donaciones, serán generales, no atadas al producto y no solicitadas dentro del motor.
- Se incluye el aviso obligatorio de Ludeon en README, DISCLAIMER, launcher y notas de release.
- El nombre **OptimizerGL** no usa marcas de Ludeon; no se usarán dominios, organizaciones ni logos que incluyan «RimWorld» o «Ludeon».
- No se incluyen logos ni arte del juego.

## 5. Riesgos y puntos abiertos

Estos riesgos deben revisarse antes de una publicación pública amplia:

1. **Compatibilidad con la cláusula de modificación.** OptimizerGL no modifica los archivos del juego, pero sí carga y ejecuta su assembly con un runtime distinto y aplica parches Harmony en memoria. La EULA prohíbe «modificar» el Software sin autorización previa; aunque no se altere el archivo en disco, conviene que el responsable evalúe el alcance de esa cláusula y, si desea mayor seguridad, solicite autorización a Ludeon.
2. **Shims de compatibilidad.** Los shims de `UnityEngine`/Waylith/Brutal implementan la superficie API que el assembly espera. Deben ser código propio y no contener cuerpos de métodos copiados de descompilados. Los archivos generados a partir de metadatos (`shims/*/Generated`) deben revisarse y documentar su procedencia; si correspondiera, reescribirlos en modalidad clean-room. La EULA permite mirar el código para aprendizaje o como referencia para un mod, pero no copiar ni redistribuir recursos.
3. **Volcados de metadatos y documentación.** `docs/superficie17`, `shims/manual-types.txt`, `artifacts/decompiled*` y fragmentos de código descompilado en documentos internos no deben publicarse sin revisar si reproducen porciones protegidas. La documentación pública debe describir comportamiento y contratos, no copiar implementación de Ludeon/Waylith.
4. **Fuentes propietarias.** `Arial_*.ttf` y `Calibri_tiny.ttf` extraídas del juego no pueden incluirse en el repo. Se usarán fuentes del usuario o reemplazos abiertos (Liberation Sans, Pretendard) con sus licencias OFL.
5. **DLC y contenido adicional.** El extractor debe tolerar DLC ausentes y extraer solo lo que el usuario posea; no se distribuirán datos de expansiones.
6. **Marca y nombre.** «OptimizerGL» no debe acompañarse de marcas de Ludeon en el nombre del repositorio, organización, dominio o logo. El repositorio puede mencionar «RimWorld 1.7» de forma descriptiva y con el aviso obligatorio.
7. **Distribución de binarios.** Un bundle self-contained incluye .NET, OpenTK/GLFW y SkiaSharp: hay que acompañarlo con `THIRD-PARTY-NOTICES.md` y `LICENSES/`. El bundle **no** debe incluir assets del juego ni carpetas `build/` o `libs/` con DLLs de Ludeon.
8. **Plataformas de terceros.** Si el proyecto se publica en GitHub u otras plataformas, puede recibir reclamos de titulares de derechos (DMCA/takedown). Tener un canal de contacto claro y una política de retiro rápido reduce el impacto.
9. **Mods de la comunidad.** Los mods cargados por el usuario pueden tener sus propias licencias y requisitos; OptimizerGL no redistribuye mods ni debe asumir que todos funcionan.

## 6. Política de licencias de OptimizerGL

- **Licencia del código y la documentación propios:** MIT, incluida en [`../LICENSE`](../LICENSE), con nota de alcance que excluye RimWorld, Ludeon y componentes de terceros.
- **Titular del copyright:** **Nahu06**. Si en el futuro se aceptan contribuciones externas y se cambia la licencia, el cambio requiere acuerdo de los contribuyentes.
- **Contacto del proyecto:** Reddit [u/nahu06](https://www.reddit.com/user/nahu06).
- **Dependencias:** se listan en [`../THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) y [`../LICENSES/`](../LICENSES/). Incluyen OpenTK, GLFW, SkiaSharp, Lib.Harmony, Mono.Cecil, BCnEncoder.Net, ZstdSharp.Port y .NET; las licencias MIT, zlib/libpng y BSD son compatibles con la distribución del motor y exigen conservar avisos. La fuente abierta LiberationSans se incluye bajo SIL OFL 1.1 con su licencia.
- **Documentación:** se distribuye bajo la misma licencia MIT del proyecto, salvo marcas de terceros.
- **Contenido del juego:** excluido explícitamente de la licencia del proyecto.

## 7. Flujo de datos y separación

```text
Copia legítima de RimWorld (solo lectura, del usuario)
        │
        │  validación de versión/huella + extracción local
        ▼
Carpeta portable de OptimizerGL
  ├── engine/ launcher/      (binarios y código de OptimizerGL)
  ├── assets/                (generado localmente; nunca en Git)
  ├── data/                  (Prefs, Saves, logs, cachés)
  └── manifest.json          (procedencia, versión, hashes)
        │
        ▼
OptimizerGL ejecuta el juego localmente, sin red obligatoria y sin telemetría
```

El diseño completo está en [`modelo-de-distribucion-portable.md`](modelo-de-distribucion-portable.md).

## 8. Entregables de la fase 0

- [x] Estructura de repositorio público separada (`OptimizerGL/`).
- [x] `README.md`, `DISCLAIMER.md`, `TRADEMARKS.md`.
- [x] `LICENSE` (MIT) y `THIRD-PARTY-NOTICES.md`.
- [x] Copias de licencias de terceros en `LICENSES/`.
- [x] Política de assets y propiedad intelectual.
- [x] Modelo de distribución portable.
- [x] Política de versiones, actualizaciones y cachés.
- [x] Política de privacidad y seguridad.
- [x] Roadmap de fases 1–5 y FAQ.
- [x] Checklist de publicación.
- [x] `.gitignore` que bloquea assets, DLLs del juego, `build/`, `libs/`, logs y datos locales.

## 9. Criterio para pasar a la fase 1

Antes de mover código del motor al repositorio público:

1. Confirmar la licencia y el titular del copyright.
2. Revisar que no haya archivos del juego, DLLs de Ludeon/Waylith, assets extraídos, descompilados ni rutas personales en el árbol o el historial de Git.
3. Resolver el aprovisionamiento de `Brutal.Core.Logging.dll` para compilar sin incluirla en el repo (por ejemplo, una propiedad `GameDir` que la copie desde la copia del usuario en tiempo de compilación).
4. Revisar la procedencia de los shims generados y la documentación antes de publicarla.
5. Decidir si se solicita autorización a Ludeon o se consulta a un abogado antes de hacer público el proyecto.
