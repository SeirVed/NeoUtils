# NeoUtils

[Full feature changelist](CHANGELOG.md)

**Windows 0.2.15** fixes archived snapshot deletion and moves its button to the action row, preserving the 7.4.7 final and earlier test variants. Recognized full-file hashes are diagnostic; the decoded Flash engine must match an included delta. [Full changelog](CHANGELOG.md)

[Native Linux preview](https://github.com/SeirVed/NeoUtils/releases/tag/native-linux-preview-1) builds both mods into the original Linux projector. Live Linux testing is pending.

[Linux and Steam Deck preview](https://github.com/SeirVed/NeoUtils/releases/tag/linux-preview-1) installs both mods with Python. It uses the Windows NSE 7.4.7 game through Wine or Proton.

[Full A4 reference guide (PDF)](docs/NeoUtils-A4-Reference.pdf)

## Install both mods on Windows

[Download the combined installer CMD](https://raw.githubusercontent.com/SeirVed/NeoUtils/main/Install-NeoUtils-and-NeoBulk.cmd). Save it as `Install-NeoUtils-and-NeoBulk.cmd` and run it from the folder containing `NEOScavenger.exe` with NSE 7.4.7 or 7.4.8 already installed. It downloads both release ZIPs, enables all three NeoUtils features, and registers NeoBulk. NeoBulk 0.2.4 validates the supported data layout; NeoUtils validates the decoded engine before applying its patch. Start `NEOScavenger-NeoUtils.exe` when it finishes.

NeoUtils is a Windows utility pack for **NEO Scavenger Extended 7.4.7 and 7.4.8**. Pick the crafting, inventory, and save features you want. The in-game **Mods & Updates** panel shows your active mods, checks GitHub for releases, and can apply official NeoUtils engine updates after you quit if you opt in.

[Download the latest Windows release](https://github.com/SeirVed/NeoUtils/releases/latest)

NeoUtils v0.2.15 supports the official NSE 7.4.8 Windows engine, final 7.4.7, and earlier 7.4.7 test engine. The Field Journal requires Crafting, Inventory, and NeoBulk v0.2.3 or 0.2.4.

## Quick install

1. Download and extract the Windows ZIP from Releases. Close the game if it is running.
2. Run `NeoUtils-Setup.exe` and select your original NSE 7.4.7 or 7.4.8 `NEOScavenger.exe`.
3. Tick any combination of **Crafting**, **Inventory**, and **Save Tools**, then click **Install**.
4. Open `NEOScavenger-NeoUtils.exe` from the game folder, or use `NeoUtils-Launcher.exe`.

The download requires an existing NSE install with a compatible decoded engine. Different executable wrappers or SWF compression can work; a different engine requires its own delta. The original executable is not changed. It contains no game files or saves. The installer creates a separate game executable. **Copy save into NeoUtils slot?** optionally copies a save created with the same NSE version and mod order. This does not migrate saves from 7.4.7 to 7.4.8; use a separately verified migration or start a fresh game. If you already use NeoUtils, keep its executable at the same path and name after upgrading so Flash uses the same save slot.

## Installer checkboxes

| Checkbox | What it adds |
| --- | --- |
| **Crafting** | Recipe search, right-click crafting and disassembly, ingredient condition preferences, and batch crafting with energy costs and tool-break protection. |
| **Inventory** | Right-click sort modes and a split action for separating full-condition items from mixed stacks. |
| **Save Tools** | **Manage Saves** with duplication, snapshot loading, snapshot deletion with confirmation and recovery of older deleted snapshots, plus game version and mod registration metadata on new saves and snapshots. |

## Mods & Updates

The panel is available with any checkbox combination. **Check Now** runs the Windows checker in the background. **Check on launch** and **Auto-install after exit** are opt-in. Automatic installation applies to compatible official NeoUtils engine updates. Other mods get status and release links.

NeoUtils reads the active entries in `getmods.php`. To opt in to update checks, a mod author can put a `neoutils-update.json` file in the folder registered there:

```json
{
  "name": "Example mod",
  "version": "1.2.3",
  "github": "owner/repository"
}
```

Use a public GitHub repository with a stable numeric release tag such as `v1.2.4`. A registered mod without metadata still appears in the list.
