# Notas de release (plantilla)

Este documento define el contenido mínimo de cada release de OptimizerGL. El script `scripts/package-appimage.sh` genera automáticamente `dist/RELEASE_NOTES-<versión>.md` con la versión soportada, el hash SHA-256 y el aviso obligatorio.

## Plantilla

```markdown
# OptimizerGL <versión>

Versión soportada de RimWorld: **1.7.5041 rev1065** (con los 5 DLC oficiales).

## Paquete

- `OptimizerGL-<versión>-x86_64.AppImage`
- SHA-256: `<hash>`
- Requiere una copia legítima de RimWorld 1.7.5041 rev1065.

## Cambios

- ...

## Aviso obligatorio de Ludeon Studios Inc.

> “Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.”

OptimizerGL es un proyecto independiente y no oficial. No está afiliado, patrocinado ni respaldado por Ludeon Studios Inc. «RimWorld» y «Ludeon Studios» son marcas de Ludeon Studios Inc.

## Verificación

- SHA-256 del AppImage publicado en la release y en el asset `.sha256`.
- El AppImage no incluye assets, DLLs de RimWorld, partidas, Prefs, logs ni archivos locales de depuración.
- Licencias y avisos en `usr/share/doc/OptimizerGL/` dentro del AppImage.
```

## Obligatorio antes de publicar

- [ ] `Version.txt` soportada y huella en el catálogo (`1.7.5041 rev1065` + 5 DLC).
- [ ] AppImage generado con `./scripts/package-appimage.sh "<RimWorld>"`.
- [ ] SHA-256 verificado y publicado.
- [ ] Aviso literal de Ludeon incluido en las notas y visible en la UI.
- [ ] Sin archivos locales de depuración/configuración en el árbol desde el que se empaqueta ni dentro del AppImage.
- [ ] `RELEASE_NOTES-<versión>.md` revisado.
