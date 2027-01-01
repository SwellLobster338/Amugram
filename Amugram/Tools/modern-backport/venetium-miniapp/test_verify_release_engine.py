import unittest

from verify_runtime_bundle import check_release_engine, check_release_host_logging


class ReleaseEngineDiagnosticsTests(unittest.TestCase):
    def test_rejects_diagnostic_switch_in_shipped_encodings(self):
        for encoding in ("ascii", "utf-16le", "utf-16be"):
            with self.subTest(encoding=encoding):
                with self.assertRaisesRegex(ValueError, "diagnostic switch"):
                    check_release_engine(b"MZ" + "vw-diagnostics".encode(encoding))

    def test_accepts_engine_without_switch(self):
        check_release_engine(b"MZ functional engine")

    def test_rejects_host_log_filenames(self):
        for marker in ("MiniAppAppLifecycle.txt", "tgcalls-managed.log", "MiniAppMemory.txt"):
            for encoding in ("ascii", "utf-16le", "utf-16be"):
                with self.subTest(marker=marker, encoding=encoding):
                    with self.assertRaisesRegex(ValueError, "diagnostic log filename"):
                        check_release_host_logging(b"MZ" + marker.encode(encoding), "host")
        check_release_host_logging(b"MZ functional host", "host")


if __name__ == "__main__":
    unittest.main()
