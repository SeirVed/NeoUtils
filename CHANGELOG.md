# Changelog

## NeoUtils v0.2.15 for Windows

- Fix archived snapshot deletion by removing the selected snapshot from storage after confirmation. Existing recovery entries remain available.
- Move Delete save to the action row and validate the selected snapshot before deletion. The current save remains protected.


## NeoUtils v0.2.14 for Windows

- Add Delete save for archived snapshots, with confirmation and recovery. The current save remains protected.
- Retain support for NSE 7.4.7 and 7.4.8.


## NeoUtils v0.2.13 for Windows

- Adds seven tested feature profiles for official NSE 7.4.8. Final 7.4.7 and 7.4.7 test deltas remain supported.
- Retains upstream 7.4.8 encounter filtering and additional valid charged-item choices alongside NeoUtils' Field Journal observations; the finite response loop avoids restarting enumeration.
- On 7.4.8, a dead-but-active inventory/map button no longer traps the camera update loop.
- NeoBulk 0.2.4 is supported in the combined installer. Existing unmodified NeoBulk 0.2.3 catalogs can update their release metadata without rewriting gameplay content.
- Save copying explicitly requires the same NSE version and mod order; cross-version save migration is not included.

## NeoUtils v0.2.12 for Windows

- Allow unrecognized executable hashes to attempt installation. Validate the decoded engine and output rather than rejecting the outer file hash.
- Keep the original executable unchanged and record the selected filename for future updates. Report diagnostic hashes when no compatible patch exists.

## NeoUtils v0.2.11 for Windows

- Setup checks the selected executable before installation. It recognizes the supported final and earlier test NSE 7.4.7 Windows engines.
- Selecting a known vanilla executable now explains how to install the NSE engine. Selecting the NeoUtils output or a folder with an existing installation gives guidance for updating.
- For an unknown executable, Setup shows its SHA-256 for support. Run `NeoUtils-Setup.exe --diagnose "path-to-game.exe"` for the same read-only check from the command line.

## NeoUtils v0.2.10 for Windows

- The Spanish language button on the title screen now reads **Español**. The button uses Verdana so the ñ remains visible even when the embedded menu font lacks it.

## NeoUtils v0.2.9 for Windows

### Inventory and save options

- With Inventory enabled and NeoBulk 0.2.3 installed through the combined installer, equip a wooden crate, wooden dresser or work bench in the vehicle slot to access it. Map movement shows 0/0 until you remove it. Removal restores the remaining moves. NPCs cannot equip these three items.
- With Save Tools, autosave starts off by default. Use Settings to turn it on. Existing saved preferences take priority.

### Language and menu changes

- The flags use NSE's GUI text registry and Spanish XML. NeoUtils and NeoBulk ship their additional translations together. No changes to the stock language files are needed.

### Other changes

- Choose English or Español above the Blue Bottle Games button. The choice follows the local Flash profile. On first launch NeoUtils follows the loaded NSE text. Both choices use the same executable and saves.
- Manage Saves, Mods and Updates, and the flags hide during Credits, Instructions and Settings. Both management panels still open from the title screen.
- Inventory adds Sort contents to eligible containers. It sorts the first layer only. A failed fit leaves the layout intact. Dark context menus fit the longest caption up to a width limit.
- With Crafting and Inventory, recipe examples cycle through valid tools and ingredients. Nearby matches appear in colour. The journal checks stored paper and accepts extra recipe slips in its paper compartment. Recycling a slip into blank paper discards its text, even for a unique recipe.
- The Windows launcher supports upgrading an unmodified NeoBulk 0.2.2 installation to 0.2.3. Update NeoUtils first and close the game before installing.

## NeoUtils v0.2.7 for Windows

- Support the final NSE 7.4.7 engine and retain all seven feature combinations for the earlier test engine.
- The installer and updater select the matching engine delta using the SHA-256 of the patched NSE executable.
- The Field Journal needs Crafting, Inventory, and NeoBulk v0.2.1. Tested on a GOG 1.15 QA copy with final NSE and NeoBulk. The journal opened, displayed the Items page, and recorded a newly inspected glass shard.

Extract the ZIP and run NeoUtils-Setup.exe against the NSE-patched NEOScavenger.exe. The release contains the setup, launcher, and engine patches.







