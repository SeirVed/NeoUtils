      private var m_contextMenuImages:Dictionary = new Dictionary(true);

      private function ContextMenuWidth(buttons:Vector.<ImgButton>) : int
      {
         var zoom:int = GUIValues.GetInt("GUIEscMenu.UI.Zoom");
         var width:int = 64 * zoom;
         var measure:TextField = new TextField();
         measure.embedFonts = true;
         measure.defaultTextFormat = new TextFormat(GUIValues.GetString("strLabelFontName"),GUIValues.GetInt("nLabelFontSize"));
         measure.wordWrap = false;
         for each(var button:ImgButton in buttons)
         {
            if(button.label == null) continue;
            measure.text = button.label.text;
            width = Math.max(width,Math.ceil(measure.textWidth) + 8 * zoom);
         }
         return Math.min(width,280 * zoom,GUIValues.GetInt("width") - 20 * zoom);
      }

      private function ContextMenuImage(width:int,height:int,theme:BitmapData,original:BitmapData = null) : BitmapData
      {
         var edge:int = GUIValues.GetInt("GUIEscMenu.UI.Zoom");
         var image:BitmapData = new BitmapData(width,height,true,theme.getPixel32(theme.width/2,theme.height/2));
         image.fillRect(new Rectangle(0,0,width,edge),theme.getPixel32(theme.width/2,0));
         image.fillRect(new Rectangle(0,height-edge,width,edge),theme.getPixel32(theme.width/2,theme.height-1));
         image.fillRect(new Rectangle(0,0,edge,height),theme.getPixel32(0,theme.height/2));
         image.fillRect(new Rectangle(width-edge,0,edge,height),theme.getPixel32(theme.width-1,theme.height/2));
         if(original != null)
            image.copyPixels(original,new Rectangle(edge,edge,Math.min(original.width,width)-2*edge,Math.min(original.height,height)-2*edge),new Point(edge,edge),null,null,true);
         return image;
      }

      private function StyleContextMenuButton(button:ImgButton,width:int) : void
      {
         var zoom:int = GUIValues.GetInt("GUIEscMenu.UI.Zoom");
         var prefix:String = zoom == 2 ? DataHandler.m_strZoomPrefix : "";
         var normal:BitmapData = DataHandler.GetImage(prefix + "btn_context_blank_up.png");
         var highlight:BitmapData = DataHandler.GetImage(prefix + "btn_context_blank_on.png");
         var originals:Array = this.m_contextMenuImages[button];
         if(originals == null)
         {
            originals = [button.bmpImgDown,button.bmpImgOut,button.bmpImgOver,button.bmpImgOn];
            this.m_contextMenuImages[button] = originals;
         }
         var caption:String = button.label == null ? null : button.label.text;
         var height:int = caption == null ? originals[1].height : normal.height;
         if(caption != null)
         {
            // Construct at the final width: SetWidth can retain the old
            // narrow caption's wrapped line count in this Flixel build.
            button.label.destroy();
            button.label = new FlxText(0,0,width,caption);
            button.label.setFormat(GUIValues.GetString("strLabelFontName"),GUIValues.GetInt("nLabelFontSize"),GUIValues.GetInt("nBodyFontColor"),"left",GUIValues.GetInt("nBodyFontShadowColor"));
            button.labelOffset = new FlxPoint(0,zoom);
            height = Math.max(height,button.label.height + 2*zoom);
            button.m_strPopUpText = caption;
         }
         button.bmpImgDown = this.ContextMenuImage(width,height,highlight,caption == null ? originals[0] : null);
         button.bmpImgOut = this.ContextMenuImage(width,height,normal,caption == null ? originals[1] : null);
         button.bmpImgOver = this.ContextMenuImage(width,height,highlight,caption == null ? originals[2] : null);
         button.bmpImgOn = this.ContextMenuImage(width,height,highlight,caption == null ? originals[3] : null);
         button.UpdateImage();
      }
