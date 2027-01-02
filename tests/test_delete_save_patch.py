import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "source"))
from apply_delete_save import apply

# Minimal anchors, intentionally independent of copyrighted game source.
MENU = """
      private function chooseSave(index:int) : Function
      selected = index;
            notice = "";
         if(!this.busy)
         {
            this.managerButton(DataHandler.NSETextGet("neoutils.saves.import","Import Save File"),x+left+198,y+height-76,159,this.chooseImportFile);
         }
         if(!this.busy && (this.selected > 0 || current != null && current.objSG != null))
         this.panelOpen = false;
"""

class DeleteSavePatchTests(unittest.TestCase):
    def test_patch_and_localization(self):
        result = apply(MENU)
        self.assertIn("sameDeleteSnapshot(previous[this.selected-1],this.deleteCandidate)", result)
        self.assertIn("Selection changed. Select the snapshot again.", result)
        self.assertIn("updated.splice(this.selected-1,1)", result)
        self.assertNotIn("recovery.push(updated.splice", result)
        self.assertIn("store.data.entries = previous", result)
        self.assertIn("this.selected > 0 && this.selected <= entries.length", result)
        self.assertIn("this.deleteCandidate = null", result)
        ui = json.loads((ROOT / "source/localization/ui.json").read_text("utf-8-sig"))
        for key in ("delete", "confirmDelete", "deleted", "deleteFailed", "recover", "recovered"):
            self.assertEqual(len(ui["saves." + key]), 2)

    def test_reject_unknown_or_duplicate_anchors(self):
        for source in ("", MENU + MENU):
            with self.assertRaises(ValueError):
                apply(source)

    def test_reject_reapplication(self):
        with self.assertRaises(ValueError):
            apply(apply(MENU))

if __name__ == "__main__":
    unittest.main()
