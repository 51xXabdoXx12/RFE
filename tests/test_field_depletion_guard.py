"""Static integration checks, not a substitute for a Coop game test."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parent.parent


class FieldDepletionGuardTests(unittest.TestCase):
    def test_retry_registration(self):
        battle = (ROOT / 'src/system/Battle.cs').read_text(encoding='utf-8-sig')
        self.assertIn('FieldDepletionGuard.TryPatch(harm)', battle)
        self.assertIn('&& patched[26]', battle)
        self.assertIn('new bool[27]', battle)

    def test_narrow_override(self):
        guard = (ROOT / 'src/system/FieldDepletionGuard.cs').read_text(encoding='utf-8-sig')
        for check in ('if (!__result || __0 == null) return;', 'Tactics.Hideout(mission)',
                      'Property(mission, "IsFieldBattle")', 'controller.IsInstanceOfType(behaviour)',
                      'Property(team, "ActiveAgents")', 'Property(agent, "IsHuman")', '__result = false;'):
            self.assertIn(check, guard)
        self.assertNotIn('__result = true;', guard)


if __name__ == '__main__':
    unittest.main()
