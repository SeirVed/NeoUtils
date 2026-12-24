from pathlib import Path
import difflib
ROOT=Path(__file__).resolve().parents[2]

def apply(source):
    anchor='''                  this.AddCardBinderButtons(_loc12_);
                  this.AddFieldAttachmentButtons(_loc12_);'''
    assert source.count(anchor)==1
    source=source.replace(anchor,anchor+'\n                  this.AddRecycleRecipeSlipButton(_loc12_);')
    anchor='      private function JournalBlankSlip(book:ItemInstance) : ItemInstance'
    methods='''      private function IsRecipeSlipStack(target:ItemInstance) : Boolean
      {
         if(!(target is ItemRecipeHint) || target.Ghosted || target.m_objProxy != null) return false;
         for each(var member:ItemInstance in target.m_vStack)
            if(!(member is ItemRecipeHint) || member.Ghosted || member.m_objProxy != null || member.m_vStack.length != 0) return false;
         return true;
      }

      private function CanRecycleRecipeSlips(target:ItemInstance) : Boolean
      {
         if(!this.IsRecipeSlipStack(target) || !this.CanBrowseContextRecipes()) return false;
         var slot:GUIInventorySlot = target.Slot;
         return slot != null && slot.m_sprOwner == this.sprPlayer &&
            (slot.m_bCarried || slot == this.sprPlayer.grpGroundSlot || slot == this.sprPlayer.grpCampSlot);
      }

      private function AddRecycleRecipeSlipButton(buttons:Vector.<ImgButton>) : void
      {
         if(!this.CanRecycleRecipeSlips(this.objContext)) return;
         var label:String = this.objContext.StackCount == 1 ? "Recycle into blank paper" : "Recycle stack into blank paper";
         var button:ImgButton = this.RecipeContextButton(label,this.ContextRecycleRecipeSlips);
         button.m_strPopUpText = "Convert these recipe slips to blank paper. The written recipes will be lost.";
         buttons.push(button);
         this.m_bulkBagButtons.push(button);
      }

      private function BlankPaperFromSlips(target:ItemInstance) : ItemInstance
      {
         if(!this.IsRecipeSlipStack(target)) return null;
         var original:Vector.<ItemInstance> = target.m_vStack.concat();
         original.unshift(target);
         var stack:ItemInstance = null;
         for each(var slip:ItemInstance in original)
         {
            var paper:ItemInstance = DataHandler.GetItem("86.10",false);
            if(paper == null || paper is ItemRecipeHint)
            {
               if(paper != null) paper.destroy();
               if(stack != null) stack.destroy();
               return null;
            }
            paper.fDurability = slip.fDurability;
            paper.Identified = true;
            if(stack == null) stack = paper;
            else stack.m_vStack.push(paper);
         }
         if(stack.StackCount > stack.ItemDefinition.m_nStackLimit)
         {
            stack.destroy();
            return null;
         }
         stack.WeightChanged = true;
         stack.CreateAppearance();
         stack.Rotate(target.m_fAngle);
         stack.UpdateStackImage();
         return stack;
      }

      private function ReplaceRecipeSlipStack(target:ItemInstance,paper:ItemInstance,destination:ItemInstance,position:FlxPoint) : Boolean
      {
         var parent:ItemInstance = target.m_objParentContainer;
         var slot:GUIInventorySlot = target.Slot;
         var oldPosition:FlxPoint = new FlxPoint(target.ptOffset.x,target.ptOffset.y);
         var equipped:Boolean = target.bSocketed;
         var removed:ItemInstance = null;
         if(equipped && slot != null) removed = slot.UnSocketItem(true,target,true);
         else if(slot != null) removed = slot.RemoveItem(target,true);
         else if(parent != null) removed = parent.RemoveItem(target,true);
         if(removed != target) return false;
         try
         {
            this.PutConditionStack(destination,paper,position);
         }
         catch(error:Error)
         {
            if(destination.vItems.indexOf(paper) >= 0)
            {
               if(destination.bSocketed) destination.Slot.RemoveItem(paper,true);
               else destination.RemoveItem(paper,true);
            }
            if(equipped) slot.SocketItem(target);
            else this.PutConditionStack(parent,target,oldPosition);
            return false;
         }
         target.destroy();
         return true;
      }

      private function ContextRecycleRecipeSlips(button:ImgButton) : void
      {
         var target:ItemInstance = this.objContext;
         if(!this.CanRecycleRecipeSlips(target)) return;
         var count:int = target.StackCount;
         var paper:ItemInstance = this.BlankPaperFromSlips(target);
         if(paper == null) return;
         var parent:ItemInstance = target.m_objParentContainer;
         var destination:ItemInstance = parent;
         var position:FlxPoint = new FlxPoint(target.ptOffset.x,target.ptOffset.y);
         if(parent == null || parent.vItems.indexOf(target) < 0 || !parent.AcceptsItem(paper) ||
            paper.width > target.width || paper.height > target.height)
         {
            destination = this.sprPlayer.grpGroundSlot.SocketedItem();
            position = null;
            if(destination != null && destination.AcceptsItem(paper))
            {
               var forbidden:Vector.<int> = Vector.<int>([GUIFitItemResult.RESULT_CAN_FIT_SWAP,
                  GUIFitItemResult.RESULT_CAN_FIT_SUB,GUIFitItemResult.RESULT_CAN_STACK_FULL,
                  GUIFitItemResult.RESULT_CAN_STACK_PARTIAL]);
               var fit:GUIFitItemResult = this.FindSpaceInCapBox(paper,destination,forbidden);
               if(fit.m_nResult == GUIFitItemResult.RESULT_CAN_FIT && fit.m_objItem == destination)
                  position = new FlxPoint(fit.m_ptPos.x,fit.m_ptPos.y);
               fit.destroy();
            }
         }
         if(position == null || !this.ReplaceRecipeSlipStack(target,paper,destination,position))
         {
            paper.destroy();
            this.sprPlayer.MessageFloaty("Need room for the blank paper.",false);
            return;
         }
         this.ClearButtons();
         this.objContext = null;
         this.UpdateScreens();
         this.objPlayState.UpdatePlayerUI();
         this.sprPlayer.MessageFloaty("Recycled " + count + " recipe slip" + (count == 1 ? "" : "s") + ".",false);
      }

'''
    assert source.count(anchor)==1
    return source.replace(anchor,methods+anchor)

if __name__=='__main__':
    base=(ROOT/'journal-followup-build/GUIInventory.as').read_text(encoding='utf-8')
    updated=apply(base); out=ROOT/'recycle-build'; out.mkdir(exist_ok=True)
    (out/'GUIInventory.as').write_text(updated,encoding='utf-8')
    (ROOT/'NeoUtils/source/GUIInventory-recycle-recipe-slips.diff').write_text(''.join(difflib.unified_diff(base.splitlines(True),updated.splitlines(True),fromfile='GUIInventory.as',tofile='GUIInventory-recycle-slips.as')),encoding='utf-8')
    print('Prepared recipe-slip recycling menu and transaction')
