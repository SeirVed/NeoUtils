# Delete save development

The source patch adds recoverable deletion for archived snapshots in Manage Saves.
The current Flash save remains protected. Flash SharedObject does not provide a
reliable cross-process ownership lock, so this patch deliberately leaves current
save deletion unavailable. Duplicate the current save first if an archived copy
is needed. Recover deleted restores the most recently deleted snapshot.

## Build integration

1. Reconstruct the selected Save Tools engine profile from the matching public
   baseline and its verified delta. Export only the MenuState ActionScript
   from that authorized engine with FFDec.
2. Run `python source/apply_delete_save.py MenuState.as MenuState-patched.as`.
   The patch refuses missing or duplicate anchors.
3. Compile the replacement class into the reconstructed SWF with the existing
   `source/AppendPatch.java` tool and FFDec libraries. Generate and verify the
   resulting deltas for each Save Tools profile against its original engine.
4. Include the new UI strings through the existing localization build.

Run `python -m unittest discover -s tests -v` for the source transformation
checks. The patch changes the snapshot store's entries and deletedEntries
together and waits for the Flash flush result. A failed flush restores the
in-memory lists. Snapshot contents and existing backup/restore entries are
otherwise preserved.

## Verification status

The patch compiled against the v0.2.13 final 7.4.7 saves, crafting+saves,
inventory+saves and crafting+inventory+saves profiles. Source transformation and
localization tests passed. Runtime UI, Flash storage failure/recovery and 7.4.8
verification remain required before release. No release artifacts are included.

## v0.2.14 verification

All twelve Save Tools deltas round-tripped against the three supported engine
variants. Disposable 747 and 748 runtime smoke tests exercised selection,
cancellation, deletion, recovery, stale selection and current-save protection.
The Windows installer completed on disposable 747 and 748 projector copies.
The current save remains protected because Flash cannot reliably detect
cross-process ownership. No player save was deleted.
