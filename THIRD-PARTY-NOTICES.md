# Third-party notices / Avisos de terceros

OptimizerGL se construye con componentes de código abierto y con entradas aportadas localmente por el usuario. Este archivo resume las licencias de los componentes de terceros utilizados por el proyecto. Las copias completas de los textos están en [`LICENSES/`](LICENSES/).

> Este archivo **no** cubre RimWorld, `Assembly-CSharp.dll`, los assets del juego, las fuentes propietarias extraídas del juego ni las DLL de Waylith/Brutal (`Brutal.Core.*.dll`). Esos materiales son propiedad de Ludeon Studios Inc. y sus licenciantes, **no se distribuyen en este repositorio** y se rigen por la EULA de Ludeon.

## Dependencias de compilación y ejecución

| Componente | Versión | Licencia | Uso en OptimizerGL | Origen |
|---|---:|---|---|---|
| .NET runtime / SDK | 10 | MIT | Plataforma de compilación y ejecución | https://github.com/dotnet/runtime |
| OpenTK | 4.9.4 | MIT | Bindings de OpenGL/GLFW/entrada | https://github.com/opentk/opentk |
| OpenTK.Redist.GLFW | 3.4.0.44 | zlib/libpng (GLFW) | Ventana y contexto OpenGL (nativo) | https://www.glfw.org/ |
| SkiaSharp | 2.88.9 | MIT | Gráficos 2D/texto en CPU | https://github.com/mono/SkiaSharp |
| SkiaSharp.NativeAssets.Linux.NoDependencies | 2.88.9 | MIT | Librerías nativas de SkiaSharp en Linux | https://github.com/mono/SkiaSharp |
| Lib.Harmony | 2.4.3 | MIT | Parches en tiempo de ejecución sobre el assembly del juego | https://github.com/pardeike/Harmony |
| Mono.Cecil | 0.11.6 | MIT | Herramientas de análisis de metadatos (`tools/`) | https://github.com/jbevain/cecil |
| BCnEncoder.Net | 2.3.0 | MIT OR Unlicense | Codificación/decodificación BC7 en el motor y decodificación BC1/BC3/BC4/BC7 en el extractor | https://github.com/Nominom/BCnEncoder.NET |
| CommunityToolkit.HighPerformance | 8.4.0 | MIT | Dependencia transitiva de BCnEncoder.Net | https://github.com/CommunityToolkit/dotnet |
| ZstdSharp.Port | 0.9.1 | MIT (port de Zstandard, BSD-3-Clause) | Descompresión de entradas ZIP con método Zstd en el extractor | https://github.com/oleg-st/ZstdSharp |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent y paquetes Avalonia.* | 11.3.24 | MIT | Interfaz gráfica del launcher | https://github.com/AvaloniaUI/Avalonia |
| HarfBuzzSharp y HarfBuzzSharp.NativeAssets.* | 8.3.1.1 | MIT | Render de texto (transitiva de Avalonia/SkiaSharp) | https://github.com/mono/SkiaSharp |
| MicroCom.Runtime | 0.11.0 | MIT | Soporte COM (transitiva de Avalonia) | https://github.com/AvaloniaUI/Avalonia |
| Tmds.DBus.Protocol | 0.21.2 (transitiva de Avalonia.FreeDesktop) | MIT | Integración D-Bus en Linux (transitiva de Avalonia) | https://github.com/tmds/Tmds.DBus |

Notas:

- Los paquetes NuGet no se copian al repositorio: se restauran desde NuGet al compilar (`PackageReference` en los `.csproj`).
- `OpenTK` incluye código de terceros bajo licencias permisivas (por ejemplo, OpenEXR Half). Ver [`LICENSES/OpenTK-LICENSE.md`](LICENSES/OpenTK-LICENSE.md) y [`LICENSES/THIRD_PARTIES.md`](LICENSES/THIRD_PARTIES.md).
- `SkiaSharp` incorpora Skia y varias bibliotecas de terceros (FreeType, libpng, libjpeg-turbo, libwebp, HarfBuzz, ICU, zlib, etc.). Los avisos completos están en [`LICENSES/SkiaSharp-THIRD-PARTY-NOTICES.txt`](LICENSES/SkiaSharp-THIRD-PARTY-NOTICES.txt).
- `BCnEncoder.Net` se distribuye bajo `MIT OR Unlicense`; se incluye el texto MIT en [`LICENSES/BCnEncoder-MIT.txt`](LICENSES/BCnEncoder-MIT.txt). `CommunityToolkit.HighPerformance` incluye su licencia y avisos de terceros en `LICENSES/`.
- `ZstdSharp.Port` es un port C# de Zstandard bajo MIT; se incluyen [`LICENSES/ZstdSharp.Port-MIT.txt`](LICENSES/ZstdSharp.Port-MIT.txt) y la licencia BSD-3-Clause de Zstandard en [`LICENSES/zstd-BSD.txt`](LICENSES/zstd-BSD.txt).
- `Avalonia` y sus paquetes se distribuyen bajo MIT; el texto está en [`LICENSES/Avalonia-MIT.txt`](LICENSES/Avalonia-MIT.txt). `HarfBuzzSharp` incluye su licencia en [`LICENSES/HarfBuzzSharp-LICENSE.txt`](LICENSES/HarfBuzzSharp-LICENSE.txt). Las dependencias transitivas de Avalonia (`Avalonia.*`, `SkiaSharp`, `HarfBuzzSharp`, `MicroCom.Runtime`, `Tmds.DBus.Protocol`) se restauran por NuGet con sus propias licencias MIT/permisivas y no se copian al repositorio.
- `SteamCMD` no se distribuye en el repositorio: si el usuario usa la sección Mods, el launcher puede descargarlo desde el CDN oficial de Valve a `data/tools/steamcmd` (Linux), sujeto a los términos de Steam/Valve. Los mods descargados de Steam Workshop son contenido de terceros y no forman parte de OptimizerGL.
- El bundle self-contained de .NET que se genere en la fase 5 deberá incluir el aviso de licencia MIT de .NET y los avisos de terceros correspondientes.

## Fuentes tipográficas

- **Incluida en el repositorio:** `resources/fonts/LiberationSans.ttf` (Liberation Sans, SIL Open Font License 1.1). Su licencia y avisos están en [`LICENSES/OFL-LiberationSans.txt`](LICENSES/OFL-LiberationSans.txt). El extractor la copia a `assets/fonts/` y el motor la usa para `Arial_small` (Liberation Sans 14).
- **No incluidas:** `Arial_*.ttf`, `Calibri_tiny.ttf`/`.TTF`, `Pretendard-Regular.otf` ni ninguna otra fuente extraída de RimWorld. El extractor copia las fuentes presentes en el `Assets.zip` del usuario (`Arial_medium.ttf`, `Calibri_tiny.TTF`, `Pretendard-Regular.otf`) a su `assets/fonts/` local, fuera de Git y de cualquier release.
- Cualquier fuente abierta que se agregue en el futuro debe incluir su archivo de licencia en `LICENSES/` y conservar los avisos de copyright.

## Contenido del juego (excluido)

Los siguientes materiales **no** forman parte de OptimizerGL ni de sus releases y no están cubiertos por la licencia MIT del proyecto:

- RimWorld y sus DLC, datos, textos, traducciones, XML, texturas, sprites, modelos, animaciones, sonidos, músicas y fuentes.
- `Assembly-CSharp.dll`, `RimWorldWin_Data/Managed/*`, `Assets.zip`, `EULA.txt` y cualquier otro archivo de la instalación de RimWorld.
- `Brutal.Core.*.dll`, `Brutal.Vulkan.dll`, `Waylith.*` y demás binarios del runtime original.
- Partidas, preferencias, logs y configuraciones de usuarios.

El usuario debe obtener esos materiales de su propia copia legítima de RimWorld. Consultar [`docs/politicas-de-assets-y-propiedad-intelectual.md`](docs/politicas-de-assets-y-propiedad-intelectual.md).

## Licencia de OptimizerGL

El código y la documentación originales creados para OptimizerGL se distribuyen bajo la licencia MIT incluida en [`LICENSE`](LICENSE). Esa licencia no se extiende a los componentes de terceros ni al contenido de RimWorld.

## Cómo reportar un problema de licencias

Si detectás un archivo o fragmento que no debería estar en el repositorio, abrí un issue indicando la ruta exacta o contactá al responsable del repositorio por los canales de GitHub. No adjuntes archivos propietarios del juego.
