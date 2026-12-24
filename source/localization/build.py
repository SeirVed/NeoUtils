"""Build NSE language overlays and localised AS3 sources. Inputs are read-only."""
import argparse
import json
import re
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree as ET

HERE = Path(__file__).resolve().parent
UI = json.loads((HERE / "ui.json").read_text("utf-8-sig"))
BULK = json.loads((HERE / "bulk.es.json").read_text("utf-8-sig"))
NSE = Path("Mods/NeoScavExtended/NSEoverride/data")
BULK_FILE = Path("Mods/NeoBulk/neogame.xml")
VISIBLE = {
    "itemtypes": ("strName", "strDesc", "strDescAlt"),
    "ingredients": ("strName",), "recipes": ("strName", "strSecretName", "strType"),
    "itemprops": ("strPropertyName",), "conditions": ("strName", "strDesc"),
    "attackmodes": ("strName",), "chargeprofiles": ("strName",),
    "containertypes": ("strName",)
}
LANGUAGES = {"en": "gametext.xml", "es": "gametext_es.xml"}


def literal(value):
    return json.dumps(value, ensure_ascii=False)


def lookup(key):
    full = key if key.startswith(("inventory.", "crafting.")) else "neoutils." + key
    return "DataHandler.NSETextGet(" + literal(full) + "," + literal(UI[key][0]) + ")"


def patch_logic(source):
    anchor = '      private function FieldBookAttachment(book:ItemInstance,description:String) : ItemInstance'
    if source.count(anchor) != 1:
        raise ValueError("Unknown inventory source; expected one attachment lookup")
    source = source.replace(anchor, (HERE/'JournalIdentity.as.inc').read_text('utf-8-sig') + '\n' + anchor)
    groups = {"Field Journal": 32, "Paper Packet": 31, "Ring Binder": 30, "knotted bag for plastic bags": 5}
    for name, group in groups.items():
        def identity(m):
            sign = "!" if m[2] == "!=" else ""
            return f"{sign}this.NeoBulkItem({m[1]},{group})"
        source = re.sub(r'(\w+)\.strDesc (==|!=) "' + re.escape(name) + '"', identity, source)
    source = source.replace('dragged.IDString == "52.0" ? dragged.IDString : dragged.strDesc', 'dragged.IDString')
    source = source.replace('attachment.strDesc == description || attachment.IDString == description',
                            'attachment.IDString == description')
    start = source.index(anchor)
    at = source.index('         for each(var attachment:ItemInstance', start)
    source = source[:at] + '''         if(description.indexOf("NeoBulk:") == 0)
            description = DataHandler.GetRemapIDString(new DataRef(description),"m_dictItems");
''' + source[at:]
    for name, identity in [('Ring Binder', 'NeoBulk:30.0'), ('Paper Packet', 'NeoBulk:31.0')]:
        source = source.replace(literal(name), literal(identity))
    for old, new in [('entry.description != description', '!this.JournalDescriptionMatches(item.ItemDefinition,entry.description)'),
                     ('place.description == item.strDesc', 'this.JournalDescriptionMatches(item,place.description)'),
                     ('item.strDesc == discovered[id]', 'this.JournalDescriptionMatches(item,discovered[id])'),
                     ('def.strDesc == recorded[id]', 'this.JournalDescriptionMatches(def,recorded[id])')]:
        if old not in source:
            raise ValueError('Missing journal comparison ' + old)
        source = source.replace(old, new)
    source = source.replace('recipe.m_strName == "gear - covered travois (patchwork)"', 'this.NeoBulkRecipe(recipe,22,33)')
    source = source.replace('if(this.NeoBulkRecipe(recipe,22,33)) return recipe.m_strName;',
                            'if(this.NeoBulkRecipe(recipe,22,33)) return "gear - covered travois (patchwork)";')
    source = source.replace('recipe.m_strName.indexOf("tool - basic knife (") == 0',
                            'this.NeoBulkRecipe(recipe,38,38) || this.NeoBulkRecipe(recipe,45,48)')
    # Keep internal grouping keys separate from the translated button caption.
    source = source.replace('group != "" ? group :', 'group != "" ? (group == "tool - basic knife" ? ' +
                            lookup('craft.knifeGroup') + ' : ' + lookup('craft.travoisGroup') + ') :')
    start = source.index('            for each(var input:Object in this.m_cardRows)')
    end = source.index('            kept.push({id:coverIds[0]', start)
    source = source[:start] + '''            var coverIds:Array = [];
            for(var cover:int = 9; cover <= 11; ++cover)
               coverIds.push(DataHandler.GetRemapID(new DataRef("NeoBulk:" + cover),"m_dictIngredients"));
            for each(var input:Object in this.m_cardRows)
               if(coverIds.indexOf(input.id) < 0) kept.push(input);
''' + source[end:]
    source = source.replace('recipe.m_strName.toLowerCase().indexOf("folded") >= 0',
                            '(recipe.m_strName.toLowerCase().indexOf("folded") >= 0 || this.NeoBulkRecipe(recipe,13,13))')
    source = re.sub(r'" [^"\n]{1,30} hex "', '" - hex "', source)
    source = re.sub(r'"Craft [^"\n]{1,30} "', '"Craft - "', source)
    source = re.sub(r'"(\) | )[^"\n]{2,26} "(?= \+ (?:\(count \*|$))', r'"\1- "', source, flags=re.M)
    return source


def patch_ui(source, inventory):
    if inventory:
        source = patch_logic(source)
    used = Counter()
    labels = {literal(en): key for key, (en, es) in UI.items()
              if not key.startswith(('inventory.', 'crafting.', 'craft.knifeGroup', 'craft.travoisGroup'))}
    def swap(match):
        key = labels.get(match.group())
        if not key:
            return match.group()
        used[key] += 1
        return lookup(key)
    lines = []
    for line in source.splitlines(keepends=True):
        if 'NSETextGet(' not in line and not line.lstrip().startswith('//'):
            line = re.sub(r'"(?:[^"\\]|\\.)*"', swap, line)
        lines.append(line)
    return ''.join(lines), used


def localized_bulk(data):
    tree = ET.fromstring(data)
    count = Counter()
    aliases = {}
    for t in tree.findall('.//table'):
        table = t.get('name')
        for col in t:
            if col.get('name') not in VISIBLE.get(table, ()) or not col.text:
                continue
            original = col.text
            if original not in BULK:
                raise ValueError('Missing Spanish translation for ' + table + ' / ' + original)
            col.text = BULK[original]
            count[table] += 1
            if table == 'itemtypes' and col.get('name') == 'strDesc':
                if col.text in aliases and aliases[col.text] != original:
                    raise ValueError('Ambiguous item description ' + col.text)
                aliases[col.text] = original
    return ET.tostring(tree, encoding='utf-8', xml_declaration=True), count, aliases


def build(game, out, inventory=None, menu=None):
    game = game.resolve()
    out = out.resolve()
    if out == game or out.is_relative_to(game) or game.is_relative_to(out):
        raise ValueError('Use an isolated build directory outside the input game.')
    out.mkdir(parents=True, exist_ok=True)
    report = {}
    for source in [inventory, menu]:
        if source is None:
            continue
        name = 'GUIInventory' if source == inventory else 'MenuState'
        patched, hits = patch_ui(source.read_text('utf-8-sig'), source == inventory)
        (out/(name+'.as')).write_text(patched, encoding='utf-8')
        report[name] = dict(hits)
    base = (game/BULK_FILE).read_bytes()
    spanish, counts, aliases = localized_bulk(base)
    report['bulkFields'] = dict(counts)
    report['terms'] = len(BULK)
    if menu is not None:
        from unified import generate
        generate(game, out)
    (out/'coverage.json').write_text(json.dumps(report,indent=2)+'\n', encoding='utf-8')
    print('NeoBulk:',sum(counts.values()),'translated fields.', 'UI labels:',len(set(report.get('GUIInventory',{})) | set(report.get('MenuState',{}))))
    if inventory and menu:
        print('Unmatched UI keys:',[k for k in UI if k not in report['GUIInventory'] and k not in report['MenuState'] and not k.startswith(('inventory.','crafting.','craft.knifeGroup','craft.travoisGroup'))])


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--game',type=Path,required=True)
    parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--inventory',type=Path)
    parser.add_argument('--menu',type=Path)
    build(**vars(parser.parse_args()))
