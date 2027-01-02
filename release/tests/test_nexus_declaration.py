"""The declared Nexus files name the archives of a release and only carry what the API accepts."""

import copy
import json
import tempfile
import unittest
from pathlib import Path

from release.nexus.declaration import DECLARATION, ROOT, read_declaration, read_declarations

PAGE = "https://www.nexusmods.com/skyrimspecialedition/mods/1"


def published(data):
    """The shipped declaration once its page exists and its files are uploaded: sample identifiers where it has none."""
    data = copy.deepcopy(data)
    data["page"] = data["page"] or PAGE
    data["modId"] = data["modId"] or "11"
    for number, entry in enumerate(data["files"].values(), start=22):
        entry["fileId"] = entry["fileId"] or str(number)
    return data


class DeclarationTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = Path(temporary.name)
        self.shipped = published(json.loads(DECLARATION.read_text(encoding="utf-8")))
        for entry in self.shipped["files"].values():
            copied = self.folder / entry["description"]
            copied.parent.mkdir(parents=True, exist_ok=True)
            copied.write_text((ROOT / entry["description"]).read_text(encoding="utf-8"), encoding="utf-8")

    def declare(self, data, file="main"):
        path = self.folder / "nexus.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return read_declaration(file, path, self.folder)

    def changed(self, file="main", **changes):
        data = copy.deepcopy(self.shipped)
        data["files"][file].update(changes)
        return data

    def with_second_file(self):
        """The shipped declaration plus another file: the `files` map carries any number of them."""
        data = copy.deepcopy(self.shipped)
        data["files"]["extra"] = {**data["files"]["main"], "fileId": "33", "archiveName": "Extra-{version}.zip"}
        return data

    def test_the_shipped_declaration_names_the_single_archive_of_the_page(self):
        declarations = read_declarations()
        self.assertEqual(list(declarations), ["main"])
        main = declarations["main"]
        self.assertEqual((main.key, main.page), ("main", "https://www.nexusmods.com/skyrimspecialedition/mods/204950"))
        self.assertNotIn(None, (main.mod_id, main.file_id))
        self.assertEqual(main.archive_name_of("1.2.0"), "BetterSkystoneCastle-1.2.0.zip")
        self.assertEqual(main.display_name_of("1.2.0"), "Better Skystone Castle")
        self.assertEqual(main.description,
                         (ROOT / "docs/nexus/file-description.txt").read_text(encoding="utf-8").strip())

    def test_refuses_what_nexus_would_refuse_once_the_archive_is_sent(self):
        description = self.folder / self.shipped["files"]["main"]["description"]
        for text in ("", "x" * 256):
            description.write_text(text, encoding="utf-8")
            with self.assertRaises(ValueError):
                self.declare(self.shipped)
        with self.assertRaises(ValueError):
            self.declare(self.changed(displayName="x" * 51))

    def test_names_a_file_as_the_upload_form_of_nexus_allows(self):
        for name in ("Better Skystone Castle {version} — SE", "Better Skystone Castle: SE"):
            with self.assertRaises(ValueError):
                self.declare(self.changed(displayName=name))
        main = self.declare(self.changed(displayName="x" * 40 + " {version}"))
        self.assertEqual(main.display_name_of("1.0.0"), "x" * 40 + " 1.0.0")
        with self.assertRaises(ValueError):
            main.display_name_of("1.0.0-beta.10")

    def test_refuses_a_page_of_another_game_or_identifiers_that_are_not_nexus_ones(self):
        for data in ({**self.shipped, "page": "https://example.test/mods/1"},
                     {**self.shipped, "page": "https://www.nexusmods.com/skyrim/mods/1"},
                     {**self.shipped, "modId": "0"}, {**self.shipped, "modId": 11},
                     self.changed(fileId="12a"), self.changed(fileId=22)):
            with self.assertRaises(ValueError):
                self.declare(data)

    def test_refuses_unknown_fields_and_templates(self):
        for data in ({**self.shipped, "extra": "x"}, self.changed(extra="x"),
                     self.changed(archiveName="../{version}.zip"),
                     *(self.changed(displayName=template) for template in ("{build}", "{0}", "{"))):
            with self.assertRaises(ValueError):
                self.declare(data)

    def test_a_broken_file_fails_every_file(self):
        data = self.with_second_file()
        data["files"]["extra"]["displayName"] = "{build}"
        with self.assertRaises(ValueError):
            self.declare(data, "main")

    def test_a_file_not_uploaded_yet_has_no_file_id_and_is_still_checked(self):
        data = self.with_second_file()
        data["files"]["main"]["fileId"] = None
        self.assertIsNone(self.declare(data).file_id)
        self.assertEqual(self.declare(data, "extra").file_id, "33")

    def test_refuses_a_description_outside_the_repository(self):
        outside = self.folder.parent / f"{self.folder.name}-outside.txt"
        outside.write_text("outside", encoding="utf-8")
        self.addCleanup(outside.unlink)
        for path in (f"../{outside.name}", str(outside), "docs/nexus/missing.txt"):
            with self.assertRaises(ValueError):
                self.declare(self.changed(description=path))

    def test_refuses_two_files_on_the_same_nexus_file_or_archive(self):
        main = self.shipped["files"]["main"]
        for changes in ({"fileId": main["fileId"]}, {"archiveName": main["archiveName"]}):
            data = self.with_second_file()
            data["files"]["extra"].update(changes)
            with self.assertRaises(ValueError):
                self.declare(data)

    def test_a_mod_without_page_yet_is_checked_without_page_nor_file_ids(self):
        unpublished = copy.deepcopy(self.shipped)
        unpublished.update(page=None, modId=None)
        unpublished["files"]["main"]["fileId"] = None
        main = self.declare(unpublished)
        self.assertEqual((main.page, main.mod_id, main.file_id), (None, None, None))
        for changes in ({"modId": "11"}, {"page": self.shipped["page"]}):
            with self.assertRaises(ValueError):
                self.declare({**unpublished, **changes})
        uploaded = copy.deepcopy(unpublished)
        uploaded["files"]["main"]["fileId"] = "22"
        with self.assertRaises(ValueError):
            self.declare(uploaded)

    def test_refuses_an_unknown_file_and_a_declaration_without_files(self):
        with self.assertRaises(ValueError):
            self.declare(self.shipped, "ready")
        with self.assertRaises(ValueError):
            self.declare({**self.shipped, "files": {}})
        with self.assertRaises(ValueError):
            self.declare({**self.shipped, "files": {"MAIN": self.shipped["files"]["main"]}}, "MAIN")


if __name__ == "__main__":
    unittest.main()
