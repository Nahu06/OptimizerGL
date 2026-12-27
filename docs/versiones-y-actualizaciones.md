# Versiones, actualizaciones y cachés

## 1. Versión de RimWorld soportada

| Campo | Valor |
|---|---|
| Versión objetivo actual | **RimWorld 1.7.5041 rev1065** |
| Archivo de referencia | `Version.txt` de la copia del usuario |
| Runtime | .NET 10 + OpenGL (Linux como plataforma inicial) |
| Estado | En desarrollo; sin release pública |

OptimizerGL está acoplado a los internals de esta versión: carga `Assembly-CSharp.dll`, usa shims de `UnityEngine`/Waylith/Brutal y aplica parches Harmony por nombres de tipos, métodos y campos. No es un motor independiente de los archivos del juego.

## 2. Qué puede romper una actualización de Ludeon

- Cambios en tipos, métodos, propiedades, campos o firmas del assembly gestionado.
- Cambios en el punto de entrada o en el flujo de arranque (`Root_Entry`, `Root_Play`, carga de datos, `LongEventHandler`, etc.).
- Nuevos miembros de API que los shims no implementan.
- Parches Harmony que dejan de encontrar su objetivo (deben fallar de forma visible, no silenciosa).
- Cambios en `Assets.zip`, formatos de texturas (DDS/BC7/BC4), sonidos, fuentes o textos.
- Nuevos shaders, modos de material/terreno o definiciones XML que requieran stubs o rutas de render nuevas.
- Cambios en el formato de guardado o en tipos serializados.
- Cambios en las DLL de Waylith/Brutal o en el layout de `RimWorldWin_Data/Managed`.

## 3. Huella de versión del juego

El extractor (fase 2) calcula y guarda una huella determinista de la copia elegida; la fase 4 comparte la misma función (`src/OptimizerGL.Compat`) y valida versión, manifiesto, huella, DLC y conteos de assets tanto en el launcher como en el motor antes de arrancar:

1. Leer `Version.txt` (texto normalizado, por ejemplo `1.7.5041 rev1065`) y exigir que coincida con la versión soportada.
2. Calcular SHA-256 de `Assembly-CSharp.dll`.
3. Calcular SHA-256 de `Assets.zip` de Core, de cada DLC encontrado (`Data/<DLC>/Assets.zip`) y de `RimWorld*_Data/resources.assets` si existe.
4. Combinar todo con el esquema del extractor en `gameFingerprint` y guardar en `assets/manifest.json`:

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
    "textures": { "count": 8732, "bytes": 320950586 },
    "ddsOriginals": { "count": 8722, "bytes": 815829146 },
    "sounds": { "count": 2437, "bytes": 143310089 },
    "soundsDlc": { "count": 3733, "bytes": 227095834 },
    "texts": { "count": 10, "bytes": 2771482 },
    "fonts": { "count": 4, "bytes": 3514156 }
  }
}
```

Notas:

- `sourceGameDir` es informativo y puede contener una ruta personal; el manifiesto local no se publica. Si se comparte un log o manifiesto, sanitizar rutas.
- `missingDlc` lista los DLC oficiales no encontrados; la huella incluye solo los DLC presentes, por lo que dos instalaciones con DLC distintos tienen huellas distintas.
- El extractor ya rechaza versiones no soportadas antes de escribir (código 2) y `--verify` compara manifiesto, huella y conteos/tamaños de assets.
- El launcher clasifica la versión detectada contra el catálogo embebido `launcher/OptimizerGL.Launcher/versions.json` y solo habilita **Jugar** cuando `CompatibilityValidator` confirma versión soportada, manifiesto schema 2, extractor 3, DLC coincidentes, huella actual = huella del manifiesto = huella verificada en el catálogo y conteos de assets correctos. El motor repite la misma validación al arrancar y sale con código 2 si falla, sin tocar Prefs/saves.
- La matriz completa, códigos de error y recuperación están en [`compatibilidad.md`](compatibilidad.md).
- El extractor no guarda hashes por archivo individual; los conteos por carpeta detectan faltantes o cambios de tamaño. Se podrán añadir hashes por archivo en una versión futura del manifiesto (`schema`).

## 4. Tabla de compatibilidad

El launcher (fase 3) ya incluye un catálogo versionado embebido en `launcher/OptimizerGL.Launcher/versions.json`:

| gameVersion | Estado del catálogo | Color en la UI | Notas |
|---|---|---|---|
| 1.7.5041 rev1065 | catalogada / pendiente validación | Verde `#3FB950` | Única versión soportada; requiere validación visual y de rendimiento |
| 1.7.x (otra build) | nueva / sin probar | Amarillo `#D29922` | Clasificación dinámica; no se arranca hasta validarla |
| 1.6.4871 rev586 y otras líneas | no compatible | Rojo `#F85149` | Versión conocida como incompatible |
| 1.8+ y builds `dev`/`beta`/`preview`/`rc` | en desarrollo | Gris `#8B949E` | Versión futura o en desarrollo |

La tabla estricta de la fase 4 incluye la huella verificada de `1.7.5041 rev1065` con los 5 DLC (`sha256:57af756efd13916a0c9fb9a90e7af39e3613f43717ea5af73ba20e65880588ba`). Otra build `1.7.x` queda en amarillo, `1.6.x` en rojo, `1.8+`/dev en gris; una copia `1.7.5041 rev1065` con huella o combinación de DLC no catalogada se rechaza con `compat.fingerprint_unverified`. Ver [`compatibilidad.md`](compatibilidad.md) y [`launcher.md`](launcher.md) para la pestaña **Versiones**.

## 5. Comportamiento ante una actualización de RimWorld

1. El launcher detecta que `Version.txt` o la huella no coinciden con ninguna entrada soportada.
2. **No** borra `data/Saves/` ni `data/Prefs.xml`.
3. Muestra un mensaje claro: versión detectada, versión(es) soportada(s) y enlace a las notas de compatibilidad.
4. Ofrece opciones seguras:
   - salir;
   - reintentar con otra copia del juego;
   - (si el usuario lo pide) re-extraer assets en una carpeta nueva para inspección, sin sobrescribir la existente.
5. No intenta parchear ni adivinar direcciones de memoria ni offsets del assembly.
6. Registra el diagnóstico en `data/logs/` para que el usuario lo comparta sanitizado.

Si el usuario vuelve a una versión soportada, la carpeta `assets/` y las cachés de esa versión pueden reutilizarse si la huella coincide.

## 6. Cachés e invalidación

| Caché | Ubicación | Clave / invalidación | Se puede borrar sin perder datos |
|---|---|---|---|
| Binarios GLSL | `data/cache/<namespace>/glcache/` | SHA-256 de vertex+fragment+contexto GL + versión del motor; namespace por huella/extractor/engine/schema | Sí |
| Páginas de atlas | `data/cache/<namespace>/atlascache/` | SHA-256 de tamaño, orden, `SourceKey` (ruta relativa + stamp) y rects/UV/color + namespace | Sí |
| Metadatos de texturas | `assets/.texture-meta.tsv` | Ruta relativa a `assets/` + stamp del archivo; se reescribe en formato relativo si detecta entradas absolutas | Sí |
| Assets extraídos | `assets/` | `gameFingerprint` + `extractorVersion` | Se re-extraen |

Reglas:

- Ninguna caché debe contener rutas absolutas de la ubicación anterior de la carpeta portable.
- En la fase 1 ya se validó que `.texture-meta.tsv` usa rutas relativas y que las claves de `atlascache` usan `SourceKey` relativo + stamp, por lo que mover la carpeta portable conserva los aciertos de caché.
- El namespace es `<gameVersion>-<fingerprint[:16]>-x<extractorVersion>-e<engineVersion>-s<schema>`. Al cambiar huella, extractor, motor o schema se usa automáticamente otro namespace y las cachés viejas no se reutilizan.
- Un caché corrupto nunca impide el arranque: se descarta, se registra `[cache] ... descartado`, se elimina el archivo y se reconstruye.
- El botón **Borrar cachés** de Ajustes elimina `data/cache/` con confirmación sin afectar partidas, Prefs, assets ni mods.

## 7. Versionado de OptimizerGL

- **Versión del motor/launcher:** SemVer (`MAJOR.MINOR.PATCH`) mientras exista soporte público.
- **Versión de assets extraídos:** `extractorVersion` independiente.
- **Versión del juego fuente:** `gameVersion` + `gameFingerprint`.
- Las releases deben indicar explícitamente qué versión de RimWorld soportan y mostrar el aviso obligatorio de Ludeon.

## 8. Compromiso de compatibilidad

- OptimizerGL no promete compatibilidad con versiones futuras de RimWorld.
- Cada actualización de Ludeon requiere: validar el assembly, revisar parches Harmony, probar arranque/menú/partida/planeta, actualizar la tabla de versiones y publicar notas.
- Los errores de versión no soportada o huella no verificada son explícitos y seguros: el extractor, el launcher y el motor los rechazan antes de iniciar, sin arrancar a medias ni modificar saves/prefs. Ver [`compatibilidad.md`](compatibilidad.md).

## 9. Actualizaciones del launcher

- El launcher expone su versión SemVer actual (`0.3.8` en `OptimizerGLLauncher.csproj`) y consulta la última release pública de GitHub (`Nahu06/OptimizerGL`).
- Si hay una versión mayor, pregunta con **Actualizar / Ignorar / Más tarde**; **Ignorar** recuerda la versión en `config/launcher.json` para no volver a preguntar automáticamente por ella.
- El paquete de actualización debe llamarse `OptimizerGL-launcher-<versión>.zip`/`.tar.gz` y publicar SHA-256 (`digest` de GitHub o asset `.sha256`); se verifica antes de extraer, se respalda el launcher anterior en `data/updates/backups/` y se aplica al cerrar el launcher.
- Los assets del juego, partidas, Prefs, mods y configuración no se incluyen ni se modifican en la actualización del launcher. El empaquetado/actualización conjunta con motor y extractor se definirá en la fase 5.
