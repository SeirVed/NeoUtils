from pathlib import Path
import json,re,sys
here=Path(__file__).resolve().parent
def update(source):
    code=(here/'MenuLanguage.as.inc').read_text('utf-8-sig')
    source=source.replace('   import flash.events.MouseEvent;','   import flash.events.MouseEvent;\n   import flash.events.SecurityErrorEvent;')
    anchor='      private function ApplyNeoLanguage()'
    assert source.count(anchor)==1
    source=source.replace(anchor,code+'\n'+anchor)
    source=source.replace('         this.ApplyNeoLanguage();\n         if(!Mouse.supportsNativeCursor)','         this.startLocale();\n         if(!Mouse.supportsNativeCursor)')
    source=source.replace('         if(registry == null) return;', '''         if(registry == null) return;''')
    source=source.replace('         for(key in cfg.aliases)','         neoActive = spanish ? "es" : "en";\n         for(key in cfg.aliases)')
    source=source.replace('            if(def == null) continue;\n            def.strName =', '''            if(def == null) continue;
            for each(var attr:String in ["strName","strDesc","strDescAlt","label"])
               this.rememberDisplay(def,attr);
            def.strName =''')
    source=source.replace('if(terms[def]) base[field][index] = terms[def];','if(terms[def]) { this.rememberDisplay(base[field],String(index)); base[field][index] = terms[def]; }')
    source=source.replace('                  var name:String = def.m_strName;', '                  this.rememberDisplay(def,"m_strName");\n                  var name:String = def.m_strName;')
    source=source.replace('if(prop in def && terms[def[prop]]) def[prop] = terms[def[prop]];', 'if(prop in def && terms[def[prop]]) { this.rememberDisplay(def,prop); def[prop] = terms[def[prop]]; }')
    source=source.replace('         super.update();','         super.update();\n         this.syncMenuLayer();',1)
    source=source.replace('         this.manager.graphics.clear();','         this.manager.graphics.clear();\n         this.syncMenuLayer();')
    source=source.replace('            this.drawUpdatePlate(24,sh - 128);','            this.drawUpdatePlate(24,sh - 128);\n            this.languageButtons(sw,sh,viewX,viewY,zoom);')
    source=source.replace('         this.manager = null;', '         this.manager = null;\n         if(this.neoLoading != null) { try { this.neoLoading.close(); } catch(err:Error) {} this.neoLoading = null; }',1)
    source=re.sub(r'NeoUtils 0\.2\.\d+', 'NeoUtils 0.2.10',source)
    assert 'this.startLocale();' in source and 'this.languageButtons(sw' in source and 'this.syncMenuLayer();' in source
    return source
if __name__=='__main__':
    out=Path(sys.argv[1]);out.mkdir(exist_ok=True)
    s=update(Path(sys.argv[2]).read_text('utf-8-sig'))
    (out/'MenuState.as').write_text(s,encoding='utf8')
    (out/'MenuState-lite.as').write_text(s.replace('SAVE_TOOLS:Boolean = true','SAVE_TOOLS:Boolean = false'),encoding='utf8')
    print('Menu sources generated',len(s),s.count('this.rememberDisplay('))
