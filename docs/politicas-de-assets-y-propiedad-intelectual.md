# Políticas de assets y propiedad intelectual

Estas reglas son obligatorias para todo contribuyente y para el responsable del repositorio. Su objetivo es que OptimizerGL nunca distribuya contenido de RimWorld ni binarios propietarios de Ludeon Studios o Waylith.

## 1. Regla de oro

**Nada que provenga de la instalación de RimWorld puede entrar al repositorio, a un commit, a un issue, a un pull request ni a una release de OptimizerGL.**

El usuario aporta su copia legítima; OptimizerGL la lee y genera archivos locales en su propia carpeta portable. Esos archivos generados están excluidos por `.gitignore` y por los empaquetadores de release.

## 2. Lista negra (nunca versionar)

### Binarios y código del juego

- `Assembly-CSharp.dll`, `Assembly-CSharp-firstpass.dll` y cualquier assembly de RimWorld.
- `RimWorldWin_Data/`, `RimWorldLinux_Data/`, `Managed/`, `Assets.zip`.
- `Brutal.Core.*.dll`, `Brutal.Vulkan*.dll`, `Brutal.*.dll`, `Waylith*.dll` y cualquier binario del runtime original.
- `steam_api*.dll`, `com.rlabrecque.steamworks.net.dll` y similares.
- `EULA.txt`, `Version.txt` copiados como si fueran del proyecto.

### Assets extraídos o convertidos

- `build/textures/`, `build/textures-unity/`, `build/dds-originals/`.
- `build/sounds/`, `build/sounds-dlc/`, `build/texts/`.
- `build/fonts/` con `Arial_*.ttf`, `Calibri_tiny.ttf` o cualquier fuente extraída del juego.
- Cualquier `.dds`, `.dds.split`, `.png`, `.psd`, `.ogg`, `.wav`, `.bmp`, `.tga`, `.xml` de datos, `.ttf`, `.otf` proveniente de RimWorld o sus DLC.
- Traducciones o textos extraídos de `Assets.zip`.

### Datos de usuario

- `Saves/*.rws`, `Prefs.xml`, configuraciones de Unity/RimWorld.
- Logs (`game.log`, `runtime.log`, `Player.log`), capturas, `performance.tsv`, `markers.tsv`.
- Cualquier archivo con nombres de usuario o rutas personales.

### Análisis y descompilados

- `artifacts/` (incluye `decompiled17/`, `decompiled17w/`, pruebas, capturas).
- `docs/superficie17/`, `shims/manual-types.txt` y volcados de metadatos del assembly sin revisión legal.
- Fragmentos de código descompilado de Ludeon o Waylith copiados en documentos, tests o comentarios.

### Carpetas de compilación

- `bin/`, `obj/`, `libs/` (las DLL de referencia se obtienen de la copia del usuario en tiempo de compilación; ver sección 5).

## 3. Qué sí puede entrar

- Código fuente original de OptimizerGL.
- Documentación técnica propia que describa contratos, formatos, algoritmos propios y comportamiento observado sin copiar implementación propietaria.
- Scripts de extracción, validación, compilación y pruebas.
- Fixtures y tests **sintéticos** creados por el proyecto (por ejemplo, un DDS mínimo generado por código propio o un XML inventado).
- Listas de nombres de archivos o tipos estrictamente necesarias para la interoperabilidad, si su publicación no reproduce porciones sustanciales de la obra protegida; ante dudas, consultar antes de incluir.
- Avisos y licencias de terceros.

## 4. Shims y compatibilidad

Los shims de `UnityEngine`, `Waylith` y `Brutal` son necesarios para cargar el assembly del juego, pero deben cumplir:

1. Ser código propio de OptimizerGL que implemente únicamente la superficie API requerida para la interoperabilidad.
2. No contener cuerpos de métodos, comentarios ni estructuras copiadas de descompilados de Ludeon/Waylith.
3. Los archivos generados a partir de metadatos (`shims/*/Generated`) deben revisarse antes de publicarse y documentar su origen. Si su contenido reproduce demasiado la API propietaria, reescribirlos en modalidad clean-room o pedir autorización a Ludeon.
4. No incluir tablas, constantes, shaders, textos ni datos extraídos del juego que no sean estrictamente necesarios para la interoperabilidad.

La EULA de Ludeon permite mirar el código con fines de aprendizaje o como referencia para un mod, pero no autoriza a copiar ni redistribuir recursos. Ante dudas, consultar con un abogado.

## 5. DLLs de referencia para compilar

El proyecto interno usa `libs/Brutal.Core.Logging.dll`, copiada de la carpeta del juego, como referencia de compilación de `shims/Waylith/Waylith.csproj`.

Para el repositorio público:

- `libs/` está ignorada por Git y **no** se publica.
- La compilación debe obtener esa referencia de la copia del usuario. Opciones previstas para la fase 1:
  - una propiedad MSBuild `GameDir` (por ejemplo, `dotnet build -p:GameDir="/ruta/a/RimWorld"`) con un target que copie las DLL necesarias a `obj/refs/` o similar;
  - o un script que prepare `libs/` localmente antes de compilar.
- La documentación de compilación debe explicar que el usuario debe tener RimWorld y que esas DLL no se distribuyen.

## 6. Fuentes tipográficas

- No se versionan `Arial_small.ttf`, `Arial_medium.ttf`, `Arial_tiny.ttf`, `Calibri_tiny.ttf`/`.TTF`, `Pretendard-Regular.otf` ni variantes extraídas de RimWorld.
- Se incluye la fuente abierta `resources/fonts/LiberationSans.ttf` (Liberation Sans) con licencia SIL OFL 1.1 en `LICENSES/OFL-LiberationSans.txt`; el extractor la copia a `assets/fonts/` y el motor la usa para `Arial_small`.
- Si el extractor local lee fuentes de la copia del usuario, el resultado queda en `assets/fonts/` local, fuera de Git.

## 7. Issues, pull requests y logs

- No adjuntar partidas, `Prefs.xml`, `Assembly-CSharp.dll`, assets, descompilados ni logs sin sanitizar.
- Al pedir logs, indicar qué revisar y pedir que se eliminen nombres de usuario, rutas personales, IDs de Steam y datos sensibles.
- Los pull requests deben cumplir esta política; el responsable puede rechazar cualquier aporte que incluya material propietario o de procedencia dudosa.

## 8. Verificación antes de cada push o release

```bash
git ls-files | grep -Ei '\.(dll|exe|dds|psd|ogg|wav|rws|ttf|otf)$|(^|/)(build|libs|artifacts|bin|obj)/' || true
git ls-files | grep -Ei 'Prefs\.xml|Assembly-CSharp|Brutal\.|Waylith|RimWorldWin_Data|Assets\.zip|EULA\.txt' || true
```

Cualquier coincidencia debe revisarse. Recordar que `.gitignore` solo evita agregar archivos nuevos: si un archivo prohibido ya entró en el historial, hay que reescribir el historial antes de publicar (o empezar el repositorio público desde cero con la carpeta `OptimizerGL/`).

## 9. Reportes de infracción

Si un titular de derechos considera que un archivo del repositorio infringe sus derechos, puede solicitarlo por los canales de GitHub del repositorio. El responsable debe retirar o corregir el material y, si corresponde, reescribir el historial antes de continuar la publicación.
