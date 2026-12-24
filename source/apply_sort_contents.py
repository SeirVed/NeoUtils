"""Apply the 0.2.8 local preview to the user's GUIInventory AS3 source.

Requires the 0.2.7 Crafting+Inventory/Field Journal source; rejects other layouts.
Does not write a game installation or save. Usage: python apply_sort_contents.py INPUT OUTPUT
"""
from pathlib import Path
import sys

def apply(source):
    if 'ContextSortContents' in source: raise ValueError('Already patched')
    def replace_once(old,new):
        nonlocal source
        if source.count(old)!=1: raise ValueError('Unsupported source anchor: '+old[:80])
        source=source.replace(old,new)
    replace_once('                  this.AddConditionSplit(_loc12_);', '''                  if(this.CanSortContents(this.objContext))
                  {
                     this.m_sortContentsButton = this.RecipeContextButton("Sort contents",this.ContextSortContents);
                     _loc12_.push(this.m_sortContentsButton);
                  }
                  this.AddConditionSplit(_loc12_);''')
    replace_once('         this.m_sortSlot = null;', '''         this.m_sortSlot = null;
         if(this.m_sortContentsButton != null)
         {
            this.m_sortContentsButton.destroy();
            this.m_sortContentsButton = null;
         }''')
    replace_once('      private var m_sortSlot:GUIInventorySlot;',Path(__file__).with_name('SortContents.as.inc').read_text()+'\n      private var m_sortSlot:GUIInventorySlot;')
    return source

if __name__=='__main__':
    Path(sys.argv[2]).write_text(apply(Path(sys.argv[1]).read_text()),encoding='utf-8')
