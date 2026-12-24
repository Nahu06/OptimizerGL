# Licencias de terceros

Esta carpeta contiene los textos completos de las licencias de los componentes de terceros usados por OptimizerGL. La licencia MIT del código propio del proyecto está en [`../LICENSE`](../LICENSE).

| Archivo | Componente | Licencia | Fuente |
|---|---|---|---|
| `OpenTK-LICENSE.md` | OpenTK 4.9.4 | MIT | https://github.com/opentk/opentk/blob/master/LICENSE.md |
| `THIRD_PARTIES.md` | Componentes de terceros incluidos en OpenTK (p. ej. OpenEXR Half) | BSD-3-Clause / permisivas | https://github.com/opentk/opentk/blob/master/THIRD_PARTIES.md |
| `GLFW-zlib.txt` | GLFW (vía OpenTK.Redist.GLFW 3.4.0.44) | zlib/libpng | https://www.glfw.org/license.html (copia de `COPYING.md` del paquete NuGet) |
| `SkiaSharp-LICENSE.txt` | SkiaSharp 2.88.9 y SkiaSharp.NativeAssets.Linux.NoDependencies 2.88.9 | MIT | Paquete NuGet `SkiaSharp` 2.88.9 |
| `SkiaSharp-THIRD-PARTY-NOTICES.txt` | Bibliotecas de terceros incluidas en SkiaSharp/Skia | Varias (permisivas) | Paquete NuGet `SkiaSharp` 2.88.9 |
| `Lib.Harmony-LICENSE.txt` | Lib.Harmony 2.4.3 | MIT | Paquete NuGet `Lib.Harmony` 2.4.3 |
| `Mono.Cecil-LICENSE.txt` | Mono.Cecil 0.11.6 | MIT | https://github.com/jbevain/cecil/blob/master/LICENSE.txt |
| `BCnEncoder-MIT.txt` | BCnEncoder.Net 2.3.0 | MIT (dual MIT OR Unlicense) | https://github.com/Nominom/BCnEncoder.NET/blob/master/LICENSE-MIT |
| `CommunityToolkit.HighPerformance-LICENSE.md` | CommunityToolkit.HighPerformance 8.4.0 | MIT | Paquete NuGet `CommunityToolkit.HighPerformance` 8.4.0 |
| `CommunityToolkit.HighPerformance-THIRD-PARTY-NOTICES.txt` | Avisos de terceros de CommunityToolkit.HighPerformance | Varias (permisivas) | Paquete NuGet `CommunityToolkit.HighPerformance` 8.4.0 |
| `ZstdSharp.Port-MIT.txt` | ZstdSharp.Port 0.9.1 | MIT | https://github.com/oleg-st/ZstdSharp/blob/master/LICENSE |
| `zstd-BSD.txt` | Zstandard (base del port ZstdSharp) | BSD-3-Clause | https://github.com/facebook/zstd/blob/dev/LICENSE |
| `OFL-LiberationSans.txt` | Liberation Sans (`resources/fonts/LiberationSans.ttf`) | SIL Open Font License 1.1 | https://github.com/liberationfonts/liberation-fonts/blob/main/LICENSE |
| `Avalonia-MIT.txt` | Avalonia 11.3.24 y paquetes Avalonia.* (launcher) | MIT | https://github.com/AvaloniaUI/Avalonia/blob/master/licence.md |
| `HarfBuzzSharp-LICENSE.txt` | HarfBuzzSharp 8.3.1.1 y nativos (transitiva de Avalonia/SkiaSharp) | MIT | Paquete NuGet `HarfBuzzSharp` 8.3.1.1 |
| `dotnet-runtime-LICENSE.txt` | .NET runtime / SDK 10 | MIT | https://github.com/dotnet/runtime/blob/main/LICENSE.TXT |

## Mantenimiento

Al agregar, actualizar o quitar una dependencia:

1. Actualizar la tabla de [`../THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md).
2. Copiar el texto de licencia correspondiente a esta carpeta si cambió o si es nuevo.
3. Verificar que el empaquetado (fase 5) incluya estos archivos junto al binario distribuido.
4. No agregar aquí licencias de contenido de RimWorld ni de binarios de Ludeon/Waylith: esos materiales no se distribuyen.
