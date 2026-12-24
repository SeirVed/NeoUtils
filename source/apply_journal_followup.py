from pathlib import Path
import difflib
ROOT=Path(__file__).resolve().parents[2]

def apply(source):
    def change(old,new):
        nonlocal source
        assert source.count(old)==1,old[:100]
        source=source.replace(old,new)
    change('''         var inventory:Vector.<ItemInstance> = this.sprPlayer.GetItems(true,true,true,false);
         var discoveries:Array = this.RecipeCardDiscoveries(this.FieldDiscoveries());''','''         var inventory:Vector.<ItemInstance> = this.RecipeCardLocalItems();
         var discoveries:Array = this.RecipeCardDiscoveries(this.FieldDiscoveries());''')
    anchor='      private function RecipeCardDiscoveries(recorded:Object) : Array'
    change(anchor,'''      private function RecipeCardLocalItems() : Vector.<ItemInstance>
      {
         var items:Vector.<ItemInstance> = this.sprPlayer.GetItems(true,true,true,false);
         var ground:ItemInstance = this.sprPlayer.grpGroundSlot.SocketedItem();
         if(ground != null && this.sprPlayer.m_tilCurrentHex.m_nBarterTile == BarterHex.BARTER_NONE)
            items = items.concat(ground.GetItems());
         var camp:ItemInstance = this.sprPlayer.GetCamp();
         if(camp != null) items = items.concat(camp.GetItems());
         if(this.grpSkillSlot.SocketedItem() != null) items = items.concat(this.grpSkillSlot.SocketedItem().GetItems());
         var visible:Vector.<ItemInstance> = new Vector.<ItemInstance>();
         for each(var item:ItemInstance in items)
         {
            if(item == null || item.Ghosted || item.m_objProxy != null || this.IsHiddenBagContent(item)) continue;
            visible.push(item);
            for each(var member:ItemInstance in item.m_vStack)
               if(!member.Ghosted && member.m_objProxy == null) visible.push(member);
         }
         return visible;
      }

'''+anchor)
    change('''         row.carried = new Dictionary();
         row.example = false;''','''         row.carried = new Dictionary();
         row.discovered = new Dictionary();''')
    change('''            found[def] = true;
            row.items.push(def);
         }
         if(row.items.length > 0) return;

         // With no discovered matches, keep one inexpensive valid example.
         var example:Item = null;
         for each(var candidate:Item in DataHandler.GetDataSet(DataHandler.m_strBasePrefix).m_dictItems)
         {
            if(!this.RecipeCardDefinitionMatch(recipe,candidate,alternatives)) continue;
            if(example == null || candidate.fMonetaryValue < example.fMonetaryValue ||
               (candidate.fMonetaryValue == example.fMonetaryValue && candidate.strDesc < example.strDesc))
               example = candidate;
         }
         if(example != null)
         {
            row.items.push(example);
            row.example = true;
         }''','''            found[def] = true;
            row.discovered[def] = true;
            row.items.push(def);
         }
         // Cycle through all compatible definitions, ordered by known and local items first.
         var other:Array = [];
         for each(var candidate:Item in DataHandler.GetDataSet(DataHandler.m_strBasePrefix).m_dictItems)
         {
            if(found[candidate] || !this.RecipeCardDefinitionMatch(recipe,candidate,alternatives)) continue;
            found[candidate] = true;
            other.push(candidate);
         }
         other.sortOn(["fMonetaryValue","strDesc"],[Array.NUMERIC,Array.CASEINSENSITIVE]);
         row.items = row.items.concat(other);''')
    change('''(row.example ? "Example: " : missing ? "Seen: " : "")''','''(missing ? (row.discovered[def] ? "Seen: " : "Example: ") : "")''')
    # Preserve repeated slips in the physical paper storage when opening/attaching the journal.
    change('''            if(slip is ItemRecipeHint && from.RemoveItem(slip,true) == slip)
               ring.AddItem(slip,new FlxPoint());''','''            if(slip is ItemRecipeHint && !this.BinderHasRecipe(ring,ItemRecipeHint(slip).m_objRecipe) &&
               from.RemoveItem(slip,false) == slip)
               ring.AddItem(slip,new FlxPoint());''')
    # Look at the open journal's physical pages, including a packet attached as a component.
    change('''      private function CarriedBlankSlip() : ItemInstance
      {
         for each(var item:ItemInstance in this.sprPlayer.GetItems(true,true,true,false))
         {
            if(item.Slot == null || !item.Slot.m_bCarried || item.Ghosted || this.IsHiddenBagContent(item)) continue;
            if(item.IDString == "86.10") return item;
            for each(var member:ItemInstance in item.m_vStack)
               if(member.IDString == "86.10" && !member.Ghosted) return member;
         }
         return null;
      }''','''      private function JournalBlankSlip(book:ItemInstance) : ItemInstance
      {
         if(book == null || book.Ghosted || book.strDesc != "Field Journal") return null;
         var packet:ItemInstance = this.FieldBookAttachment(book,"Paper Packet");
         var papers:Vector.<ItemInstance> = book.vItems.concat();
         if(packet != null) papers = papers.concat(packet.vItems);
         for each(var paper:ItemInstance in papers)
            if(paper.IDString == "86.10" && !paper.Ghosted) return paper;
         return null;
      }

      private function CarriedBlankSlip() : ItemInstance
      {
         var paper:ItemInstance = this.JournalBlankSlip(this.m_fieldRootBook);
         if(paper != null) return paper;
         for each(var item:ItemInstance in this.sprPlayer.GetItems(true,true,true,false))
         {
            if(item.Slot == null || !item.Slot.m_bCarried || item.Ghosted || this.IsHiddenBagContent(item)) continue;
            if(item.IDString == "86.10") return item;
            paper = this.JournalBlankSlip(item);
            if(paper != null) return paper;
         }
         return null;
      }''')
    change('''         if(paper == null || paper.Slot == null) return false;
         if(paper.bSocketed)''','''         if(paper == null) return false;
         if(paper.Slot == null)
            return paper.m_objParentContainer != null && paper.m_objParentContainer.RemoveItem(paper,false) == paper;
         if(paper.bSocketed)''')
    change('''         if(paper == null) return;
         if(this.WriteRecipeSlip(recipe,binder,paper) == null)''','''         if(paper == null) paper = this.CarriedBlankSlip();
         if(paper == null) return;
         if(this.WriteRecipeSlip(recipe,binder,paper) == null)''')
    # Allow duplicate slips in the journal's physical packet; the binder remains unique.
    change('''         if(container.strDesc == "Field Journal" && item is ItemRecipeHint &&
            this.FieldLookupRing(container) != null) return false;
''','')
    # Reuse the existing verified physical container drop path for duplicates/mixed remainder.
    start=source.index('         if((holder.strDesc == "Paper Packet" || holder.strDesc == "Field Journal") &&\n            this.PaperPacketAccepts(holder,dragged))',source.index('private function DropOnRecipeHolder'))
    end=source.index('         if(!this.IsCardBinder(holder)',start)
    block=source[start:end]
    body=block[block.index('            var forbidden:'):block.index('            return true;')]
    # Fit ordinary paper and preserve leftovers when a packet is full.
    method='''      private function DropOnPaperStorage(holder:ItemInstance,dragged:ItemInstance) : Boolean
      {
         if(holder == null || !this.PaperPacketAccepts(holder,dragged)) return false;
'''+''.join(line[3:]+'\n' for line in body.splitlines())+'''         return true;
      }

'''
    source=source[:start]+'''         if((holder.strDesc == "Paper Packet" || holder.strDesc == "Field Journal") &&
            this.DropOnPaperStorage(holder,dragged)) return true;
'''+source[end:]
    anchor='      private function DropOnRecipeHolder(holder:ItemInstance) : Boolean'
    change(anchor,method+anchor)
    change('''         if(holder.strDesc == "Field Journal" && dragged != null)
         {''','''         var paperStorage:ItemInstance = null;
         if(holder.strDesc == "Field Journal" && dragged != null)
         {''')
    change('''            if(dragged is ItemRecipeHint && ring != null)
               holder = ring;
            else if(attachedPacket != null && this.PaperPacketAccepts(holder,dragged))
               holder = holder;
            else return false;''','''            if(attachedPacket != null)
               paperStorage = holder.ItemDefinition.aCapacities.length > 0 ? holder : attachedPacket;
            if(dragged is ItemRecipeHint && ring != null)
               holder = ring;
            else if(paperStorage != null && this.PaperPacketAccepts(paperStorage,dragged))
               holder = paperStorage;
            else return false;''')
    change('''         if(filed.length == 0)
         {
            this.sprPlayer.MessageFloaty("Those recipes are already filed.",false);''','''         if(filed.length == 0)
         {
            if(paperStorage != null && this.DropOnPaperStorage(paperStorage,dragged)) return true;
            this.sprPlayer.MessageFloaty("Those recipes are already filed.",false);''')
    change('''            this.StartDragging(head,this.ptMouse);
         }
         this.objPlayState.UpdatePlayerUI();
         this.sprPlayer.MessageFloaty("Filed "''','''            this.StartDragging(head,this.ptMouse);
            if(paperStorage != null) this.DropOnPaperStorage(paperStorage,head);
         }
         this.objPlayState.UpdatePlayerUI();
         this.sprPlayer.MessageFloaty("Filed "''')
    return source

if __name__=='__main__':
    base=(ROOT/'journal-build/GUIInventory.as').read_text(encoding='utf-8')
    result=apply(base)
    out=ROOT/'journal-followup-build'; out.mkdir(exist_ok=True)
    (out/'GUIInventory.as').write_text(result,encoding='utf-8')
    (ROOT/'NeoUtils/source/GUIInventory-journal-followup.diff').write_text(''.join(difflib.unified_diff(base.splitlines(True),result.splitlines(True),fromfile='GUIInventory-discoveries.as',tofile='GUIInventory-journal-followup.as')),encoding='utf-8')
    print('Prepared journal cycling, local availability, paper and duplicate slip changes')
