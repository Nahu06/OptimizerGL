#!/usr/bin/env python3
"""Ejecuta una matriz A/B aislada entre OptimizerGL y su referencia.

No usa Vulkan, no carga mods de las instalaciones y no detiene la matriz ante
un fallo. Los casos gráficos son opt-in y siempre requieren revisión visual.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import signal
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from collections import Counter
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Any


@dataclass(frozen=True)
class CaseSpec:
    id: str
    description: str
    kind: str
    timeout: int = 180
    frames: int = 0
    visual: bool = False


@dataclass
class Context:
    original_root: Path
    reference_root: Path
    game_dir: Path
    old_game_dir: Path
    assets_dir: Path
    output_dir: Path
    config_dir: Path
    dotnet: str
    display: str | None
    mods_dir: Path | None
    timeout: int | None


FATAL_MARKERS = (
    "System.MissingMethodException",
    "System.NullReferenceException",
    "Critical error in root",
    "Root level exception",
    "Unhandled exception",
    "FAILED:",
)


def case_specs() -> list[CaseSpec]:
    return [
        CaseSpec(
            "phase6-inline",
            "Phase6 inline: GameObjects, GUI/TextFocus, jobs, shaders, texturas, BC7 y DDS",
            "phase6",
        ),
        CaseSpec(
            "phase6-async",
            "Phase6 async opt-in: jobs asíncronos y las mismas regresiones",
            "phase6-async",
            timeout=240,
        ),
        CaseSpec(
            "host-headless-1",
            "Host headless de 1 frame: compatibilidad, startup y ciclo de vida",
            "headless",
            frames=1,
        ),
        CaseSpec(
            "host-headless-3",
            "Host headless de 3 frames: startup, update y ausencia de missing",
            "headless",
            frames=3,
        ),
        CaseSpec(
            "compat-rev1065",
            "Compatibilidad estricta de rev1065 con la misma huella y assets",
            "compat-ok",
        ),
        CaseSpec(
            "compat-rev893-reject",
            "Rechazo negativo de rev893; no se usa como baseline de ejecución",
            "compat-unsupported",
        ),
        CaseSpec(
            "extractor-verify",
            "Extractor: verificación real del manifiesto y de los assets rev1065",
            "extract-verify",
        ),
        CaseSpec(
            "extractor-error",
            "Extractor: error visible y código nonzero para una carpeta inexistente",
            "extract-error",
        ),
        CaseSpec(
            "opengl-gltest",
            "OpenGL real: creación de contexto y dibujo; requiere revisar la ventana",
            "gltest",
            timeout=90,
            visual=True,
        ),
        CaseSpec(
            "opengl-startup",
            "OpenGL real: startup del host; timeout controlado y revisión visual obligatoria",
            "startup",
            timeout=45,
            visual=True,
        ),
        CaseSpec(
            "mods-isolated",
            "Mods copiados a runtimes aislados; opcional y sin tocar las instalaciones",
            "mods",
            timeout=300,
        ),
    ]


def parse_args() -> argparse.Namespace:
    script_root = Path(__file__).resolve().parents[2]
    default_reference = Path(
        os.environ.get("OPTIMIZERGL_REFERENCE_ROOT", "/home/nahuel/Escritorio/OptimizerGL-next")
    )
    default_game = Path(
        os.environ.get("OPTIMIZERGL_GAME_DIR", "/home/nahuel/Escritorio/RimWorld Vulkan")
    )
    default_old_game = Path(
        os.environ.get(
            "OPTIMIZERGL_OLD_GAME_DIR", "/home/nahuel/Escritorio/rimworld vulkan/RimWorld"
        )
    )
    default_assets = Path(
        os.environ.get(
            "OPTIMIZERGL_ASSETS_DIR",
            str(default_reference / "data" / "rev1065" / "assets"),
        )
    )
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--original-root", type=Path, default=script_root)
    parser.add_argument("--reference-root", type=Path, default=default_reference)
    parser.add_argument("--game-dir", type=Path, default=default_game)
    parser.add_argument("--old-game-dir", type=Path, default=default_old_game)
    parser.add_argument("--assets-dir", type=Path, default=default_assets)
    parser.add_argument("--output-dir", type=Path)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", ""))
    parser.add_argument("--timeout", type=int, help="timeout por proceso en segundos")
    parser.add_argument("--display", help="display para los casos OpenGL opt-in")
    parser.add_argument("--include-visual", action="store_true")
    parser.add_argument("--include-mods", action="store_true")
    parser.add_argument("--mods-dir", type=Path, help="mods a copiar; nunca se usa el Mods del juego")
    parser.add_argument("--only", help="IDs de casos separados por comas")
    parser.add_argument("--list-cases", action="store_true")
    args = parser.parse_args()
    if args.timeout is not None and args.timeout < 1:
        parser.error("--timeout debe ser mayor que cero")
    if args.mods_dir is not None:
        args.include_mods = True
    return args


def find_dotnet(configured: str) -> str:
    if configured:
        return configured
    local = Path.home() / ".dotnet" / "dotnet"
    if local.is_file():
        return str(local)
    return shutil.which("dotnet") or "dotnet"


def make_context(args: argparse.Namespace) -> Context:
    original_root = args.original_root.expanduser().resolve()
    reference_root = args.reference_root.expanduser().resolve()
    output_dir = args.output_dir
    if output_dir is None:
        stamp = datetime.now().strftime("%Y%m%d-%H%M%S")
        output_dir = original_root / "artifacts" / "ab" / f"{stamp}-{os.getpid()}"
    output_dir = output_dir.expanduser().resolve()
    if output_dir.exists() and any(output_dir.iterdir()):
        raise ValueError(f"El directorio de salida no está vacío: {output_dir}")
    output_dir.mkdir(parents=True, exist_ok=True)
    config_dir = output_dir / "config"
    config_dir.mkdir(parents=True, exist_ok=True)
    # Ambos lados leen exactamente la misma configuración estricta de huella.
    (config_dir / "Dev").write_text("on\n", encoding="utf-8")
    return Context(
        original_root=original_root,
        reference_root=reference_root,
        game_dir=args.game_dir.expanduser().resolve(),
        old_game_dir=args.old_game_dir.expanduser().resolve(),
        assets_dir=args.assets_dir.expanduser().resolve(),
        output_dir=output_dir,
        config_dir=config_dir,
        dotnet=find_dotnet(args.dotnet),
        display=args.display or os.environ.get("DISPLAY"),
        mods_dir=args.mods_dir.expanduser().resolve() if args.mods_dir else None,
        timeout=args.timeout,
    )


def selected_cases(args: argparse.Namespace) -> list[CaseSpec]:
    specs = case_specs()
    if not args.include_visual:
        specs = [spec for spec in specs if not spec.visual]
    if not args.include_mods:
        specs = [spec for spec in specs if spec.kind != "mods"]
    if args.only:
        wanted = {item.strip() for item in args.only.split(",") if item.strip()}
        known = {spec.id for spec in case_specs()}
        unknown = wanted - known
        if unknown:
            raise ValueError(f"IDs de casos desconocidos: {', '.join(sorted(unknown))}")
        specs = [spec for spec in specs if spec.id in wanted]
    return specs


def binary_for(spec: CaseSpec, root: Path) -> Path:
    if spec.kind in ("phase6", "phase6-async"):
        return root / "tests" / "Phase6.RegressionTests" / "bin" / "Release" / "net10.0" / "Phase6.RegressionTests.dll"
    if spec.kind in ("extract-verify", "extract-error"):
        return root / "tools" / "AssetExtractor" / "bin" / "Release" / "net10.0" / "AssetExtractor.dll"
    return root / "src" / "RimWorld.Host" / "bin" / "Release" / "net10.0" / "OptimizerGL.dll"


def make_dirs(path: Path) -> None:
    path.mkdir(parents=True, exist_ok=True)


def side_environment(ctx: Context, side_dir: Path, spec: CaseSpec) -> dict[str, str]:
    env = os.environ.copy()
    # No heredar el LD_LIBRARY_PATH interno de Vibe: rompe GLX en algunos clientes.
    env["LD_LIBRARY_PATH"] = ""
    env["HOME"] = str(side_dir / "home")
    env["TMPDIR"] = str(side_dir / "tmp")
    env["XDG_CONFIG_HOME"] = str(side_dir / "xdg-config")
    env["XDG_CACHE_HOME"] = str(side_dir / "xdg-cache")
    env["XDG_DATA_HOME"] = str(side_dir / "xdg-data")
    env["LANG"] = "C.UTF-8"
    env["LC_ALL"] = "C.UTF-8"
    env["RIMWORLD_OPENGL_FULLSCREEN"] = "off"
    env["RIMWORLD_OPENGL_VSYNC"] = "off"
    env["RIMWORLD_OPENGL_ASYNC_JOBS"] = "on" if spec.kind == "phase6-async" else "off"
    env["RIMWORLD_OPENGL_JOB_WORKERS"] = "2"
    env["OPTIMIZERGL_PORTABLE_ROOT"] = str(ctx.config_dir)
    env["HARMONY_LOG_FILE"] = str(side_dir / "logs" / "harmony.log")
    env["HARMONY_DETOURS"] = "0"
    if ctx.display:
        env["DISPLAY"] = ctx.display
    return env


def host_command(ctx: Context, root: Path, side_dir: Path, extra: list[str]) -> list[str]:
    return [
        ctx.dotnet,
        str(binary_for(CaseSpec("host", "", "host"), root)),
        "--game-dir",
        str(ctx.game_dir),
        "--assets-dir",
        str(ctx.assets_dir),
        "--data-dir",
        str(side_dir / "data"),
        "--logs-dir",
        str(side_dir / "logs"),
        "--portable",
        "--portable-root",
        str(ctx.config_dir),
        *extra,
    ]


def read_package_id(mod_dir: Path) -> str | None:
    candidates = [mod_dir / "About" / "About.xml", mod_dir / "About.xml"]
    for candidate in candidates:
        if not candidate.is_file():
            continue
        try:
            root = ET.parse(candidate).getroot()
            for element in root.iter():
                if element.tag.split("}")[-1] == "packageId" and element.text and element.text.strip():
                    return element.text.strip()
        except (ET.ParseError, OSError):
            return None
    return None


def prepare_mod_runtime(ctx: Context, side_dir: Path) -> tuple[bool, str]:
    if ctx.mods_dir is None or not ctx.mods_dir.is_dir():
        return False, "Falta --mods-dir con carpetas de mods para el caso opcional"
    mods_destination = side_dir / "data" / "Mods"
    config_destination = side_dir / "data" / "Config"
    make_dirs(mods_destination)
    make_dirs(config_destination)
    active: list[str] = ["ludeon.rimworld"]
    copied = 0
    try:
        for source in sorted(ctx.mods_dir.iterdir(), key=lambda item: item.name):
            if not source.is_dir():
                continue
            package_id = read_package_id(source)
            if not package_id:
                continue
            destination = mods_destination / source.name
            if destination.exists():
                shutil.rmtree(destination)
            shutil.copytree(source, destination)
            active.append(package_id)
            copied += 1
    except (OSError, shutil.Error) as exception:
        return False, f"No se pudo copiar el runtime aislado de mods: {exception}"
    if copied == 0:
        return False, "No se encontraron mods con About/About.xml y packageId"
    version_file = ctx.game_dir / "Version.txt"
    version = version_file.read_text(encoding="utf-8-sig").strip() if version_file.is_file() else ""
    known = [
        "ludeon.rimworld.royalty",
        "ludeon.rimworld.ideology",
        "ludeon.rimworld.biotech",
        "ludeon.rimworld.anomaly",
        "ludeon.rimworld.odyssey",
    ]
    def items(values: list[str]) -> str:
        return "".join(f"<li>{value}</li>" for value in values)
    xml = (
        "<?xml version='1.0' encoding='utf-8'?>"
        f"<ModsConfigData><version>{version}</version>"
        f"<activeMods>{items(active)}</activeMods>"
        f"<knownExpansions>{items(known)}</knownExpansions></ModsConfigData>"
    )
    (config_destination / "ModsConfig.xml").write_text(xml, encoding="utf-8")
    return True, f"{copied} mods copiados a {mods_destination}"


def command_for(ctx: Context, root: Path, side_dir: Path, spec: CaseSpec) -> tuple[list[str], str]:
    binary = binary_for(spec, root)
    if spec.kind in ("phase6", "phase6-async"):
        args = [ctx.dotnet, str(binary)]
        if spec.kind == "phase6-async":
            args.append("--async")
        return args, ""
    if spec.kind in ("extract-verify", "extract-error"):
        if spec.kind == "extract-verify":
            return [
                ctx.dotnet,
                str(binary),
                "--game-dir",
                str(ctx.game_dir),
                "--assets-dir",
                str(ctx.assets_dir),
                "--verify",
            ], ""
        missing_game = side_dir / f"missing-game-{os.getpid()}"
        return [
            ctx.dotnet,
            str(binary),
            "--game-dir",
            str(missing_game),
            "--assets-dir",
            str(side_dir / "error-assets"),
        ], ""
    if spec.kind == "compat-unsupported":
        command = host_command(ctx, root, side_dir, ["--compat-check"])
        command[command.index(str(ctx.game_dir))] = str(ctx.old_game_dir)
        return command, ""
    if spec.kind == "compat-ok":
        return host_command(ctx, root, side_dir, ["--compat-check"]), ""
    if spec.kind == "headless":
        return host_command(
            ctx,
            root,
            side_dir,
            ["--headless", "--frames", str(spec.frames), "-noCompressAtlases"],
        ), ""
    if spec.kind == "gltest":
        return host_command(ctx, root, side_dir, ["--gltest"]), ""
    if spec.kind == "startup":
        return host_command(
            ctx,
            root,
            side_dir,
            ["--frames", "2147483647", "-noCompressAtlases"],
        ), ""
    if spec.kind == "mods":
        ready, detail = prepare_mod_runtime(ctx, side_dir)
        if not ready:
            return [], detail
        return host_command(
            ctx,
            root,
            side_dir,
            [
                "--headless",
                "--frames",
                "1",
                "--modtest",
                "--modload",
                "-savedatafolder",
                str(side_dir / "data"),
                "-noCompressAtlases",
            ],
        ), detail
    return [], f"Caso desconocido: {spec.kind}"


def tail_text(text: str, limit: int = 1600) -> str:
    lines = [line for line in text.strip().splitlines() if line.strip()]
    tail = "\n".join(lines[-8:]) if lines else "(sin salida)"
    return tail[-limit:]


def first_match(text: str, markers: tuple[str, ...]) -> str | None:
    for line in text.splitlines():
        if any(marker in line for marker in markers):
            return line.strip()
    return None


def validate(spec: CaseSpec, returncode: int | None, timed_out: bool, stdout: str, stderr: str) -> tuple[str, str]:
    combined = stdout + "\n" + stderr
    fatal = first_match(combined, FATAL_MARKERS)
    if timed_out:
        if spec.kind == "startup" and not fatal and ("[gl]" in combined or "OpenGL" in combined):
            return "manual", "Timeout controlado durante startup; revisar la ventana y los logs. No demuestra render correcto."
        return "timeout", tail_text(combined)
    if fatal:
        return "fail", fatal
    if spec.kind == "phase6" or spec.kind == "phase6-async":
        if returncode == 0 and "ALL PHASE6 CHECKS PASSED" in combined:
            return "pass", "ALL PHASE6 CHECKS PASSED"
        return "fail", tail_text(combined)
    if spec.kind == "headless":
        frame_marker = re.search(rf"^frames:\s*{spec.frames}\s*$", combined, re.MULTILINE)
        missing_marker = re.search(r"^missing:\s*0\s*$", combined, re.MULTILINE)
        if returncode == 0 and frame_marker and missing_marker:
            return "pass", f"frames={spec.frames}; missing=0"
        return "fail", tail_text(combined)
    if spec.kind == "compat-ok":
        if returncode == 0 and "[compat] ok=true" in combined:
            return "pass", first_match(combined, ("[compat] ok=true",)) or "compat.ok"
        return "fail", tail_text(combined)
    if spec.kind == "compat-unsupported":
        if returncode not in (0, None) and "compat.unsupported_version" in combined:
            return "pass", "rev893 rechazada como se esperaba"
        return "fail", tail_text(combined)
    if spec.kind == "extract-verify":
        if returncode == 0 and "verificación OK" in combined:
            return "pass", "verificación del manifiesto OK"
        return "fail", tail_text(combined)
    if spec.kind == "extract-error":
        if returncode not in (0, None) and "[extract][error]" in combined:
            return "pass", first_match(combined, ("[extract][error]",)) or "error visible"
        return "fail", tail_text(combined)
    if spec.kind == "mods":
        if returncode == 0 and "[modtest]" in combined and "[modtest][error]" not in combined:
            return "pass", "modload aislado terminó sin errores del arnés"
        return "fail", tail_text(combined)
    if spec.kind in ("gltest", "startup"):
        if returncode != 0:
            return "fail", tail_text(combined)
        return "manual", "Proceso OpenGL terminó; requiere revisión visual. No se validan píxeles por este caso."
    return "fail", f"Validación desconocida para {spec.kind}"


def skipped_result(reason: str) -> dict[str, Any]:
    return {
        "status": "skipped",
        "exit_code": None,
        "duration_seconds": 0.0,
        "detail": reason,
        "stdout_log": "",
        "stderr_log": "",
        "command": [],
    }


def run_side(ctx: Context, spec: CaseSpec, side_name: str, root: Path, case_dir: Path) -> dict[str, Any]:
    side_dir = case_dir / side_name
    for name in ("data", "logs", "home", "tmp", "xdg-config", "xdg-cache", "xdg-data"):
        make_dirs(side_dir / name)
    binary = binary_for(spec, root)
    if not binary.is_file():
        return skipped_result(f"No existe el binario Release: {binary}")
    if spec.visual and not ctx.display:
        return skipped_result("Falta DISPLAY; los casos OpenGL son opt-in y requieren un display")
    if spec.kind not in ("phase6", "phase6-async", "extract-error"):
        game_dir = ctx.old_game_dir if spec.kind == "compat-unsupported" else ctx.game_dir
        if not game_dir.is_dir():
            return skipped_result(f"No existe la carpeta de RimWorld: {game_dir}")
    if spec.kind in ("headless", "compat-ok", "extract-verify", "gltest", "startup", "mods"):
        if not ctx.assets_dir.is_dir():
            return skipped_result(f"No existe la carpeta de assets: {ctx.assets_dir}")
    command, setup_detail = command_for(ctx, root, side_dir, spec)
    if not command:
        return skipped_result(setup_detail or "No se pudo construir el comando")
    env = side_environment(ctx, side_dir, spec)
    (case_dir / f"{side_name}-command.json").write_text(
        json.dumps(command, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    stdout_path = side_dir / "stdout.log"
    stderr_path = side_dir / "stderr.log"
    started = time.monotonic()
    returncode: int | None = None
    timed_out = False
    stdout = ""
    stderr = ""
    try:
        process = subprocess.Popen(
            command,
            cwd=root,
            env=env,
            stdin=subprocess.DEVNULL,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            encoding="utf-8",
            errors="replace",
            start_new_session=True,
        )
        try:
            stdout, stderr = process.communicate(timeout=ctx.timeout or spec.timeout)
            returncode = process.returncode
        except subprocess.TimeoutExpired:
            timed_out = True
            try:
                os.killpg(process.pid, signal.SIGTERM)
            except (ProcessLookupError, PermissionError):
                process.kill()
            try:
                stdout, stderr = process.communicate(timeout=5)
            except subprocess.TimeoutExpired:
                try:
                    os.killpg(process.pid, signal.SIGKILL)
                except (ProcessLookupError, PermissionError):
                    process.kill()
                stdout, stderr = process.communicate()
            returncode = process.returncode
    except (OSError, subprocess.SubprocessError) as exception:
        stderr = str(exception)
        returncode = None
    duration = time.monotonic() - started
    stdout_path.write_text(stdout, encoding="utf-8")
    stderr_path.write_text(stderr, encoding="utf-8")
    status, detail = validate(spec, returncode, timed_out, stdout, stderr)
    if setup_detail:
        detail = setup_detail + " | " + detail
    if spec.kind == "mods" and not timed_out and returncode == 0:
        original_mods = str(ctx.game_dir / "Mods")
        combined = stdout + "\n" + stderr
        if f"root={original_mods}" in combined:
            status = "fail"
            detail = "Se detectó una carga desde el Mods original; el caso aislado no es válido"
    return {
        "status": status,
        "exit_code": returncode,
        "duration_seconds": round(duration, 3),
        "detail": detail,
        "stdout_log": str(stdout_path),
        "stderr_log": str(stderr_path),
        "command": command,
        "output_tail": tail_text(stdout + "\n" + stderr),
    }


def comparison(original: dict[str, Any], reference: dict[str, Any]) -> str:
    left = original["status"]
    right = reference["status"]
    if left == "pass" and right == "pass":
        return "match"
    if left == right:
        return "both-" + left
    return "different"


def failed_side(exception: Exception) -> dict[str, Any]:
    return {
        "status": "fail",
        "exit_code": None,
        "duration_seconds": 0.0,
        "detail": f"Error del runner antes o durante la ejecución: {exception}",
        "stdout_log": "",
        "stderr_log": "",
        "command": [],
    }


def run_case(ctx: Context, spec: CaseSpec) -> dict[str, Any]:
    case_dir = ctx.output_dir / "cases" / spec.id
    make_dirs(case_dir)
    try:
        original = run_side(ctx, spec, "original", ctx.original_root, case_dir)
    except Exception as exception:
        original = failed_side(exception)
    try:
        reference = run_side(ctx, spec, "reference", ctx.reference_root, case_dir)
    except Exception as exception:
        reference = failed_side(exception)
    result = {
        "id": spec.id,
        "description": spec.description,
        "kind": spec.kind,
        "requires_visual_review": spec.visual,
        "comparison": comparison(original, reference),
        "original": original,
        "reference": reference,
    }
    (case_dir / "result.json").write_text(
        json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    print(
        f"[{spec.id}] original={original['status']} reference={reference['status']} "
        f"comparison={result['comparison']}",
        flush=True,
    )
    return result


def case_status(case: dict[str, Any]) -> str:
    statuses = [case["original"]["status"], case["reference"]["status"]]
    if "fail" in statuses:
        return "fail"
    if "timeout" in statuses:
        return "timeout"
    if "manual" in statuses:
        return "manual"
    if "skipped" in statuses:
        return "skipped"
    if statuses == ["pass", "pass"]:
        return "pass"
    return "different"


def write_reports(ctx: Context, cases: list[dict[str, Any]]) -> dict[str, int]:
    counts = Counter(case_status(case) for case in cases)
    side_counts = Counter(
        side["status"]
        for case in cases
        for side in (case["original"], case["reference"])
    )
    report = {
        "generated_utc": datetime.now(timezone.utc).isoformat(),
        "original_root": str(ctx.original_root),
        "reference_root": str(ctx.reference_root),
        "game_dir": str(ctx.game_dir),
        "assets_dir": str(ctx.assets_dir),
        "dotnet": ctx.dotnet,
        "cases": cases,
        "summary": {
            "cases": len(cases),
            "case_status": dict(sorted(counts.items())),
            "side_status": dict(sorted(side_counts.items())),
        },
    }
    (ctx.output_dir / "report.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    lines = [
        "# Reporte A/B OpenGL",
        "",
        f"- Original: `{ctx.original_root}`",
        f"- Referencia: `{ctx.reference_root}`",
        f"- Juego: `{ctx.game_dir}`",
        f"- Assets compartidos: `{ctx.assets_dir}`",
        "",
        "`manual` no es un pase visual: requiere revisión de la ventana o de los logs.",
        "",
        "| Caso | Original | Referencia | Comparación | Revisión visual |",
        "|---|---|---|---|---|",
    ]
    for case in cases:
        lines.append(
            f"| {case['id']} | {case['original']['status']} | {case['reference']['status']} "
            f"| {case['comparison']} | {'sí' if case['requires_visual_review'] else 'no'} |"
        )
    lines.extend(["", "## Detalle", ""])
    for case in cases:
        lines.append(f"### {case['id']}")
        lines.append(case["description"])
        lines.append("")
        for side_name in ("original", "reference"):
            side = case[side_name]
            lines.append(
                f"- **{side_name}**: {side['status']} (rc={side['exit_code']}) — {side['detail']}"
            )
            if side.get("stdout_log"):
                lines.append(f"  - stdout: `{side['stdout_log']}`")
            if side.get("stderr_log"):
                lines.append(f"  - stderr: `{side['stderr_log']}`")
        lines.append("")
    (ctx.output_dir / "report.md").write_text("\n".join(lines), encoding="utf-8")
    tsv_lines = [
        "case\toriginal\treference\tcomparison\trequires_visual_review\toriginal_log\treference_log"
    ]
    for case in cases:
        tsv_lines.append(
            "\t".join(
                [
                    case["id"],
                    case["original"]["status"],
                    case["reference"]["status"],
                    case["comparison"],
                    "yes" if case["requires_visual_review"] else "no",
                    case["original"].get("stdout_log", ""),
                    case["reference"].get("stdout_log", ""),
                ]
            )
        )
    (ctx.output_dir / "report.tsv").write_text("\n".join(tsv_lines) + "\n", encoding="utf-8")
    return counts


def main() -> int:
    args = parse_args()
    if args.list_cases:
        for spec in case_specs():
            optional = "visual opt-in" if spec.visual else "mods opt-in" if spec.kind == "mods" else "automático"
            print(f"{spec.id}\t{optional}\t{spec.description}")
        return 0
    try:
        ctx = make_context(args)
        specs = selected_cases(args)
        if not specs:
            raise ValueError("No hay casos seleccionados")
        print(f"A/B OpenGL: {ctx.output_dir}", flush=True)
        cases = [run_case(ctx, spec) for spec in specs]
        counts = write_reports(ctx, cases)
        print(f"Reporte: {ctx.output_dir / 'report.md'}", flush=True)
        print(f"Resumen: {dict(counts)}", flush=True)
        if counts.get("fail", 0) or counts.get("timeout", 0):
            return 1
        if counts.get("pass", 0) != len(cases):
            return 2
        return 0
    except (OSError, ValueError) as exception:
        print(f"error: {exception}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
