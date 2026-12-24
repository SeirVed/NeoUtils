"""Apply bounded, consistently styled context-menu rows to local AS3 source."""
from pathlib import Path
import sys

def apply(source):
    if 'function ContextMenuWidth' in source: raise ValueError('Already styled')
    anchor='      private function ArrangeButtons(param1:Vector.<ImgButton>) : void'
    assert source.count(anchor)==1
    source=source.replace(anchor,Path(__file__).with_name('ContextMenu.as.inc').read_text()+'\n'+anchor)
    start=source.index(anchor);end=source.index('      private function ClearButtons',start)
    old=source[start:end]
    new=old.replace('         var widest:Number = 0;','         var widest:Number = this.ContextMenuWidth(param1);')
    new=new.replace('            this.AddGUIChild(_loc4_);','            this.StyleContextMenuButton(_loc4_,int(widest));\n            this.AddGUIChild(_loc4_);')
    new=new.replace('\n         _loc3_ += _loc4_.height;\n','\n')
    source=source[:start]+new+source[end:]
    start=source.index('      private function RecipeContextButton(')
    end=source.index('      private ',start+15)
    old=source[start:end]
    new=old.replace('var width:int = Math.min(280 * zoom,GUIValues.GetInt("width") - 20);','var width:int = 64 * zoom;')
    new=new.replace('true,4281545523','true,0xff191c1a')
    source=source[:start]+new+source[end:]
    return source

if __name__=='__main__':Path(sys.argv[2]).write_text(apply(Path(sys.argv[1]).read_text()),encoding='utf-8')
