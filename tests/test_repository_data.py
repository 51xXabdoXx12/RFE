"""Format checks for the uploaded reference files (no Bannerlord dependencies)."""
import json
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


class RepositoryDataTests(unittest.TestCase):
    def test_xml_and_schemas_are_well_formed(self):
        paths = [p for folder in ("XML", "XML2", "XML3", "XmlSchemas")
                 for p in (ROOT / folder).iterdir()
                 if p.suffix.lower() in (".xml", ".xsd")]
        self.assertTrue(paths)
        for path in paths:
            with self.subTest(path=str(path.relative_to(ROOT))):
                ET.parse(path)

    def test_strict_json_and_jsonl(self):
        # These three configs contain comments and parse as JSON5, not strict JSON.
        # game-binaries.json is an incomplete reference snapshot, pending replacement.
        excluded = {"compat-mods.json", "mod-config.default.json", "mod-config.json",
                    "game-binaries.json"}
        folder = ROOT / "json"
        for path in sorted(folder.glob("*.json")):
            if path.name in excluded:
                continue
            with self.subTest(path=path.name):
                with path.open(encoding="utf-8-sig") as stream:
                    json.load(stream)
        for path in sorted(folder.glob("*.jsonl")):
            with self.subTest(path=path.name):
                with path.open(encoding="utf-8-sig") as stream:
                    for line in stream:
                        if line.strip():
                            json.loads(line)


if __name__ == "__main__":
    unittest.main()
