"""Generate a single startup hook for both shipped NSE 7.4.7 text catalogs."""
from pathlib import Path
import json, sys, xml.etree.ElementTree as ET
from build import UI, BULK, NSE, BULK_FILE, VISIBLE, localized_bulk, literal, HERE, lookup

def generate(game, out):
    def strings(name):
        return {e.get('id'):e.text for e in ET.parse(game/NSE/name).findall('.//string')}
    en, es = strings('gametext.xml'), strings('gametext_es.xml')
    signals = ['inventory.groundItemsDescription','inventory.craftingYieldDescription','inventory.useHint','campsite.current']
    assert all(en[k] != es[k] for k in signals)
    keys = {k if k.startswith(('inventory.', 'crafting.')) else 'neoutils.'+k:v[1] for k,v in UI.items()}
    _, counts, aliases = localized_bulk((game/BULK_FILE).read_bytes())
    ids={}
    for t in ET.parse(game/BULK_FILE).findall('.//table'):
        kind=t.get('name')
        if kind not in VISIBLE: continue
        d={c.get('name'):c.text or '' for c in t}
        key=d['nGroupID']+'.'+d['nSubgroupID'] if kind=='itemtypes' else int(d.get('nID',d.get('id')))
        ids.setdefault(kind,[]).append(key)
    config={'signals':{k:es[k] for k in signals},'ui':keys,'terms':BULK,'aliases':aliases,'ids':ids}
    code=(HERE/'AutoLanguage.as.inc').read_text('utf-8-sig').replace('CATALOG_JSON',literal(json.dumps(config,ensure_ascii=False,separators=(',',':'))))
    for src,dest in [(out/'MenuState.as','MenuState-auto.as'),(HERE.parents[2]/'tools/LanguageTestsMenu.as','MenuState-probe.as')]:
        if dest=='MenuState-probe.as' and not src.is_file(): continue
        content=src.read_text('utf-8-sig')
        if dest=='MenuState-probe.as':
            # Use exactly the production call sites, including the original English default.
            for key in ['journal.title','sort.contents','saves.title']:
                old='DataHandler.NSETextGet("neoutils.'+key+'","fallback")'
                assert old in content
                content=content.replace(old,lookup(key))
        anchor='      override public function create()'
        assert content.count(anchor)==1 and 'ApplyNeoLanguage' not in content
        start=content.index(anchor)
        body=content.index('{',start)+1
        content=content[:start]+code+'\n'+content[start:body]+'\n         this.ApplyNeoLanguage();'+content[body:]
        (out/dest).write_text(content,encoding='utf8')
    print('One catalog,',len(keys),'UI keys,',sum(counts.values()),'content fields')

if __name__=='__main__':
    generate(Path(sys.argv[1]),Path(sys.argv[2]))


