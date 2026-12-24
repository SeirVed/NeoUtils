      // Resolve authored IDs because item names, descriptions and recipe names change by language.
      private var m_hasBulkData:Boolean = false;
      private var m_checkedBulkData:Boolean = false;

      private function HasBulkData() : Boolean
      {
         if(!this.m_checkedBulkData)
         {
            this.m_hasBulkData = DataHandler.GetDataSet("NeoBulk") != null;
            this.m_checkedBulkData = true;
         }
         return this.m_hasBulkData;
      }

      private function NeoBulkItem(item:ItemInstance,group:int) : Boolean
      {
         if(item == null || item.ItemDefinition == null || !this.HasBulkData()) return false;
         var key:String = "NeoBulk:" + group + "." + item.ItemDefinition.nSubgroupID;
         return item.IDString == DataHandler.GetRemapIDString(new DataRef(key),"m_dictItems");
      }

      private function NeoBulkRecipe(recipe:Recipe,first:int,last:int) : Boolean
      {
         if(recipe == null || !this.HasBulkData()) return false;
         for(var n:int = first; n <= last; ++n)
            if(recipe.m_nID == DataHandler.GetRemapID(new DataRef("NeoBulk:" + n),"m_vRecipes")) return true;
         return false;
      }

      private function JournalDescriptionMatches(def:Item,previous:String) : Boolean
      {
         if(def == null || previous == null) return false;
         return def.strDesc == previous || DataHandler.NSETextGet("neobulk.alias." + def.strDesc,"") == previous;
      }


