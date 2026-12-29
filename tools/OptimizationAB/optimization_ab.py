#!/usr/bin/env python3
"""Compara optimizaciones del motor contra el baseline todo apagado.

Por cada perfil ejecuta Phase6 (inline y async), el selftest del launcher y una
partida automática en Play con captura PNG. Genera report.json/report.md y
compara FPS, ms, draw calls, errores de log y píxeles contra el baseline.
"""
from __future__ import annotations

import argparse
import csv
import json
import math
import os
import re
import shutil
import statistics
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

try:
    from PIL import Image, ImageChops
except Exception:
    Image = None
    ImageChops = None

try:
    import numpy as np
    from scipy.ndimage import uniform_filter
except Exception:
    np = None
    uniform_filter = None


CONFIG_KEYS = [
    "atlasCompression",
    "bc7AtlasEncode",
    "gpuAtlasBlits",
    "asyncJobs",
    "plantBatching",
    "cutoutBatching",
    "terrainBatching",
    "plantAlpha0",
    "starsAlphaDiscard",
    "starsMip",
    "terrainLandEarly",
    "additiveAlpha",
    "shaderFamilyMap",
    "renderThread",
    "terrainBake",
    "lightOverlayBake",
    "bakeTiles",
    "worldBatch",
    "terrainCellCulling",
    "plantQuadOnly",
    "shadowOrder",
    "skipClouds",
    "skipStars",
    "deferSkybox",
    "worldCull",
    "worldShaderFast",
    "worldShaderSpecialized",
    "mapShaderSpecialization",
]

DEPENDENCIES = {
    "bc7AtlasEncode": ["atlasCompression"],
    "gpuAtlasBlits": ["atlasCompression"],
    "bakeTiles": ["terrainBake", "lightOverlayBake"],
    "plantBatching": ["mapShaderSpecialization"],
    "lightOverlayBake": [],
    "terrainBake": [],
}

FATAL_MARKERS = (
    "System.MissingMethodException",
    "System.NullReferenceException",
    "Critical error in root",
    "Root level exception",
    "Unhandled exception",
    "FAILED:",
    "[compat][error]",
)


def env_for_config(config: dict[str, bool]) -> dict[str, str]:
    def on_off(value: bool) -> str:
        return "on" if value else "off"

    def one_zero(value: bool) -> str:
        return "1" if value else "0"

    return {
        "RIMWORLD_OPENGL_ASYNC_JOBS": on_off(config["asyncJobs"]),
        "RIMWORLD_OPENGL_JOB_WORKERS": "2",
        "RIMWORLD_OPENGL_BC7_ATLAS_ENCODE": on_off(config["bc7AtlasEncode"]),
        "RIMWORLD_OPENGL_GPU_ATLAS": on_off(config["gpuAtlasBlits"]),
        "RIMWORLD_OPENGL_BATCH_PLANTS": on_off(config["plantBatching"]),
        "RIMWORLD_OPENGL_BATCH_CUTOUTS": on_off(config["cutoutBatching"]),
        "RIMWORLD_OPENGL_BATCH_TERRAIN": on_off(config["terrainBatching"]),
        "RIMWORLD_OPENGL_PLANT_ALPHA0": on_off(config["plantAlpha0"]),
        "RIMWORLD_OPENGL_STARS_ALPHA_DISCARD": on_off(config["starsAlphaDiscard"]),
        "RIMWORLD_OPENGL_STARS_MIP": on_off(config["starsMip"]),
        "RIMWORLD_OPENGL_TERRAIN_LAND_EARLY": on_off(config["terrainLandEarly"]),
        "RIMWORLD_OPENGL_ADDITIVE_ALPHA": on_off(config["additiveAlpha"]),
        "RIMWORLD_OPENGL_SHADER_FAMILY_MAP": on_off(config["shaderFamilyMap"]),
        "RIMWORLD_OPENGL_MESH_BUFFER_MODE": "subdata",
        "RIMWORLD_OPENGL_RENDER_THREAD": one_zero(config["renderThread"]),
        "RIMWORLD_OPENGL_BAKE_TERRAIN": on_off(config["terrainBake"]),
        "RIMWORLD_OPENGL_BAKE_LIGHTOVERLAY": on_off(config["lightOverlayBake"]),
        "RIMWORLD_OPENGL_BAKE_TILES": on_off(config["bakeTiles"]),
        "RIMWORLD_OPENGL_BATCH_WORLD": on_off(config["worldBatch"]),
        "RIMWORLD_OPENGL_TERRAIN_CELL_CULLING": one_zero(config["terrainCellCulling"]),
        "RIMWORLD_OPENGL_PLANT_QUAD_ONLY": one_zero(config["plantQuadOnly"]),
        "RIMWORLD_OPENGL_SHADOW_ORDER": on_off(config["shadowOrder"]),
        "RIMWORLD_OPENGL_SKIP_CLOUDS": on_off(config["skipClouds"]),
        "RIMWORLD_OPENGL_SKIP_STARS": one_zero(config["skipStars"]),
        "RIMWORLD_OPENGL_DEFER_SKYBOX": on_off(config["deferSkybox"]),
        "RIMWORLD_OPENGL_WORLD_CULL": on_off(config["worldCull"]),
        "RIMWORLD_OPENGL_WORLD_SHADER_FAST": on_off(config["worldShaderFast"]),
        "RIMWORLD_OPENGL_WORLD_SHADER_SPECIALIZED": on_off(config["worldShaderSpecialized"]),
        "RIMWORLD_OPENGL_TERRAIN_MODE21_SHADER": on_off(config["mapShaderSpecialization"]),
        "RIMWORLD_OPENGL_TERRAIN_MODE25_SHADER": on_off(config["mapShaderSpecialization"]),
        "RIMWORLD_OPENGL_TERRAIN_MODE26_SHADER": on_off(config["mapShaderSpecialization"]),
        "RIMWORLD_OPENGL_TERRAIN_MODE29_SHADER": on_off(config["mapShaderSpecialization"]),
        "RIMWORLD_OPENGL_TERRAIN_MODE32_SHADER": on_off(config["mapShaderSpecialization"]),
        "RIMWORLD_OPENGL_CUTOUTPLANT_SHADER": on_off(config["mapShaderSpecialization"]),
        "RIMWORLD_OPENGL_CUTOUTPLANT_NOFALL_SHADER": on_off(config["mapShaderSpecialization"]),
    }


def baseline_config() -> dict[str, bool]:
    return {key: False for key in CONFIG_KEYS}


def build_profiles(names: list[str]) -> dict[str, dict[str, bool]]:
    profiles: dict[str, dict[str, bool]] = {"baseline": baseline_config()}
    for key in CONFIG_KEYS:
        profile = baseline_config()
        for dep in DEPENDENCIES.get(key, []):
            profile[dep] = True
        profile[key] = True
        profiles[key] = profile
    if "all" in names:
        selected = list(profiles.keys())
    else:
        selected = []
        for name in names:
            if name not in profiles:
                raise SystemExit(f"perfil desconocido: {name}. Disponibles: {', '.join(profiles)}")
            if name not in selected:
                selected.append(name)
        if "baseline" not in selected:
            selected.insert(0, "baseline")
    return {name: profiles[name] for name in selected}


def find_dotnet(configured: str) -> str:
    if configured:
        return configured
    local = Path.home() / ".dotnet" / "dotnet"
    if local.is_file():
        return str(local)
    return shutil.which("dotnet") or "dotnet"


def find_engine(root: Path, configured: str | None) -> Path:
    if configured:
        return Path(configured)
    candidates = [
        root / "src/RimWorld.Host/bin/Release/net10.0/OptimizerGL",
        root / "src/RimWorld.Host/bin/Release/net10.0/linux-x64/OptimizerGL",
        Path.home() / ".local/share/OptimizerGL/data/runtime/engine/OptimizerGL",
    ]
    for candidate in candidates:
        if candidate.is_file():
            return candidate
    raise SystemExit("no se encontró el motor compilado; compilá con scripts/build.sh o pasá --engine")


def prepare_data_dir(base_data: Path, save_name: str, target: Path, width: int, height: int) -> None:
    config_dir = target / "Config"
    saves_dir = target / "Saves"
    config_dir.mkdir(parents=True, exist_ok=True)
    saves_dir.mkdir(parents=True, exist_ok=True)
    prefs_src = base_data / "Config/Prefs.xml"
    if not prefs_src.is_file():
        raise SystemExit(f"no existe {prefs_src}")
    tree = ET.parse(prefs_src)
    root = tree.getroot()
    values = {
        "screenWidth": str(width),
        "screenHeight": str(height),
        "fullscreen": "False",
        "devMode": "True",
        "pauseOnLoad": "True",
        "openLogOnWarnings": "False",
        "pauseOnError": "False",
        "plantWindSway": "False",
        "showRealtimeClock": "False",
    }
    for key, value in values.items():
        node = root.find(key)
        if node is None:
            node = ET.SubElement(root, key)
        node.text = value
    tree.write(config_dir / "Prefs.xml", encoding="utf-8", xml_declaration=True)
    for name in ("ModsConfig.xml", "KeyPrefs.xml"):
        source = base_data / "Config" / name
        if source.is_file():
            shutil.copy2(source, config_dir / name)
    save_src = base_data / "Saves" / save_name
    if not save_src.is_file():
        raise SystemExit(f"no existe el guardado {save_src}")
    shutil.copy2(save_src, saves_dir / "autostart.rws")


def run_process(command: list[str], env: dict[str, str], cwd: Path, timeout: int) -> tuple[int, str, str, bool, float]:
    start = time.monotonic()
    try:
        completed = subprocess.run(
            command,
            cwd=str(cwd),
            env=env,
            capture_output=True,
            text=True,
            timeout=timeout,
        )
        return completed.returncode, completed.stdout, completed.stderr, False, time.monotonic() - start
    except subprocess.TimeoutExpired as exc:
        stdout = exc.stdout.decode() if isinstance(exc.stdout, bytes) else (exc.stdout or "")
        stderr = exc.stderr.decode() if isinstance(exc.stderr, bytes) else (exc.stderr or "")
        return -1, stdout, stderr, True, time.monotonic() - start


def build_projects(root: Path, dotnet: str, game_dir: Path, output_dir: Path, timeout: int) -> bool:
    env = dict(os.environ)
    env["DOTNET_ROOT"] = str(Path(dotnet).resolve().parent)
    projects = [
        ("host", root / "src/RimWorld.Host/RimWorld.Host.csproj", True),
        ("phase6", root / "tests/Phase6.RegressionTests/Phase6.RegressionTests.csproj", True),
        ("extractor", root / "tools/AssetExtractor/AssetExtractor.csproj", False),
        ("launcher", root / "launcher/OptimizerGL.Launcher/OptimizerGL.Launcher.csproj", False),
    ]
    for name, project, use_game_dir in projects:
        command = [dotnet, "build", str(project), "-c", "Release"]
        if use_game_dir:
            command.append(f"-p:GameDir={game_dir.resolve()}")
        code, out, err, timed_out, elapsed = run_process(command, env, root, timeout)
        (output_dir / f"build-{name}.log").write_text(out + err, encoding="utf-8")
        if code != 0 or timed_out:
            print(f"[opt-ab] build {name} falló; revisá {output_dir / f'build-{name}.log'}")
            return False
    return True


def run_tests(root: Path, dotnet: str, env: dict[str, str], case_dir: Path, timeout: int) -> dict[str, Any]:
    result: dict[str, Any] = {}
    phase6_dll = root / "tests/Phase6.RegressionTests/bin/Release/net10.0/Phase6.RegressionTests.dll"
    launcher_dll = root / "launcher/OptimizerGL.Launcher/bin/Release/net10.0/OptimizerGLLauncher.dll"
    if phase6_dll.is_file():
        code, out, err, timed_out, elapsed = run_process([dotnet, str(phase6_dll)], env, root, timeout)
        (case_dir / "phase6-inline.log").write_text(out + err, encoding="utf-8")
        result["phase6_inline"] = {
            "ok": code == 0 and not timed_out and "ALL PHASE6 CHECKS PASSED" in out,
            "exit": code,
            "timeout": timed_out,
            "seconds": round(elapsed, 2),
        }
        async_env = dict(env)
        async_env["RIMWORLD_OPENGL_ASYNC_JOBS"] = "on"
        async_env["RIMWORLD_OPENGL_JOB_WORKERS"] = "2"
        code, out, err, timed_out, elapsed = run_process([dotnet, str(phase6_dll), "--async"], async_env, root, timeout)
        (case_dir / "phase6-async.log").write_text(out + err, encoding="utf-8")
        result["phase6_async"] = {
            "ok": code == 0 and not timed_out and "ALL PHASE6 CHECKS PASSED" in out,
            "exit": code,
            "timeout": timed_out,
            "seconds": round(elapsed, 2),
        }
    else:
        result["phase6_inline"] = {"ok": False, "error": "falta compilar Phase6.RegressionTests"}
        result["phase6_async"] = {"ok": False, "error": "falta compilar Phase6.RegressionTests"}
    if launcher_dll.is_file():
        code, out, err, timed_out, elapsed = run_process([dotnet, str(launcher_dll), "--selftest"], env, root, timeout)
        (case_dir / "selftest.log").write_text(out + err, encoding="utf-8")
        result["selftest"] = {
            "ok": code == 0 and not timed_out and "selftest ok" in out,
            "exit": code,
            "timeout": timed_out,
            "seconds": round(elapsed, 2),
        }
    else:
        result["selftest"] = {"ok": False, "error": "falta compilar OptimizerGL.Launcher"}
    return result


def parse_perf(logs_dir: Path) -> tuple[dict[str, Any], int]:
    files = sorted(logs_dir.glob("performance-*.tsv"), key=lambda p: p.stat().st_mtime)
    if not files:
        return {}, 0
    with files[-1].open(encoding="utf-8") as handle:
        rows = list(csv.DictReader(handle, delimiter="\t"))

    def steady_play(row: dict[str, str]) -> bool:
        if row.get("scene") != "Play":
            return False
        try:
            return float(row.get("map_camera_ortho_size") or 0) > 0 and float(row.get("mesh_queue_items_per_frame") or 0) > 10
        except (TypeError, ValueError):
            return False

    def item_count(row: dict[str, str]) -> float:
        try:
            return float(row.get("mesh_queue_items_per_frame") or 0)
        except (TypeError, ValueError):
            return 0.0

    play_rows = [row for row in rows if steady_play(row) and item_count(row) > 100]
    if not play_rows:
        play_rows = [row for row in rows if steady_play(row)]
    if not play_rows:
        play_rows = [row for row in rows if row.get("scene") == "Play"]
    if not play_rows:
        return {}, 0
    analysis_rows = play_rows[1:] if len(play_rows) > 1 else play_rows

    def values(key: str) -> list[float]:
        result = []
        for row in analysis_rows:
            try:
                value = float(row.get(key) or 0)
            except (TypeError, ValueError):
                continue
            if math.isfinite(value):
                result.append(value)
        return result

    def median_of(key: str) -> float:
        vals = values(key)
        return round(statistics.median(vals), 3) if vals else 0.0

    def iqr_of(key: str) -> float:
        vals = sorted(values(key))
        if not vals:
            return 0.0

        def percentile(q: float) -> float:
            position = (len(vals) - 1) * q
            lower = math.floor(position)
            upper = math.ceil(position)
            if lower == upper:
                return vals[lower]
            fraction = position - lower
            return vals[lower] * (1.0 - fraction) + vals[upper] * fraction

        return round(percentile(0.75) - percentile(0.25), 3)

    metrics = {
        "samples": len(analysis_rows),
        "raw_samples": len(play_rows),
        "warmup_discarded": len(play_rows) - len(analysis_rows),
        "fps": median_of("fps"),
        "fps_iqr": iqr_of("fps"),
        "frame_avg_ms": median_of("frame_avg_ms"),
        "frame_avg_ms_iqr": iqr_of("frame_avg_ms"),
        "gpu_frame_avg_ms": median_of("gpu_frame_avg_ms"),
        "gpu_frame_avg_ms_iqr": iqr_of("gpu_frame_avg_ms"),
        "mesh_queue_items_per_frame": median_of("mesh_queue_items_per_frame"),
        "mesh_gl_draw_calls_per_frame": median_of("mesh_gl_draw_calls_per_frame"),
        "mesh_flush_avg_ms": median_of("mesh_flush_avg_ms"),
        "mesh_buffers_avg_ms": median_of("mesh_buffers_avg_ms"),
        "mesh_draw_submit_avg_ms": median_of("mesh_draw_submit_avg_ms"),
        "enqueue_avg_ms": median_of("enqueue_avg_ms"),
        "phase_game_update_avg_ms": median_of("phase_game_update_avg_ms"),
        "phase_present_wait_avg_ms": median_of("phase_present_wait_avg_ms"),
        "mesh_program_switches_per_frame": median_of("mesh_program_switches_per_frame"),
        "mesh_triangles_per_frame": median_of("mesh_triangles_per_frame"),
        "ui_engine_avg_ms": median_of("ui_engine_avg_ms"),
        "map_camera_ortho_size": median_of("map_camera_ortho_size"),
    }
    return metrics, len(analysis_rows)


def scan_log(log_path: Path) -> dict[str, Any]:
    if not log_path.is_file():
        return {"exists": False, "fatal": [], "gamelog_errors": 0, "missing": 0}
    text = log_path.read_text(encoding="utf-8", errors="replace")
    fatal: list[str] = []
    for marker in FATAL_MARKERS:
        count = text.count(marker)
        if count:
            fatal.append(f"{marker} x{count}")
    gamelog_errors = len(re.findall(r"\[gamelog-error\]", text))
    exceptions = len(re.findall(r"\[EXCEPTION\]|Exception:", text))
    missing = len(re.findall(r"\[missing\]", text))
    return {
        "exists": True,
        "fatal": fatal,
        "gamelog_errors": gamelog_errors,
        "exceptions": exceptions,
        "missing": missing,
    }


def compare_images(base_path: Path, variant_path: Path, diff_path: Path) -> dict[str, Any]:
    if Image is None:
        return {"available": False, "error": "PIL no disponible"}
    if not base_path.is_file() or not variant_path.is_file():
        return {"available": False, "error": "falta captura PNG"}
    try:
        base = Image.open(base_path).convert("RGB")
        variant = Image.open(variant_path).convert("RGB")
        if base.size != variant.size:
            return {"available": True, "size_mismatch": True, "base": base.size, "variant": variant.size}
        diff = ImageChops.difference(base, variant)
        diff.save(diff_path)
        diff_8x_path = diff_path.with_name("diff_8x.png")
        diff_8x = diff.point(lambda value: min(255, value * 8))
        diff_8x.save(diff_8x_path)
        comparison_path = diff_path.with_name("comparison.png")
        comparison = Image.new("RGB", (base.width * 3, base.height))
        comparison.paste(base, (0, 0))
        comparison.paste(variant, (base.width, 0))
        comparison.paste(diff_8x, (base.width * 2, 0))
        comparison.save(comparison_path)
        histogram = diff.histogram()
        total = base.size[0] * base.size[1]
        changed_gt8 = 0
        changed_gt2 = 0
        abs_sum = 0
        squared_sum = 0
        max_diff = 0
        for channel in range(3):
            channel_hist = histogram[channel * 256:(channel + 1) * 256]
            for value, count in enumerate(channel_hist):
                abs_sum += value * count
                squared_sum += value * value * count
                if count and value > max_diff:
                    max_diff = value
        gray_hist = diff.convert("L").histogram()
        for value, count in enumerate(gray_hist):
            if value > 8:
                changed_gt8 += count
            if value > 2:
                changed_gt2 += count
        mean_abs = abs_sum / max(1, total * 3)
        mse = squared_sum / max(1, total * 3)
        psnr_db = None if mse == 0 else round(20.0 * math.log10(255.0 / math.sqrt(mse)), 3)
        ssim = None
        if np is not None and uniform_filter is not None:
            base_gray = np.asarray(base.convert("L"), dtype=np.float32) / 255.0
            variant_gray = np.asarray(variant.convert("L"), dtype=np.float32) / 255.0
            mu_base = uniform_filter(base_gray, size=7)
            mu_variant = uniform_filter(variant_gray, size=7)
            sigma_base = uniform_filter(base_gray * base_gray, size=7) - mu_base * mu_base
            sigma_variant = uniform_filter(variant_gray * variant_gray, size=7) - mu_variant * mu_variant
            covariance = uniform_filter(base_gray * variant_gray, size=7) - mu_base * mu_variant
            c1 = 0.01 ** 2
            c2 = 0.03 ** 2
            ssim_map = ((2.0 * mu_base * mu_variant + c1) * (2.0 * covariance + c2)) / (
                (mu_base * mu_base + mu_variant * mu_variant + c1)
                * (sigma_base + sigma_variant + c2)
            )
            ssim = round(float(np.mean(ssim_map)), 6)
        return {
            "available": True,
            "mean_abs_diff": round(mean_abs, 4),
            "changed_pct_gt2": round(100.0 * changed_gt2 / max(1, total), 4),
            "changed_pct_gt8": round(100.0 * changed_gt8 / max(1, total), 4),
            "max_channel_diff": max_diff,
            "psnr_db": psnr_db,
            "ssim": ssim,
            "diff_8x": diff_8x_path.is_file(),
            "comparison": comparison_path.is_file(),
            "identical": max_diff == 0,
        }
    except Exception as exc:
        return {"available": False, "error": str(exc)}


def run_profile(
    name: str,
    config: dict[str, bool],
    args: argparse.Namespace,
    root: Path,
    dotnet: str,
    engine: Path,
    output_dir: Path,
) -> dict[str, Any]:
    case_dir = output_dir / "cases" / name
    logs_dir = case_dir / "logs"
    data_dir = case_dir / "data"
    logs_dir.mkdir(parents=True, exist_ok=True)
    env = dict(os.environ)
    env.update(env_for_config(config))
    env["RIMWORLD_OPENGL_REFERENCE"] = "0"
    env["DISPLAY"] = args.display or env.get("DISPLAY", ":0.0")
    env["DOTNET_ROOT"] = str(Path(dotnet).resolve().parent)
    env["RIMWORLD_OPENGL_VSYNC"] = "off"
    env["RIMWORLD_OPENGL_FULLSCREEN"] = "off"
    print(f"[opt-ab] {name}: tests")
    tests = run_tests(root, dotnet, env, case_dir, args.test_timeout)
    game: dict[str, Any] = {}
    perf: dict[str, float] = {}
    scan: dict[str, Any] = {}
    screenshot = case_dir / "screenshot.png"
    if args.tests_only:
        game = {"skipped": True}
    else:
        print(f"[opt-ab] {name}: juego")
        prepare_data_dir(args.base_data, args.save, data_dir, args.width, args.height)
        command = [
            str(engine),
            "--game-dir", str(args.game_dir),
            "--assets-dir", str(args.assets_dir),
            "--data-dir", str(data_dir),
            "--logs-dir", str(logs_dir),
            "--frames", "2147483647",
            "--stop-after-play", str(args.seconds),
            "--screenshot", str(screenshot),
        ]
        if not config["atlasCompression"]:
            command.append("-noCompressAtlases")
        code, out, err, timed_out, elapsed = run_process(command, env, root, args.game_timeout)
        (case_dir / "stdout.log").write_text(out, encoding="utf-8")
        (case_dir / "stderr.log").write_text(err, encoding="utf-8")
        perf, sample_count = parse_perf(logs_dir)
        scan = scan_log(logs_dir / "runtime.log")
        game = {
            "exit": code,
            "timeout": timed_out,
            "seconds": round(elapsed, 2),
            "perf_samples": sample_count,
            "screenshot": screenshot.is_file(),
        }
    return {
        "name": name,
        "config": config,
        "tests": tests,
        "game": game,
        "perf": perf,
        "log": scan,
    }


def tests_ok(result: dict[str, Any]) -> bool:
    tests = result.get("tests", {})
    return all(tests.get(key, {}).get("ok", False) for key in ("phase6_inline", "phase6_async", "selftest"))


def write_report(output_dir: Path, results: list[dict[str, Any]], args: argparse.Namespace) -> int:
    output_dir.mkdir(parents=True, exist_ok=True)
    baseline = next((item for item in results if item["name"] == "baseline"), results[0])
    base_perf = baseline.get("perf", {})
    base_log = baseline.get("log", {})
    base_shot = output_dir / "cases/baseline/screenshot.png"
    rows = []
    for result in results:
        name = result["name"]
        shot = output_dir / "cases" / name / "screenshot.png"
        visual = {"available": False, "skipped": True}
        if not args.tests_only:
            if name == "baseline":
                if shot.is_file():
                    visual = compare_images(base_shot, base_shot, output_dir / "cases" / name / "diff.png")
                else:
                    visual = {"available": False, "identical": False, "error": "falta captura PNG"}
            else:
                visual = compare_images(base_shot, shot, output_dir / "cases" / name / "diff.png")
        perf = result.get("perf", {})
        delta = {}
        for key in ("fps", "frame_avg_ms", "gpu_frame_avg_ms", "mesh_flush_avg_ms", "mesh_buffers_avg_ms", "mesh_gl_draw_calls_per_frame", "mesh_program_switches_per_frame", "phase_game_update_avg_ms"):
            if key in perf and key in base_perf and base_perf[key]:
                delta[key] = round(perf[key] - base_perf[key], 3)
        log = result.get("log", {})
        new_errors = []
        if name != "baseline" and log.get("exists") and base_log.get("exists"):
            if log.get("gamelog_errors", 0) > base_log.get("gamelog_errors", 0):
                new_errors.append(f"gamelog_errors +{log.get('gamelog_errors', 0) - base_log.get('gamelog_errors', 0)}")
            if log.get("exceptions", 0) > base_log.get("exceptions", 0):
                new_errors.append(f"exceptions +{log.get('exceptions', 0) - base_log.get('exceptions', 0)}")
            if log.get("missing", 0) > base_log.get("missing", 0):
                new_errors.append(f"missing +{log.get('missing', 0) - base_log.get('missing', 0)}")
        game_ok = True
        visual_ok = True
        if not args.tests_only:
            game_info = result.get("game", {})
            game_ok = (
                game_info.get("exit") == 0
                and not game_info.get("timeout")
                and bool(game_info.get("screenshot"))
                and bool(log.get("exists"))
                and game_info.get("perf_samples", 0) >= args.min_samples
                and not log.get("fatal")
                and not new_errors
            )
            if not visual.get("available") or visual.get("size_mismatch"):
                visual_ok = False
            elif not visual.get("identical"):
                visual_ok = visual.get("changed_pct_gt8", 100.0) <= args.visual_changed_threshold and visual.get("mean_abs_diff", 999.0) <= args.visual_mean_threshold
        ok = tests_ok(result) and game_ok and visual_ok
        rows.append({
            "name": name,
            "ok": ok,
            "tests_ok": tests_ok(result),
            "game_ok": game_ok,
            "visual_ok": visual_ok,
            "tests": result.get("tests", {}),
            "game": result.get("game", {}),
            "perf": perf,
            "delta_vs_baseline": delta,
            "log": log,
            "new_errors": new_errors,
            "visual": visual,
        })
    report = {
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "args": {
            "seconds": args.seconds,
            "save": args.save,
            "width": args.width,
            "height": args.height,
            "min_samples": args.min_samples,
            "tests_only": args.tests_only,
        },
        "profiles": rows,
    }
    (output_dir / "report.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")

    lines = [
        "# A/B de optimizaciones contra baseline todo apagado",
        "",
        f"- Fecha: {report['timestamp']}",
        f"- Guardado: `{args.save}`",
        f"- Resolución: {args.width}x{args.height}",
        f"- Segundos en Play: {args.seconds}",
        "",
        "| Perfil | OK | Tests | Juego | FPS | ΔFPS | ms | Δms | GPU ms | Draws | ΔDraws | Visual diff % | Visual |",
        "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for row in rows:
        perf = row["perf"]
        delta = row["delta_vs_baseline"]
        visual = row["visual"]
        visual_pct = visual.get("changed_pct_gt8", 0.0) if visual.get("available") else 0.0
        lines.append(
            f"| {row['name']} | {'si' if row['ok'] else 'NO'} | {'si' if row['tests_ok'] else 'NO'} | "
            f"{'si' if row['game_ok'] else 'NO'} | {perf.get('fps', 0)} | {delta.get('fps', 0)} | "
            f"{perf.get('frame_avg_ms', 0)} | {delta.get('frame_avg_ms', 0)} | {perf.get('gpu_frame_avg_ms', 0)} | "
            f"{perf.get('mesh_gl_draw_calls_per_frame', 0)} | {delta.get('mesh_gl_draw_calls_per_frame', 0)} | "
            f"{visual_pct} | {'si' if row['visual_ok'] else 'NO'} |"
        )
    lines.append("")
    lines.append("| Perfil | Diff >2 % | PSNR dB | SSIM | diff_8x |")
    lines.append("|---|---:|---:|---:|---:|")
    for row in rows:
        visual = row["visual"]
        lines.append(
            f"| {row['name']} | {visual.get('changed_pct_gt2', '') if visual.get('available') else ''} | "
            f"{visual.get('psnr_db') if visual.get('psnr_db') is not None else ''} | "
            f"{visual.get('ssim') if visual.get('ssim') is not None else ''} | "
            f"{'si' if visual.get('diff_8x') else 'NO'} |"
        )
    lines.append("")
    for row in rows:
        if row["new_errors"] or row["log"].get("fatal"):
            lines.append(f"- **{row['name']}**: errores nuevos={row['new_errors']} fatales={row['log'].get('fatal')}")
    (output_dir / "report.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    with (output_dir / "report.tsv").open("w", encoding="utf-8", newline="") as handle:
        writer = csv.writer(handle, delimiter="\t")
        writer.writerow(["profile", "ok", "tests_ok", "game_ok", "visual_ok", "fps", "frame_avg_ms", "gpu_frame_avg_ms", "draws", "flush_ms", "visual_changed_pct", "visual_changed_pct_gt2", "psnr_db", "ssim", "diff_8x", "delta_fps", "delta_frame_ms"])
        for row in rows:
            perf = row["perf"]
            delta = row["delta_vs_baseline"]
            visual = row["visual"]
            writer.writerow([
                row["name"], row["ok"], row["tests_ok"], row["game_ok"], row["visual_ok"],
                perf.get("fps", 0), perf.get("frame_avg_ms", 0), perf.get("gpu_frame_avg_ms", 0),
                perf.get("mesh_gl_draw_calls_per_frame", 0), perf.get("mesh_flush_avg_ms", 0),
                visual.get("changed_pct_gt8", 0.0) if visual.get("available") else "",
                visual.get("changed_pct_gt2", "") if visual.get("available") else "",
                visual.get("psnr_db", ""), visual.get("ssim", ""),
                visual.get("diff_8x", "") if visual.get("available") else "",
                delta.get("fps", 0), delta.get("frame_avg_ms", 0),
            ])
    print(f"[opt-ab] reporte: {output_dir / 'report.md'}")
    for row in rows:
        print(f"[opt-ab] {row['name']}: ok={row['ok']} tests={row['tests_ok']} game={row['game_ok']} visual={row['visual_ok']} fps={row['perf'].get('fps', 0)} ms={row['perf'].get('frame_avg_ms', 0)} diff%={row['visual'].get('changed_pct_gt8', 0)}")
    return 0 if all(row["ok"] for row in rows) else 1


def parse_args() -> argparse.Namespace:
    root_default = Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=root_default)
    parser.add_argument("--engine", type=Path)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", ""))
    parser.add_argument("--game-dir", type=Path, default=Path(os.environ.get("OPTIMIZERGL_GAME_DIR", "/home/nahuel/Escritorio/RimWorld Vulkan")))
    parser.add_argument("--assets-dir", type=Path, default=Path(os.environ.get("OPTIMIZERGL_ASSETS_DIR", "/home/nahuel/.local/share/OptimizerGL/assets")))
    parser.add_argument("--base-data", type=Path, default=Path("/home/nahuel/.local/share/OptimizerGL/data"))
    parser.add_argument("--save", default="Recién llegados1.rws")
    parser.add_argument("--output-dir", type=Path)
    parser.add_argument("--variants", default="baseline", help="lista separada por comas o 'all'")
    parser.add_argument("--seconds", type=float, default=24.0)
    parser.add_argument("--min-samples", type=int, default=3)
    parser.add_argument("--width", type=int, default=1280)
    parser.add_argument("--height", type=int, default=720)
    parser.add_argument("--display")
    parser.add_argument("--tests-only", action="store_true")
    parser.add_argument("--no-build", action="store_true")
    parser.add_argument("--test-timeout", type=int, default=180)
    parser.add_argument("--game-timeout", type=int, default=300)
    parser.add_argument("--visual-changed-threshold", type=float, default=2.0)
    parser.add_argument("--visual-mean-threshold", type=float, default=1.5)
    args = parser.parse_args()
    if args.min_samples < 1:
        parser.error("--min-samples debe ser al menos 1")
    return args


def main() -> int:
    args = parse_args()
    root = args.root.resolve()
    dotnet = find_dotnet(args.dotnet)
    names = [name.strip() for name in args.variants.split(",") if name.strip()]
    profiles = build_profiles(names)
    stamp = datetime.now().strftime("%Y%m%d-%H%M%S")
    output_dir = (args.output_dir or (root / "artifacts" / "opt-ab" / stamp)).resolve()
    output_dir.mkdir(parents=True, exist_ok=True)
    print(f"[opt-ab] root={root}")
    print(f"[opt-ab] output={output_dir}")
    print(f"[opt-ab] perfiles={', '.join(profiles)}")
    if not args.no_build:
        print("[opt-ab] compilando proyectos")
        if not build_projects(root, dotnet, args.game_dir, output_dir, args.test_timeout):
            return 1
    engine = find_engine(root, str(args.engine) if args.engine else None)
    print(f"[opt-ab] engine={engine}")
    results = []
    for name, config in profiles.items():
        results.append(run_profile(name, config, args, root, dotnet, engine, output_dir))
    return write_report(output_dir, results, args)


if __name__ == "__main__":
    raise SystemExit(main())
