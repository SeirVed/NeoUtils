from pathlib import Path
import difflib

ROOT = Path(__file__).resolve().parents[2]


def apply(source):
    start = source.index('         var inventory:Vector.<ItemInstance> = this.sprPlayer.GetItems(true,true,true,false);', source.index('private function LoadRecipeCardRows'))
    end = source.index('         for each(var result:Object in recipe.CardResults())', start)
    source = source[:start] + '''         var inventory:Vector.<ItemInstance> = this.sprPlayer.GetItems(true,true,true,false);
         var discoveries:Array = this.RecipeCardDiscoveries(this.FieldDiscoveries());
         for each(var row:Object in this.m_cardRows)
            this.PopulateRecipeCardRow(recipe,row,inventory,discoveries);
''' + source[end:]
    anchor = '      private function RecipeCardAnyMatch(recipe:Recipe, item:ItemInstance, alternatives:Array) : Boolean'
    methods = '''      private function RecipeCardDiscoveries(recorded:Object) : Array
      {
         var items:Array = [];
         var definitions:Dictionary = DataHandler.GetDataSet(DataHandler.m_strBasePrefix).m_dictItems;
         for(var id:String in recorded)
         {
            var def:Item = definitions[id] as Item;
            if(def != null && def.strDesc == recorded[id]) items.push(def);
         }
         items.sortOn(["fMonetaryValue","strDesc"],[Array.NUMERIC,Array.CASEINSENSITIVE]);
         return items;
      }

      private function RecipeCardDefinitionMatch(recipe:Recipe, def:Item, alternatives:Array) : Boolean
      {
         if(def == null || def.vImageList == null || def.vImageList.length == 0) return false;
         for each(var allowed:int in alternatives)
            if(recipe.CardDefinitionMatches(def,allowed)) return true;
         return false;
      }

      private function PopulateRecipeCardRow(recipe:Recipe, row:Object, inventory:Vector.<ItemInstance>, discoveries:Array) : void
      {
         var ingredient:Ingredient = DataHandler.GetIngredient(row.id);
         row.name = row.caption == null ? ingredient.m_strName : row.caption;
         var alternatives:Array = row.alternatives == null ? [row.id] : row.alternatives;
         row.items = [];
         row.carried = new Dictionary();
         row.example = false;
         var found:Dictionary = new Dictionary();
         for each(var carried:ItemInstance in inventory)
         {
            if(carried == null || carried.Ghosted || !this.RecipeCardAnyMatch(recipe,carried,alternatives)) continue;
            var def:Item = carried.ItemDefinition;
            if(found[def]) continue;
            found[def] = true;
            row.carried[def] = true;
            row.items.push(def);
         }
         for each(def in discoveries)
         {
            if(found[def] || !this.RecipeCardDefinitionMatch(recipe,def,alternatives)) continue;
            found[def] = true;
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
         }
      }

'''
    assert source.count(anchor) == 1
    source = source.replace(anchor, methods + anchor)
    source = source.replace('            this.DrawCardItemGrid(body,def,left,y,Boolean(row.missing));', '''            var missing:Boolean = !row.output && def != null && !row.carried[def];
            this.DrawCardItemGrid(body,def,left,y,missing);''')
    old = '''               var ingredientLink:Sprite = this.CardButton(body,(row.missing ? "Example: " : "") +
                  def.strName,left+55,y+29,stride-69,this.OpenCardItem);'''
    new = '''               var itemName:String = def.strName.indexOf("skill:") == 0 ? def.strName : def.strDesc;
               var ingredientLink:Sprite = this.CardButton(body,(row.example ? "Example: " : missing ? "Seen: " : "") +
                  itemName,left+55,y+29,stride-69,this.OpenCardItem);'''
    assert source.count(old) == 1
    source = source.replace(old,new)
    # Inspect -> related recipe was missing the cycling timer used by recipe slips and binders.
    anchor = '         this.ShowCardItem(item.ItemDefinition,0);\n         this.DrawRecipeCard();'
    assert source.count(anchor) == 1
    source = source.replace(anchor, '''         this.ShowCardItem(item.ItemDefinition,0);
         this.m_cardTimer = new Timer(1700);
         this.m_cardTimer.addEventListener(TimerEvent.TIMER,this.CycleRecipeCard);
         this.m_cardTimer.start();
         this.DrawRecipeCard();''')
    anchor = '         if(this.m_cardItem != null) return;\n         ++this.m_cardCycle;'
    assert source.count(anchor)==1
    source = source.replace(anchor,'''         if(this.m_cardItem != null || this.m_fieldPage != "" || this.m_cardRecipe == null) return;
         ++this.m_cardCycle;''')
    return source


if __name__ == '__main__':
    base = (ROOT/'main-build/GUIInventory.as').read_text(encoding='utf-8')
    updated = apply(base)
    output = ROOT/'journal-build'; output.mkdir(exist_ok=True)
    (output/'GUIInventory.as').write_text(updated,encoding='utf-8')
    (ROOT/'NeoUtils/source/GUIInventory-recipe-card-discoveries.diff').write_text(''.join(difflib.unified_diff(base.splitlines(True),updated.splitlines(True),fromfile='GUIInventory.as',tofile='GUIInventory-discoveries.as')),encoding='utf-8')
    print('Prepared discovered recipe examples and timer fix')
