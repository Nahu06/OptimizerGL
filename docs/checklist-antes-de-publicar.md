# Checklist antes de publicar

Verificación obligatoria antes de crear el primer remoto público de OptimizerGL. Marcar cada ítem con evidencia (comando ejecutado, archivo revisado o decisión tomada).

## 1. Decisiones legales y de licencia

- [ ] Revisar la EULA vigente de RimWorld y decidir si se consulta a un abogado o se pide autorización a Ludeon Studios antes de publicar el motor/launcher.
- [x] Licencia del código propio definida: MIT en `LICENSE`.
- [x] Titular del copyright definido: **Nahu06** (`LICENSE`).
- [ ] Confirmar que el proyecto será gratuito, sin publicidad ni venta; si se aceptan donaciones, que sean generales y no atadas al producto.
- [x] Canal de contacto designado: **Reddit [u/nahu06](https://www.reddit.com/user/nahu06)** (además de GitHub Issues/Advisories cuando exista el repo).

## 2. Contenido del repositorio

- [x] El árbol del repo no contiene `*.dll`, `*.exe`, `*.dds`, `*.psd`, `*.ogg`, `*.wav`, `*.rws`, `*.ttf` propietarias ni `*.otf` extraídas del juego (verificado con `find`; repetir con `git ls-files` al crear el repo).
- [ ] `git ls-files` no muestra archivos prohibidos en el primer commit.
- [x] No existen `build/`, `libs/`, `artifacts/`, `bin/`, `obj/`, `Saves/`, `Prefs.xml`, logs ni capturas en el árbol del repo (los `bin/`/`obj/` de prueba se eliminaron).
- [x] No están `docs/superficie17/`, `shims/manual-types.txt` ni descompilados en el repo público.
- [ ] El historial de Git no contiene archivos prohibidos en commits anteriores (si contiene, reescribir antes de publicar o empezar el repo público desde cero).
- [x] `.gitignore` cubre `build/`, `artifacts/`, `libs/`, `bin/`, `obj/`, `assets/`, `data/`, `*.rws`, `Prefs.xml`, `*.log`, `*.pid`, `*.dll`, `*.so`, `*.dylib`.

## 3. Código y scripts

- [x] Sanitizar rutas personales: código y scripts públicos no contienen rutas personales ni nombres de usuario.
- [x] Scripts internos de pruebas (partidas/prefs/clics fijos) no incluidos en el repo público; solo están `scripts/build.sh`, `scripts/extract-assets.sh`, `scripts/run.sh` y `scripts/launcher.sh`.
- [x] La compilación funciona sin `libs/` versionada: `Brutal.Core.Logging.dll` se toma de la copia del usuario vía `GameDir`/`RimWorldGameDir`/`BrutalCoreLoggingDll` y no se copia al output (validado en repo público con `scripts/build.sh`; ver `docs/cli-y-rutas.md`).
- [x] Revisar `shims/*/Generated` y `shims/*/Manual`: los generados son stubs de firmas/retornos triviales; los manuales son implementación propia; no se copiaron cuerpos descompilados. La revisión legal final sigue pendiente en la sección 1.
- [x] `docs/` pública sin fragmentos de descompilados ni datos propietarios; no se copió `docs/diagnostico-1.7.md`, `COMENTARIOS.md` ni artefactos internos.
- [x] Sin telemetría ni auto-update; el stub de `UnityWebRequest` responde `offline` y el host no usa red.
- [x] El motor solo escribe en las carpetas de datos/logs/cachés resueltas por `HostPaths`; la carpeta del juego se usa en solo lectura. El launcher solo escribe en la raíz portable, `config/launcher.json`, `data/tools/steamcmd`, `data/steamcmd` y, con acción explícita del usuario, en la carpeta `Mods` elegida (por defecto `<RimWorld>/Mods`).

## 4. Avisos legales visibles

- [x] `README.md` muestra el aviso obligatorio de Ludeon y la no afiliación.
- [x] `DISCLAIMER.md` contiene el aviso literal, la política DRM, marcas, garantías y contacto.
- [x] El launcher muestra el aviso obligatorio y la no afiliación en la cabecera; la aceptación bloqueante de primer inicio queda pendiente.
- [x] Las notas de release incluyen el aviso obligatorio y la versión de RimWorld soportada (generadas por `package-appimage.sh`; plantilla en `docs/notas-de-release.md`).
- [x] El nombre del proyecto/repo es `OptimizerGL`; no se usan marcas de Ludeon en nombre, organización, logo ni título (revisar dominio si se crea).
- [x] No se incluyen logos, iconos, arte ni capturas oficiales del juego.

## 5. Licencias de terceros

- [x] `THIRD-PARTY-NOTICES.md` coincide con los paquetes reales de los `.csproj` (OpenTK, SkiaSharp, Lib.Harmony, Mono.Cecil, BCnEncoder.Net, ZstdSharp.Port, Avalonia 11.3.24 y transitivas) y con la fuente LiberationSans.
- [x] `LICENSES/` contiene los textos completos de OpenTK, GLFW, SkiaSharp, Lib.Harmony, Mono.Cecil, BCnEncoder.Net, CommunityToolkit.HighPerformance, ZstdSharp.Port/Zstandard, Avalonia, HarfBuzzSharp, .NET y LiberationSans (OFL).
- [x] Fuente abierta LiberationSans incluida con licencia SIL OFL 1.1 en `LICENSES/OFL-LiberationSans.txt`; fuentes del juego siguen fuera del repo.
- [x] El AppImage self-contained incluye `LICENSE`, avisos, `LICENSES/` y documentación en `usr/share/doc/OptimizerGL/`.
- [x] No se agregaron licencias de contenido de RimWorld/Waylith como si fueran del proyecto.

## 6. Funcionalidad y empaquetado (fases 1–5)

> Estado fases 1–5 (completadas e integradas localmente, 2026-12-24): build público con `scripts/build.sh` 0 errores; binario público ejecutado en modo portable; extractor C# validado con extracción completa desde `scripts/extract-assets.sh` (0 fallos/avisos), `--verify` en idempotencia, y el motor cargó partida + planeta usando los assets generados. Launcher fase 3 compilado y con `--selftest` OK; GUI revisada en Inicio/Versiones/Mods y diálogo de actualización; descarga real de SteamCMD + mod de Workshop probada en raíz temporal aislada; flujo de autoactualización del launcher (feed local, SHA-256, extracción, respaldo y reemplazo) probado en raíz temporal aislada. Fase 4 validada: huella compartida, rechazo de versión/huella/manifiesto/assets inconsistentes sin tocar Prefs/saves, cachés por namespace, recuperación de caché corrupta, auditoría de parches Harmony y `--compat-check`. Fase 5 validada: AppImage Linux x64 self-contained generado con `scripts/package-appimage.sh`, icono/desktop/licencias incluidos, exclusiones verificadas, `--selftest`, extracción/arranque y actualización AppImage probados; hashes y notas de release generados.

- [x] Compilación limpia con .NET 10 sin errores en el repo público (`scripts/build.sh "<RimWorld>"`).
- [x] Copia portable movida a otra ruta funciona (validado con el motor de la fase 1).
- [x] Rutas con espacios y acentos funcionan (validado con espacios y `ñ`, incluida carga de partida/planeta).
- [x] Primera ejecución con copia de RimWorld válida genera `assets/` y `manifest.json` (validado con `scripts/extract-assets.sh` / `AssetExtractor`; 0 fallos, manifiesto verificado).
- [x] Copia con versión no soportada, huella no verificada, manifiesto inválido o assets incompletos muestra error claro y no toca saves/prefs (validado en extractor, launcher, motor y `--compat-check`).
- [x] Cachés vacías, corruptas o de otra versión se reconstruyen sin romper el arranque (namespaces por huella/versión, descarte con aviso y reconstrucción; botón **Borrar cachés**).
- [x] El AppImage no contiene `assets/`, `libs/`, DLLs del juego, saves, prefs, logs, archivos locales de depuración ni configuración local (verificado automáticamente).
- [ ] Hashes SHA-256 publicados en GitHub (generados localmente en `dist/`; falta subir release).
- [x] Prueba offline/sin red de motor, extractor y AppImage (`--selftest`, `--compat-check` y extracción local).

## 7. Documentación

- [x] `README.md` refleja el estado real (no anuncia releases inexistentes).
- [x] `docs/roadmap.md` actualizado.
- [x] `CONTRIBUTING.md`, `SECURITY.md` y `CODE_OF_CONDUCT.md` revisados.
- [x] `docs/faq.md` responde dudas de usuarios sin prometer lo que no existe.
- [x] Enlaces internos verificados.
- [x] AppImage AppImage Linux x64: icono, desktop, layout self-contained, actualización con respaldo y hashes SHA-256 verificados.
- [x] Autoactualización con confirmación: mods (Steam Workshop/SteamCMD) y launcher (GitHub Releases + SHA-256) con opciones Actualizar/Ignorar/Más tarde, versiones ignoradas persistentes y respaldos locales.

## Comandos de verificación sugeridos

```bash
# Archivos versionados sospechosos
git ls-files | grep -Ei '\.(dll|exe|dds|dds\.split|psd|ogg|wav|rws|ttf|otf)$|(^|/)(build|libs|artifacts|bin|obj|assets|data)/' || true
git ls-files | grep -Ei 'Prefs\.xml|Assembly-CSharp|Brutal\.|Waylith|RimWorldWin_Data|Assets\.zip|EULA\.txt' || true
# Rutas personales
git grep -nE '/(home|media|Users)/' || true
# Tamaño del repo y archivos grandes
git ls-files -z | xargs -0 du -h | sort -h | tail -n 20
```
