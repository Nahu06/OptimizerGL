import argparse
import csv
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import optimization_ab as ab


class OptimizationAbTests(unittest.TestCase):
    def test_plant_batching_dependency(self):
        profiles = ab.build_profiles(["plantBatching"])
        self.assertTrue(profiles["plantBatching"]["mapShaderSpecialization"])

    def test_parse_perf_discards_warmup_and_computes_iqr(self):
        fields = [
            "scene", "map_camera_ortho_size", "mesh_queue_items_per_frame",
            "fps", "frame_avg_ms", "gpu_frame_avg_ms",
        ]
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "performance-test.tsv"
            with path.open("w", encoding="utf-8", newline="") as handle:
                writer = csv.DictWriter(handle, fieldnames=fields, delimiter="\t")
                writer.writeheader()
                for value in (100.0, 110.0, 120.0, 130.0):
                    writer.writerow({
                        "scene": "Play",
                        "map_camera_ortho_size": "60",
                        "mesh_queue_items_per_frame": "2166",
                        "fps": str(1000.0 / value),
                        "frame_avg_ms": str(value),
                        "gpu_frame_avg_ms": str(value),
                    })
            metrics, samples = ab.parse_perf(Path(temp))
        self.assertEqual(samples, 3)
        self.assertEqual(metrics["raw_samples"], 4)
        self.assertEqual(metrics["warmup_discarded"], 1)
        self.assertEqual(metrics["frame_avg_ms"], 120.0)
        self.assertEqual(metrics["frame_avg_ms_iqr"], 10.0)

    @unittest.skipIf(ab.Image is None, "PIL no disponible")
    def test_compare_images_detects_identical_and_changed(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            base = ab.Image.new("RGB", (32, 24), (20, 40, 60))
            base_path = root / "base.png"
            same_path = root / "same.png"
            changed_path = root / "changed.png"
            base.save(base_path)
            base.save(same_path)
            changed = base.copy()
            changed.putpixel((4, 5), (30, 50, 70))
            changed.save(changed_path)
            same = ab.compare_images(base_path, same_path, root / "same-diff.png")
            self.assertTrue(same["available"])
            self.assertTrue(same["identical"])
            self.assertEqual(same["max_channel_diff"], 0)
            self.assertTrue(same["diff_8x"])
            self.assertTrue(same["comparison"])
            if same["ssim"] is not None:
                self.assertAlmostEqual(same["ssim"], 1.0, places=4)
            changed_result = ab.compare_images(base_path, changed_path, root / "changed-diff.png")
            self.assertTrue(changed_result["available"])
            self.assertFalse(changed_result["identical"])
            self.assertGreater(changed_result["changed_pct_gt2"], 0)
            self.assertIsNotNone(changed_result["psnr_db"])

    def test_report_rejects_missing_capture_and_log(self):
        args = argparse.Namespace(
            tests_only=False,
            visual_changed_threshold=2.0,
            visual_mean_threshold=1.5,
            min_samples=3,
            seconds=24.0,
            save="Recién llegados1.rws",
            width=1280,
            height=720,
        )
        result = {
            "name": "baseline",
            "config": {},
            "tests": {key: {"ok": True} for key in ("phase6_inline", "phase6_async", "selftest")},
            "game": {"exit": 0, "timeout": False, "perf_samples": 0, "screenshot": False},
            "perf": {"fps": 8.0, "frame_avg_ms": 110.0},
            "log": {"exists": False, "fatal": [], "gamelog_errors": 0, "exceptions": 0, "missing": 0},
            "new_errors": [],
        }
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp) / "report"
            code = ab.write_report(output, [result], args)
            report = json.loads((output / "report.json").read_text(encoding="utf-8"))
        row = report["profiles"][0]
        self.assertEqual(code, 1)
        self.assertFalse(row["game_ok"])
        self.assertFalse(row["visual_ok"])
        self.assertFalse(row["ok"])


if __name__ == "__main__":
    unittest.main()
