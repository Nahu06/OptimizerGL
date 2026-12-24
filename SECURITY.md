# Política de seguridad

## Versiones soportadas

OptimizerGL todavía no tiene releases públicas (fase 0 completada, fases 1–5 en desarrollo). Cuando existan releases, solo la última versión estable publicada recibirá correcciones de seguridad.

## Reportar una vulnerabilidad

- **No** abras un issue público para vulnerabilidades explotables.
- Usá **GitHub Security Advisories** del repositorio (pestaña *Security* → *Report a vulnerability*). Si no usás GitHub, podés enviar un mensaje privado a **u/nahu06 en Reddit** (https://www.reddit.com/user/nahu06) indicando que es un reporte de seguridad.
- Incluí:
  - versión de OptimizerGL (o commit),
  - sistema operativo y versión,
  - descripción del problema e impacto,
  - pasos mínimos para reproducir,
  - evidencia sanitizada (logs sin rutas personales ni datos del usuario).
- **No** adjuntes `Assembly-CSharp.dll`, DLLs de Ludeon/Waylith, assets del juego, partidas, `Prefs.xml`, claves ni datos personales.

## Alcance

**Dentro del alcance:**

- Motor OpenGL, host, shims, herramientas y launcher de OptimizerGL.
- Manejo de rutas y archivos en el extractor local (fase 2) y el launcher (fase 3).
- Validación de la copia del juego y de los assets generados.
- Procesamiento de cachés y manifiestos.
- Dependencias de terceros en la medida en que afecten a OptimizerGL.

**Fuera del alcance:**

- Vulnerabilidades del juego RimWorld, de sus DLLs o de su runtime original: reportarlas a Ludeon Studios.
- Mods de terceros y código que el usuario cargue en el juego.
- Configuraciones inseguras del sistema operativo, drivers o GPU.
- Ataques que requieran acceso físico o administrador en la máquina del usuario.

## Respuesta

El responsable intentará acusar recibo y coordinar una corrección y divulgación responsable. Los tiempos dependen de la disponibilidad del proyecto. No se otorgan recompensas económicas.
