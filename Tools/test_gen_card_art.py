"""Offline checks: python3 -m unittest discover -s tools -p 'test_gen_card_art.py'."""

import base64
from contextlib import redirect_stderr, redirect_stdout
import io
from pathlib import Path
import struct
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch

import gen_card_art as art


class CardArtChecks(unittest.TestCase):
    def test_source_and_prompts(self):
        cards = art.parse_cards(art.SOURCE.read_text(encoding="utf-8"))
        self.assertEqual(len(cards), 100)
        self.assertEqual(len({card[0] for card in cards}), 100)
        self.assertEqual({card[1] for card in cards}, set(art.FRAMING))
        self.assertEqual([card[0] for card in cards[:3]],
                         ["event_ration_riot", "event_whiteout", "event_avalanche"])
        for card in cards:
            prompt = art.build_prompt(card)
            self.assertTrue(prompt.startswith(art.STYLE_BIBLE + "\nCARD: "))
            self.assertIn(f"{card[1]} card — {card[2]}. {card[3]}", prompt)
            self.assertTrue(prompt.endswith(art.FRAMING[card[1]] + "."))

    def test_reject_bad_rows_before_spending(self):
        row = "| item_test | Test | A test item. |\n"
        for text in ["", "## Unknown\n" + row, "## Item\n" + row + row,
                     "## Item\n" + row.replace("item_test", "../escape"),
                     "## Item\n" + row.rstrip("|\n")]:
            with self.subTest(text=text), self.assertRaises(ValueError):
                art.parse_cards(text)

    def test_skip_retry_failure_and_request_settings(self):
        cards = [(name, "Item", name, "Description.") for name in ("existing", "retry", "fail", "after")]
        # Only the PNG header is needed to exercise the generation response boundary.
        png = b"\x89PNG\r\n\x1a\n" + struct.pack(">I", 13) + b"IHDR" + struct.pack(">II", 1024, 1536)
        response = SimpleNamespace(data=[SimpleNamespace(b64_json=base64.b64encode(png).decode())])
        generate = Mock(side_effect=[RuntimeError("temporary"), response,
                                    RuntimeError("one"), RuntimeError("two"), response])
        client = SimpleNamespace(images=SimpleNamespace(generate=generate))
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory)
            existing = output / "existing.png"
            existing.write_bytes(b"preserve")
            summary = io.StringIO()
            with redirect_stdout(summary), redirect_stderr(io.StringIO()):
                self.assertTrue(art.generate_cards(cards, output, client))
            self.assertEqual(existing.read_bytes(), b"preserve")
            self.assertEqual(generate.call_count, 5)
            self.assertFalse((output / "fail.png").exists())
            self.assertTrue((output / "after.png").exists())
            self.assertEqual(list(output.glob("*.tmp")), [])
            self.assertIn("generated: 2 (retry, after)", summary.getvalue())
            self.assertIn("skipped: 1 (existing)", summary.getvalue())
            self.assertIn("failed: 1 (fail)", summary.getvalue())
        for call in generate.call_args_list:
            for name, value in {"model": "gpt-image-1", "size": "1024x1536",
                                "quality": "medium", "output_format": "png", "n": 1}.items():
                self.assertEqual(call.kwargs[name], value)

    def test_only_and_limit_without_api_access(self):
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory)
            (output / "event_whiteout.png").write_bytes(b"existing")
            with patch.object(art, "OUTPUT", output), patch.dict(art.os.environ, {}, clear=True):
                with redirect_stdout(io.StringIO()):
                    self.assertEqual(art.main(["--only", "event_avalanche,event_whiteout", "--limit", "1"]), 0)
                    self.assertEqual(art.main(["--limit", "0"]), 0)
                with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                    art.main(["--only", "not_a_card"])
                with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                    art.main(["--limit", "-1"])


if __name__ == "__main__":
    unittest.main()
