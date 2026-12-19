"""Structural regression checks; these do not execute Bannerlord or Harmony."""
import unittest
from pathlib import Path

SOURCE = Path(__file__).resolve().parent.parent / "src" / "SubModule.cs"


def method_body(source, signature):
    start = source.index(signature)
    start = source.index("{", start)
    level = 0
    for pos in range(start, len(source)):
        if source[pos] == "{":
            level += 1
        elif source[pos] == "}":
            level -= 1
            if level == 0:
                return source[start + 1:pos]
    raise ValueError("unclosed method")


class StartupOrderTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = SOURCE.read_text(encoding="utf-8-sig")

    def test_host_not_started_during_module_load(self):
        body = method_body(self.source, "protected override void OnSubModuleLoad()")
        self.assertNotIn("AdminHost.Start(", body)
        self.assertNotIn("StartHostWhenReady(", body)

    def test_host_started_from_late_callbacks(self):
        for signature in ("protected override void OnBeforeInitialModuleScreenSetAsRoot()",
                          "public override void OnGameInitializationFinished(Game game)"):
            self.assertIn("StartHostWhenReady();", method_body(self.source, signature))
        body = method_body(self.source, "static void StartHostWhenReady()")
        self.assertIn("if (hostStartAttempted || H == null) return;", body)
        self.assertIn("AdminHost.Start(H); hostStarted = true;", body)

    def test_host_tick_waits_for_start(self):
        body = method_body(self.source, "protected override void OnApplicationTick(float dt)")
        self.assertIn("if (hostStarted) AdminHost.Tick();", body)


if __name__ == "__main__":
    unittest.main()
