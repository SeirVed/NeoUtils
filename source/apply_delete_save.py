from pathlib import Path
import argparse
import re

def apply(text):
    def replace(old, new):
        nonlocal text
        # FFDec versions differ in spacing around punctuation.
        tokens = re.findall(r'"(?:\\.|[^"\\])*"|\w+|[^\s\w]', old)
        pattern = r'\s*'.join(re.escape(t) for t in tokens)
        matches = list(re.finditer(pattern, text))
        if len(matches) != 1:
            raise ValueError("Expected exactly one MenuState anchor: " + old[:80])
        m = matches[0]
        text = text[:m.start()] + new + text[m.end():]
    anchor = '      private function chooseSave(index:int) : Function'
    replace(anchor, '''      private var deleteCandidate:Object;

      private function requestDeleteSave(event:MouseEvent) : void
      {
         if(this.busy || this.selected <= 0) return;
         var entries:Array = this.snapshotStore().data.entries as Array;
         if(entries == null || this.selected > entries.length || entries[this.selected-1] == null ||
            !(entries[this.selected-1].bytes is ByteArray)) return;
         this.deleteCandidate = entries[this.selected-1];
         this.drawManager();
      }

      private function cancelDeleteSave(event:MouseEvent) : void
      {
         this.deleteCandidate = null;
         this.drawManager();
      }

      private function sameDeleteSnapshot(a:Object, b:Object) : Boolean
      {
         if(a === b) return true;
         if(a == null || b == null || String(a.label) != String(b.label)) return false;
         var x:ByteArray = a.bytes as ByteArray;
         var y:ByteArray = b.bytes as ByteArray;
         if(x == null || y == null || x.length != y.length) return false;
         for(var i:uint = 0; i < x.length; i++) if(x[i] != y[i]) return false;
         return true;
      }

      private function confirmDeleteSave(event:MouseEvent) : void
      {
         if(this.busy || this.deleteCandidate == null || this.selected <= 0) return;
         var store:SharedObject = this.snapshotStore();
         var previous:Array = store.data.entries as Array;
         if(previous == null || this.selected > previous.length ||
            !this.sameDeleteSnapshot(previous[this.selected-1],this.deleteCandidate))
         {
            this.deleteCandidate = null;
            this.notice = "Selection changed. Select the snapshot again.";
            this.drawManager();
            return;
         }
         var updated:Array = previous.concat();
         updated.splice(this.selected-1,1);
         store.data.entries = updated;
         this.busy = true;
         this.deleteCandidate = null;
         var finish:Function = function(ok:Boolean):void
         {
            busy = false;
            if(!ok)
            {
               store.data.entries = previous;
            }
            else
            {
               selected = 0;
               first = 0;
            }
            notice = ok ? DataHandler.NSETextGet("neoutils.saves.deleted","Snapshot deleted.") :
               DataHandler.NSETextGet("neoutils.saves.deleteFailed","Flash could not save the deletion. Snapshot retained.");
            drawManager();
         };
         try
         {
            if(store.flush() == SharedObjectFlushStatus.FLUSHED) {finish(true); return;}
            var listener:Function = function(e:NetStatusEvent):void
            {
               store.removeEventListener(NetStatusEvent.NET_STATUS,listener);
               finish(e.info.code == "SharedObject.Flush.Success");
            };
            store.addEventListener(NetStatusEvent.NET_STATUS,listener);
         }
         catch(error:Error) {finish(false);}
      }

      private function recoverDeletedSave(event:MouseEvent) : void
      {
         if(this.busy) return;
         var store:SharedObject = this.snapshotStore();
         var recovery:Array = store.data.deletedEntries as Array;
         if(recovery == null || recovery.length == 0) return;
         var previous:Array = store.data.entries as Array;
         var updated:Array = previous == null ? [] : previous.concat();
         updated.push(recovery[recovery.length-1]);
         var remaining:Array = recovery.slice(0,recovery.length-1);
         store.data.entries = updated;
         store.data.deletedEntries = remaining;
         this.busy = true;
         var finish:Function = function(ok:Boolean):void
         {
            busy = false;
            if(!ok) {store.data.entries = previous; store.data.deletedEntries = recovery;}
            else {selected = updated.length; first = int(selected/8)*8;}
            notice = ok ? DataHandler.NSETextGet("neoutils.saves.recovered","Snapshot recovered.") :
               DataHandler.NSETextGet("neoutils.saves.deleteFailed","Could not delete this save.");
            drawManager();
         };
         try
         {
            if(store.flush() == SharedObjectFlushStatus.FLUSHED) {finish(true); return;}
            var listener:Function = function(e:NetStatusEvent):void
            {
               store.removeEventListener(NetStatusEvent.NET_STATUS,listener);
               finish(e.info.code == "SharedObject.Flush.Success");
            };
            store.addEventListener(NetStatusEvent.NET_STATUS,listener);
         }
         catch(error:Error) {finish(false);}
      }

''' + anchor)
    replace('''         if(!this.busy)
         {
            this.managerButton(DataHandler.NSETextGet("neoutils.saves.import","Import Save File"),x+left+198,y+height-76,159,this.chooseImportFile);
         }''',
'''         if(!this.busy && this.deleteCandidate != null)
         {
            this.managerText(DataHandler.NSETextGet("neoutils.saves.confirmDelete","Delete snapshot? ") + String(this.deleteCandidate.label) +
               (this.deleteCandidate.createdWith == null ? "" : " " + new Date(this.deleteCandidate.createdWith.savedAt).toLocaleString()),
               x+left,y+height-112,width-left-12,32,22);
            this.managerButton(DataHandler.NSETextGet("neoutils.saves.delete","Delete save"),width >= 740 ? x+width-114 : x+12,y+height-76,102,this.confirmDeleteSave);
            this.managerButton(DataHandler.NSETextGet("neoutils.common.back","Back"),width >= 740 ? x+width-202 : x+122,y+height-76,80,this.cancelDeleteSave);
         }
         else if(!this.busy)
         {
            this.managerButton(DataHandler.NSETextGet("neoutils.saves.import","Import Save File"),x+left+198,y+height-76,159,this.chooseImportFile);
            if(this.selected > 0 && this.selected <= entries.length)
               this.managerButton(DataHandler.NSETextGet("neoutils.saves.delete","Delete save"),width >= 740 ? x+width-114 : x+12,y+height-76,102,this.requestDeleteSave);
            var recovery:Array = this.snapshotStore().data.deletedEntries as Array;
            if(recovery != null && recovery.length > 0)
               this.managerButton(DataHandler.NSETextGet("neoutils.saves.recover","Recover deleted"),x+left+110,y+height-111,145,this.recoverDeletedSave);
         }''')
    replace('''            selected = index;
            notice = "";''','''            selected = index;
            deleteCandidate = null;
            notice = "";''')
    replace('''         if(!this.busy && (this.selected > 0 || current != null && current.objSG != null))''',
            '''         if(!this.busy && this.deleteCandidate == null && (this.selected > 0 || current != null && current.objSG != null))''')
    replace('''         this.panelOpen = false;''',
            '''         this.deleteCandidate = null;
         this.panelOpen = false;''')
    text = re.sub(r'(private static const BUILD:String = "[^"\n]*NeoUtils )0\.2\.\d+(")',
                  r'\g<1>0.2.15\2', text)
    return text

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.write_text(apply(args.source.read_text(encoding="utf-8-sig")), encoding="utf-8")
