# Editing the Collection Hall: beginner's guide

[Version française](CREATION-KIT-GUIDE.fr.md)

You need the setup of [`SDK.md`](SDK.md#first-time-setup). Close the game before opening the Creation Kit.

## The one rule

**Open one plugin at a time, and make it the active file.** The active file is the one that receives your changes.

| I want to move... | Tick and set active |
|---|---|
| walls, lights, rugs, plants, the door | `BetterSkystoneCastle.esp` |
| the ducks and their benches | `BetterSkystoneCastle-WorldOfDucky.esp` |
| any other collection | its own patch ([list](mods/collections.md)) |

Never set `BetterSkystoneCastle.esp` active with a patch loaded: moving a duck would make the main plugin depend on the
patch, and break both. Never set `SkystoneCastle.esp` active.

## Open the hall

1. In MO2, run "Creation Kit (CKPE)". It must start `ckpe_loader.exe`, **not `CreationKit.exe`** (MO2: Tools > Executables). Our
   plugins depend on other `.esp` files: the plain Creation Kit can drop them when saving, which breaks the plugin.
2. **File > Data**: double-click the plugin to tick it, select it, click **Set as Active File**, then OK. Its masters load by themselves.
3. Accept the warnings: most come from the game's own files.
4. In **Cell View**, World Space `Interiors`, find `BSC_CollectionHall` and double-click it.
5. The view can open on empty space: the hall stands far from the origin of its cell. In the list on the right of Cell View,
   double-click `BSC_GalleryEntrance`: the camera goes there (*).

## Move things

Click in the render window first. The keys are those of CKPE (`CreationKitPlatformExtended.toml`, `[Hotkeys]`).

| Action | Control |
|---|---|
| Zoom / turn / slide the camera | wheel / Shift + mouse / middle button + mouse (*) |
| See everything clearly (bright light) | A |
| Look at the selection from above | T |
| Move, rotate, scale | E, W, 2, then drag the handles (*) |
| Same, the classic way | drag; Z + drag for up and down; right-drag to rotate; S + drag to scale (*) |
| Back to simple selection | R |
| Drop on the surface below | F |
| Duplicate | Ctrl+D |
| Undo | Ctrl+Z |
| Snap to grid on or off | Q |
| Hide or show markers | M |
| Save | Ctrl+S |

(*) Not verified on the current Creation Kit version yet. Correct this table once tested.

A collectible and its glass cast are two references in the very same place, so a click only takes one of them. Pick both in the
list of Cell View, where they follow each other by name: click `BSC_WOD_...`, then Ctrl + click `BSC_WOD_...Spot` (*). Then move
them together. Same rule for a collection chest and its marker (`BSC_<TAG>_ChestSpot`): the game puts the chest back on the
marker.

A save can remember where it last saw a piece. To judge a move, load a save made before you first entered the hall.

Duplicate furniture and decoration freely. **Do not duplicate or delete a collectible, a chest or a register**: hide it under the
floor instead ([why](mods/collections.md#how-it-works)).

## Save

1. Ctrl+S in the Creation Kit, then close it.
2. In the repository: `.\tools\sync.ps1`. It converts the plugins to text and checks them.
3. Look at `git diff`: a change in `MasterReferences` means that a dependency was dropped or added. Do not keep that save.
4. Start the game and look.

## If something looks wrong

- **Red exclamation marks**: a mesh was not found. Check that the mod is enabled in MO2.
- **A light or colour change of the cell does not show in game**: every patch carries a copy of the cell's settings and the
  last loaded one wins. Change the light objects instead of the cell's own lighting.
- **`sync.ps1` refuses the plugin**: the message names the piece list or the record. Undo the last change in the Creation Kit.
