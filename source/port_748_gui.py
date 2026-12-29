"""Transplant the NSE 7.4.8 encounter-response update without losing NeoUtils' later Field Journal edits.

Input files are decompiled GUIInventory AS3 from the user's valid local NSE 7.4.7, NSE 7.4.8,
and the corresponding NeoUtils v0.2.12 profile. No game code or executable is included.
Use FFDec and AppendPatch.java locally to compile the resulting GUI class into the
verified 7.4.8 base; other NeoUtils classes are rebuilt from their matching profile.
"""
from pathlib import Path
import subprocess
import tempfile
import sys

def bounds(text):
    start = text.index("function UpdateEncounterItems(")
    end = text.index("\n      public function ",start)
    return start,end

def structured_response_loop(method):
    """Replace FFDec decompiler's unstructured response-loop artifact with finite enumeration."""
    start = method.index("         var _loc32_:int = 0;")
    end = method.index("            if(!_loc36_)\n            {\n               if(_loc18_.m_aItemIDs.length > 0)", start)
    replacement = """         var responseIndex:int = 0;
         while(true)
         {
            if(!_loc36_)
            {
               if(responseIndex < param1.m_aResponses.length)
               {
                  _loc18_ = param1.m_aResponses[responseIndex++];
                  _loc6_.length = 0;
                  _loc9_ = DataHandler.GetEncounter(_loc18_.m_nOutput);
                  if(!_loc9_.PreconditionsOK(this.sprPlayer) || !_loc18_.Validate(this.sprPlayer,_loc5_,_loc6_))
                  {
                     continue;
                  }
               }
               else
               {
                  _loc36_ = 1;
               }
            }
            if(_loc36_)
            {
               if(_loc39_ >= _loc37_.length)
               {
                  break;
               }
               _loc6_.length = 0;
               _loc6_.push(_loc37_[_loc39_]);
               _loc18_ = _loc38_[_loc39_];
               _loc39_++;
            }
"""
    return method[:start] + replacement + method[end:]

def merge(old, new, patched):
    a,b = bounds(old)
    c,d = bounds(new)
    e,f = bounds(patched)
    with tempfile.TemporaryDirectory(prefix="NeoUtils748-") as temp:
        root = Path(temp)
        files = [root / n for n in ("local.as", "old.as", "new.as")]
        for path, text in zip(files, [patched[e:f],old[a:b],structured_response_loop(new[c:d])]):
            path.write_text(text,encoding="utf8")
        result = subprocess.run(["git","merge-file","-p",*map(str,files)],capture_output=True)
        if result.returncode:
            raise ValueError("Encounter update overlaps an existing mod edit; review manually before compiling.")
        return patched[:e] + result.stdout.decode("utf8").replace("\r\n","\n") + patched[f:]

if __name__ == "__main__":
    old,new,patched,out = map(Path,sys.argv[1:])
    if out.resolve() in {p.resolve() for p in (old,new,patched)}:
        raise ValueError("Output must be a separate file.")
    out.write_text(merge(*(p.read_text(encoding="utf-8-sig") for p in (old,new,patched))),encoding="utf8")
