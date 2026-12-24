# English and Spanish for NSE 7.4.7

The first launch reads the active NSE text registry. The title screen offers English and Español. The Flash preference neoLanguage is separate from game saves. Keep the stock English and Spanish XML files in the NSE override data folder. When the Spanish file fails to load, the current language remains active.

NeoUtils translates its labels and mapped NeoBulk presentation fields in memory. Journal aliases recognise both languages. IDs, crafting requirements and save records stay in the original format. Existing third-party text overrides and text outside the mapped fields may remain in their original language.

Use build.py with --game, --out, --inventory and --menu on locally obtained sources. Run unified.py GAME OUT and then menu.py DEST OUT/MenuState-auto.as. Compile the generated menu with the matching inventory features. Windows packages contain binary deltas and require a supported original engine.
