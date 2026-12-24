# Contribuir a OptimizerGL

Gracias por tu interés. OptimizerGL está en desarrollo por fases (ver [`docs/roadmap.md`](docs/roadmap.md)); las contribuciones son bienvenidas cuando exista código público en las fases siguientes.

## Reglas obligatorias

1. **Nada de contenido de RimWorld.** No incluyas DLLs, texturas, sonidos, textos, XML, fuentes, partidas, `Prefs.xml`, logs ni ningún archivo extraído de RimWorld o de sus DLC.
2. **Nada de binarios de Ludeon/Waylith.** No subas `Assembly-CSharp.dll`, `Brutal.Core.*.dll`, `Waylith*.dll`, `Assets.zip` ni similares.
3. **Nada de código descompilado copiado.** No pegues cuerpos de métodos, tablas ni recursos obtenidos de descompilados de Ludeon o Waylith. Los shims deben ser implementaciones propias de la superficie API necesaria para interoperar.
4. **Nada de DRM/Steam bypass.** No se aceptan cracks, emuladores de Steam, parches de licencia ni claves.
5. **Sin telemetría ni red oculta.** Cualquier función de red debe ser opt-in, documentada y aprobada previamente.
6. **La copia del juego es de solo lectura.** El código no debe escribir en la carpeta de RimWorld.
7. **Licencia MIT.** Al enviar un pull request aceptás que tu contribución se licencie bajo la licencia MIT del proyecto (`LICENSE`) y declarás tener derecho a aportarla.
8. **Respetá el Código de Conducta** ([`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md)).

## Cómo contribuir

1. Abrí un issue para discutir el cambio antes de un PR grande.
2. Hacé fork y creá una rama descriptiva.
3. Mantené los cambios enfocados y con documentación actualizada.
4. Verificá que la compilación y las pruebas pasen (cuando existan en el repo).
5. En el PR, describí qué problema resuelve, cómo lo probaste y confirmá que no incluiste archivos del juego.
6. Firmá tus commits con `git commit -s` (Developer Certificate of Origin) o indicá explícitamente que aceptás la licencia MIT.

## Qué se puede incluir

- Código fuente original, documentación, scripts de build/extracción/validación.
- Tests y fixtures sintéticos creados por el proyecto.
- Correcciones de compatibilidad que no copien implementación propietaria.
- Traducciones de la documentación del proyecto.

## Qué se rechaza automáticamente

- Cualquier archivo de la lista negra de [`docs/politicas-de-assets-y-propiedad-intelectual.md`](docs/politicas-de-assets-y-propiedad-intelectual.md).
- Logs o capturas con datos personales sin sanitizar.
- Cambios que agreguen dependencias sin actualizar `THIRD-PARTY-NOTICES.md` y `LICENSES/`.
- Cambios que oculten llamadas de red, telemetría o escritura en la carpeta del juego.

## Reportar errores

- Usá los issues del repositorio.
- Indicá versión de OptimizerGL, versión de RimWorld (`Version.txt`), sistema operativo, GPU/driver y pasos para reproducir.
- Adjuntá solo la parte relevante de los logs, **sanitizada** (sin rutas personales, nombres de usuario, IDs de Steam ni rutas de saves).
- No adjuntes partidas, `Prefs.xml`, DLLs, assets ni descompilados.

## Seguridad

No reportes vulnerabilidades en issues públicos. Seguí [`SECURITY.md`](SECURITY.md).

## Estilo

- Seguí el estilo del código y la documentación existentes.
- Documentá en español o inglés claro; la documentación principal del proyecto está en español.
- No agregues dependencias nuevas sin justificar su licencia compatible y actualizar los avisos de terceros.
- Mantené los archivos de código enfocados y legibles.

## Contacto

Usá los canales de GitHub del repositorio (issues y discusiones) o contactá a **Nahu06** por Reddit: [u/nahu06](https://www.reddit.com/user/nahu06).
