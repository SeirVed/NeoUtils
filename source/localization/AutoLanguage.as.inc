      private function ApplyNeoLanguage() : void
      {
         var cfg:Object = JSON.parse(CATALOG_JSON);
         var registry:Object = DataHandler.NSETextRegistry;
         if(registry == null) return;
         var key:String;
         var votes:int = 0;
         for(key in cfg.signals)
            if(registry[key] == cfg.signals[key]) ++votes;
         // This release ships a text table rather than a language-code setting.
         var locale:String = String(registry["language.code"] || "").toLowerCase().split(/[-_]/)[0];
         var spanish:Boolean = locale == "es" || (locale == "" && votes >= 2);
         for(key in cfg.aliases)
            if(spanish) registry["neobulk.alias."+key] = cfg.aliases[key];
            else registry["neobulk.alias."+cfg.aliases[key]] = key;
         if(!spanish) return;
         for(key in cfg.ui)
            if(!registry[key]) registry[key] = cfg.ui[key];
         var data:Object = DataHandler.GetDataSet("NeoBulk");
         if(data == null) return;
         var base:Object = DataHandler.GetDataSet("0");
         var map:Object = data.m_objRemap;
         var terms:Object = cfg.terms;
         var def:Object;
         for each(var id:String in cfg.ids.itemtypes)
         {
            def = base.m_dictItems[map.m_dictItems[id]];
            if(def == null) continue;
            def.strName = terms[def.strName] || def.strName;
            def.strDesc = terms[def.strDesc] || def.strDesc;
            def.strDescAlt = terms[def.strDescAlt] || def.strDescAlt;
            def.label = def.strName + " - " + def.strDesc;
         }
         var tables:Object = {ingredients:"m_dictIngredients",attackmodes:"m_aAttackModes",
            chargeprofiles:"m_dictChargeProfiles",conditions:"m_aConditions",
            itemprops:"m_aItemProps",containertypes:"m_aContainerTypes",recipes:"m_vRecipes"};
         for(var table:String in tables)
         {
            var field:String = tables[table];
            var keyed:Boolean = table == "ingredients" || table == "chargeprofiles";
            for each(var local:int in cfg.ids[table])
            {
               var index:int = int(map[field][keyed ? local : local-1]) - (keyed ? 0 : 1);
               if(index < 0) continue;
               def = base[field][index];
               if(def == null) continue;
               if(def is String)
               {
                  if(terms[def]) base[field][index] = terms[def];
                  continue;
               }
               if("m_strName" in def)
               {
                  var name:String = def.m_strName;
                  if(table == "recipes" && name.indexOf(" - ") >= 0)
                  {
                     var sep:int = name.indexOf(" - ");
                     var category:String = name.substr(0,sep);
                     var title:String = name.substr(sep+3);
                     def.m_strName = (terms[category] || category) + " - " + (terms[title] || title);
                  }
                  else if(terms[name]) def.m_strName = terms[name];
               }
               for each(var prop:String in ["strName","strDesc","m_strDesc","m_strSecretName","strSecretName","m_strDescPrivate","m_strNamePrivate"])
                  if(prop in def && terms[def[prop]]) def[prop] = terms[def[prop]];
            }
         }
      }
