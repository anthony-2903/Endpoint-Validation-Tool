import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

SPEC = importlib.util.spec_from_file_location("snapshot_release", Path(__file__).resolve().parents[1] / "diagnostics/snapshot_release.py")
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)
RESTORE_SPEC = importlib.util.spec_from_file_location("restore_release", Path(__file__).resolve().parents[1] / "diagnostics/restore_release.py")
RESTORE = importlib.util.module_from_spec(RESTORE_SPEC)
RESTORE_SPEC.loader.exec_module(RESTORE)


class ReleaseSnapshotTests(unittest.TestCase):
    def test_snapshot_is_repeatable_and_does_not_overwrite_tampered_history(self):
        with tempfile.TemporaryDirectory() as folder:
            destination = Path(folder)
            bundle = MODULE.snapshot(destination=destination)
            self.assertEqual(MODULE.snapshot(destination=destination), bundle)
            manifest = json.loads((bundle / "SHA256SUMS.json").read_text())
            self.assertIn("ApptaScanner.exe", manifest)
            recovered = RESTORE.restore(bundle, destination / "recovery")
            self.assertEqual((recovered / "ApptaScanner.exe").read_bytes(), (bundle / "ApptaScanner.exe").read_bytes())
            with self.assertRaisesRegex(ValueError, "new recovery directory"):
                RESTORE.restore(bundle, recovered)
            (bundle / "ApptaScanner.exe").write_bytes(b"altered")
            with self.assertRaisesRegex(ValueError, "hash mismatch"):
                RESTORE.restore(bundle, destination / "another-recovery")
            with self.assertRaisesRegex(ValueError, "refusing to overwrite"):
                MODULE.snapshot(destination=destination)


if __name__ == "__main__":
    unittest.main()
