      // The stock escape menu keeps the button group alive under credits.
      // GUIEscMenu adds background, buttons, credits, instructions, options in that order.
      private function mainButtonsShowing() : Boolean
      {
         if(this.m_grpMenu == null || !this.m_grpMenu.exists || !this.m_grpMenu.visible || FlxG.state != this) return false;
         var groups:Object = this.m_grpMenu.members;
         if(groups == null || groups.length < 5) return false;
         return groups[1].exists && groups[1].visible && !groups[2].exists && !groups[3].exists && !groups[4].exists;
      }

      private function syncMenuLayer() : void
      {
         if(this.manager == null) return;
         var show:Boolean = this.mainButtonsShowing();
         this.manager.visible = show;
         if(show && neoLanguage != "" && neoLanguage != neoActive && this.neoLoading == null && this.neoError == "") this.chooseLanguage(neoLanguage);
         this.manager.mouseEnabled = this.manager.mouseChildren = show;
      }

      private static var neoOriginalText:Object;
      private static var neoLanguage:String = "";
      private static var neoActive:String = "";
      private static var neoUndo:Array = [];
      private var neoLoading:URLLoader;
      private var neoError:String = "";

      private function rememberDisplay(obj:Object,field:String) : void
      {
         neoUndo.push([obj,field,obj[field]]);
      }

      private function clearTranslation() : void
      {
         for each(var change:Array in neoUndo) change[0][change[1]] = change[2];
         neoUndo = [];
         var copy:Object = {};
         for(var id:String in neoOriginalText) copy[id] = neoOriginalText[id];
         DataHandler.NSETextRegistry = copy;
      }

      private function startLocale() : void
      {
         if(neoOriginalText == null)
         {
            neoOriginalText = DataHandler.NSETextRegistry || {};
            try
            {
               var choice:String = SharedObject.getLocal("neoLanguage").data.language;
               if(choice == "es" || choice == "en") neoLanguage = choice;
            }
            catch(error:Error) {}
         }
         if(neoActive != "") return;
         this.clearTranslation();
         this.ApplyNeoLanguage();
      }

      private function chooseLanguage(code:String) : void
      {
         if(this.neoLoading != null || code == neoActive || !this.mainButtonsShowing()) return;
         if(code == "en")
         {
            this.activateLanguage("en",null);
            return;
         }
         var base:String = DataHandler.stage.root.loaderInfo.url;
         var file:String = "Mods/NeoScavExtended/NSEoverride/data/gametext_es.xml";
         for each(var row:String in registeredModRows)
            if(row.indexOf("0 = ") == 0) file = row.substr(4) + "/data/gametext_es.xml";
         try
         {
            this.neoLoading = new URLLoader();
            this.neoLoading.addEventListener(Event.COMPLETE,this.spanishLoaded);
            this.neoLoading.addEventListener(IOErrorEvent.IO_ERROR,this.languageFailed);
            this.neoLoading.addEventListener(SecurityErrorEvent.SECURITY_ERROR,this.languageFailed);
            this.neoLoading.load(new URLRequest(base.substr(0,base.lastIndexOf("/")+1) + file));
         }
         catch(error:Error) { this.languageFailed(null); }
      }

      private function languageFailed(event:Event) : void
      {
         this.neoLoading = null;
         this.neoError = "Check gametext_es.xml";
         this.drawManager();
      }

      private function spanishLoaded(event:Event) : void
      {
         if(this.manager == null || event.currentTarget != this.neoLoading) return;
         var prev:Boolean = XML.ignoreWhitespace;
         var table:XML;
         try
         {
            XML.ignoreWhitespace = false;
            table = new XML(this.neoLoading.data);
            if(table["database"]["gametext"]["strings"]["string"].length() < 10)
               throw new Error("Invalid language file");
         }
         catch(error:Error) { XML.ignoreWhitespace = prev; this.languageFailed(null); return; }
         XML.ignoreWhitespace = prev;
         this.neoLoading = null;
         if(this.mainButtonsShowing()) this.activateLanguage("es",table);
      }

      private function activateLanguage(code:String,table:XML) : void
      {
         this.clearTranslation();
         if(table != null) DataHandler.NSETextCapture(table);
         // English uses the original compiled English fallback for a manually swapped Spanish table.
         if(code == "en" && neoActive == "es" && !neoOriginalText["language.code"] &&
            neoOriginalText["inventory.useHint"] == "Usar") DataHandler.NSETextRegistry = {};
         DataHandler.NSETextRegistry["language.code"] = code;
         neoLanguage = code;
         this.ApplyNeoLanguage();
         try
         {
            var settings:SharedObject = SharedObject.getLocal("neoLanguage");
            settings.data.language = code;
            settings.flush();
         }
         catch(error:Error) {}
         FlxG.switchState(new MenuState());
      }

      private function flagButton(x:Number,y:Number,zoom:Number,code:String,label:String) : void
      {
         var button:Sprite = new Sprite();
         var w:int = 93;
         var h:int = 23;
         var chosen:Boolean = code == neoActive;
         button.x = x; button.y = y;
         button.scaleX = button.scaleY = zoom;
         button.graphics.beginFill(0x191d1e,0.96);
         button.graphics.drawRect(0,0,w,h);
         button.graphics.endFill();
         button.graphics.lineStyle(1,chosen ? 0xbba977 : 0x53585a);
         button.graphics.drawRect(0.5,0.5,w-1,h-1);
         var flag:Sprite = new Sprite();
         flag.x = 5; flag.y = 5;
         flag.graphics.beginFill(code == "es" ? 0xb51d28 : 0x203c74);
         flag.graphics.drawRect(0,0,21,13);
         flag.graphics.endFill();
         if(code == "es")
         {
            flag.graphics.beginFill(0xffc842);
            flag.graphics.drawRect(0,3,21,7);
            flag.graphics.endFill();
            flag.graphics.beginFill(0x9c2427);
            flag.graphics.drawRect(5,5,3,3);
            flag.graphics.endFill();
         }
         else
         {
            for each(var layer:int in [0,1])
            {
               flag.graphics.lineStyle(layer == 0 ? 3 : 1,layer == 0 ? 0xffffff : 0xca2239,1,false,"normal","none");
               flag.graphics.moveTo(0,0); flag.graphics.lineTo(21,13);
               flag.graphics.moveTo(0,13); flag.graphics.lineTo(21,0);
               flag.graphics.lineStyle(layer == 0 ? 5 : 3,layer == 0 ? 0xffffff : 0xca2239,1,false,"normal","none");
               flag.graphics.moveTo(10.5,0); flag.graphics.lineTo(10.5,13);
               flag.graphics.moveTo(0,6.5); flag.graphics.lineTo(21,6.5);
            }
            flag.scrollRect = new Rectangle(0,0,21,13);
         }
         button.addChild(flag);
         var title:TextField = this.managerText(label,28,2,62,20,15,true);
         // The embedded title font drops ñ. Keep the flag name intact on Windows.
         if(code == "es")
         {
            var spanishFormat:TextFormat = new TextFormat("Verdana",13,0xe5d9be);
            spanishFormat.align = "center";
            title.embedFonts = false;
            title.defaultTextFormat = spanishFormat;
            title.text = label;
         }
         title.y = int((h-title.textHeight-4)/2);
         button.addChild(title);
         button.buttonMode = true; button.mouseChildren = false;
         button.addEventListener(MouseEvent.ROLL_OVER,function(e:MouseEvent):void {button.alpha = 1;});
         button.addEventListener(MouseEvent.ROLL_OUT,function(e:MouseEvent):void {button.alpha = chosen ? 1 : .86;});
         button.alpha = chosen ? 1 : .86;
         var owner:MenuState = this;
         button.addEventListener(MouseEvent.CLICK,function(e:MouseEvent):void {e.stopPropagation();owner.chooseLanguage(code);});
         this.manager.addChild(button);
      }

      private function languageButtons(sw:Number,sh:Number,viewX:Number,viewY:Number,zoom:Number) : void
      {
         var point:Object = GUIValues.GetPoint("GUIEscMenu.m_btnBBG");
         var z:Number = Math.min(zoom,sw/640,sh/420);
         var width:Number = 190*z;
         var logoWidth:Number = DataHandler.GetImage("bbgLink.png").width * zoom;
         var left:Number = Math.max(5,Math.min(sw-width-5,point.x-viewX+(logoWidth-width)/2));
         var top:Number = Math.max(6,point.y-viewY-29*z);
         this.flagButton(left,top,z,"en","English");
         this.flagButton(left+97*z,top,z,"es","Español");
         if(this.neoError != "") this.managerText(this.neoError,left,top-20,width,20,13,true);
      }

