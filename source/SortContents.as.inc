      private var m_sortContentsButton:ImgButton;

      private function CanSortContents(container:ItemInstance) : Boolean
      {
         if(this.objDragging != null || container == null || container.Ghosted ||
            container.ItemDefinition.aCapacities.length == 0 || container.vItems.length == 0 ||
            this.IsKnottedBag(container) || this.IsCardBinder(container) ||
            this.sprPlayer.m_tilCurrentHex.m_nBarterTile != BarterHex.BARTER_NONE) return false;
         var slot:GUIInventorySlot = container.Slot;
         if(slot == null || !(slot.m_bCarried || slot == this.sprPlayer.grpGroundSlot ||
            slot == this.sprPlayer.grpCampSlot)) return false;
         for each(var item:ItemInstance in container.vItems)
            if(item == null || item.Ghosted || item.m_objParentContainer != container ||
               !isFinite(item.width) || !isFinite(item.height) || item.width <= 0 || item.height <= 0)
               return false;
         return true;
      }

      private function ContextSortContents() : void
      {
         var container:ItemInstance = this.objContext;
         if(!this.CanSortContents(container)) return;
         try
         {
            this.SortImmediateContents(container);
         }
         catch(error:Error)
         {
            this.sprPlayer.MessageFloaty("Could not sort contents. Original arrangement restored.",false);
         }
      }

      private function SortImmediateContents(container:ItemInstance) : void
      {
         var order:Vector.<ItemInstance> = container.vItems.concat();
         var positions:Array = [];
         for each(var item:ItemInstance in order)
            positions.push({item:item,x:item.x,y:item.y,ox:item.ptOffset.x,oy:item.ptOffset.y});
         // A non-null comparator activates the existing sorter's no-stack path
         // and original-order rollback. Explicitly forbid all transfer outcomes.
         var forbidden:Vector.<int> = Vector.<int>([GUIFitItemResult.RESULT_CAN_FIT_SUB,
            GUIFitItemResult.RESULT_CAN_FIT_SWAP,GUIFitItemResult.RESULT_CAN_STACK_PARTIAL,
            GUIFitItemResult.RESULT_CAN_STACK_FULL,GUIFitItemResult.RESULT_CAN_SOCKET_SWAP]);
         try
         {
            this.ArrangeItemsInCapBox(container,forbidden,true,this.CompareItems);
         }
         catch(error:Error)
         {
            container.vItems = order;
            for each(var position:Object in positions)
            {
               item = position.item;
               item.ptOffset.x = position.ox;
               item.ptOffset.y = position.oy;
               item.x = position.x;
               item.y = position.y;
            }
            throw error;
         }
      }
