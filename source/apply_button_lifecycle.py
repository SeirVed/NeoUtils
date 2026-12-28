"""Prevent a dead-but-active ImgButton from spinning forever in its camera loop.

Apply to the ImgButton source and, when present, the QuickGet source fragment
before compiling a NeoUtils engine. Does not edit installed games or saves.
Usage: python apply_button_lifecycle.py imgbutton INPUT OUTPUT
       python apply_button_lifecycle.py quickget INPUT OUTPUT
"""
from pathlib import Path
import sys


def replace_once(source, anchor, replacement):
    if source.count(anchor) != 1:
        raise ValueError("Unsupported or already patched source: " + anchor)
    return source.replace(anchor, replacement, 1)


def imgbutton(source):
    anchor = "            while(_loc2_ < _loc3_)\n            {\n               if(alive != false)"
    return replace_once(source, anchor, anchor.replace(
        "               if(alive != false)",
        "               if(!alive) return;\n               if(alive != false)"))


def quickget(source):
    for state in ("false", "show"):
        anchor = "         this.btnQuickGet.visible = this.btnQuickGet.alive = " + state + ";"
        replacement = "         this.btnQuickGet.active = this.btnQuickGet.visible = this.btnQuickGet.alive = " + state + ";"
        source = replace_once(source, anchor, replacement)
    return source


if __name__ == "__main__":
    method, inp, out = sys.argv[1:]
    if Path(inp).resolve() == Path(out).resolve():
        raise ValueError("Use a separate output file")
    fn = {"imgbutton": imgbutton, "quickget": quickget}[method]
    Path(out).write_text(fn(Path(inp).read_text("utf-8-sig")), encoding="utf-8")
