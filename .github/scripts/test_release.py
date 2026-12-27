import unittest

from release import order, plan


class ReleaseTests(unittest.TestCase):
    current = "0.1.0-preview.5"
    old = "0.1.0-preview.4"
    tags = {"v0.1.0-preview2": "legacy", "v0.1.0-preview.4": "previous"}

    def test_normal_merge_skips_publication(self):
        self.assertFalse(plan(self.current, self.current, None, self.tags, "tip"))

    def test_first_bump_from_stale_props(self):
        self.assertTrue(plan(self.current, "0.1.0-preview.2", None, self.tags, "tip"))

    def test_numeric_precedence(self):
        versions = ["0.1.0-preview.9", "0.1.0-preview.10", "0.1.0-rc.1", "0.1.0", "0.1.1-preview.1"]
        self.assertEqual(sorted(reversed(versions), key=order), versions)

    def test_downgrades_and_reused_tags_fail(self):
        for candidate in ["0.1.0-preview.3", self.old]:
            with self.assertRaises(ValueError):
                plan(candidate, "0.1.0-preview.2", None, self.tags, "tip")
        with self.assertRaises(ValueError):
            plan(self.old, self.current, None, {}, "tip")

    def test_retry_resumes_only_the_same_commit(self):
        self.assertTrue(plan(self.old, None, self.old, self.tags, "previous"))
        with self.assertRaises(ValueError):
            plan(self.old, None, self.old, self.tags, "other")
        with self.assertRaises(ValueError):
            plan(self.current, None, self.old, self.tags, "tip")

    def test_invalid_versions_fail_closed(self):
        for value in ["1", "1.0.0-preview2", "v1.0.0", "1.0.0-rc.01", "1.0.0\nother=true"]:
            with self.assertRaises(ValueError):
                order(value)
