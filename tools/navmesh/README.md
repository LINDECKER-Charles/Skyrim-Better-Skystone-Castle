# navmesh

Writes the navigation meshes of the interior cells that `BetterSkystoneCastle.esp` adds. Without them nobody can walk there, and followers do not come along.
It takes every interior cell of the plugin: a new one needs no change here.

## How to run

After `tools/works.ps1`, before `tools/sync.ps1`:

```powershell
tools/navmesh.ps1                                   # writes the meshes into work/Data
tools/navmesh.ps1 -Check                            # changes nothing, fails when they are wrong or out of date
tools/navmesh.ps1 -Picture work/navmesh/pictures    # draws each room from above with its meshes
tools/navmesh.ps1 -Prove                            # compares the derived fields with the records of the game and of the castle
```

`-DataPath` and `-KeyFile` work on other files than `work/Data` and `tools/works/formkeys.json`. Running it twice changes nothing.

## What it does

1. Reads the collision of what stands in the room, in every state that `tools/scenery` judges: a new game, everything bought with no element of
   the decoration themes, and each theme whole. An element alone, or a few of them, shows a part of its theme: its pieces are in that union.
   A plugin made before the themes is read in a new game and with everything bought, in every style.
2. Works out the floor for someone 18 wide on each side and 140 high (the tallest race stands at 138), who climbs 22 and walks up to 45 degrees (DotRecast). Only the shell of the room can be walked on: furniture and heaps are holes.
3. Keeps what can be reached from a load door, and the patches where someone of ours stands (islands).
4. Links each load door on both sides: the mesh names the door, and the door names its triangle. On the castle's side its mesh is overridden whole. When it stops short of the door, two triangles are added over free floor.
5. Writes the map of the meshes (NAVI): the ones of our cells and the castle's that changed.

FormIDs are kept in the key file as `nav:<cell>`, then `nav:<cell>:2`. A cell with a mesh that is not in it, made in the Creation Kit, is left alone.

## Messages

What a run says:

| Message | Meaning |
|---|---|
| `door ... linked to ...` | The castle's side of a door of ours is linked to that mesh of the castle. |
| `with 2 triangles to reach it` | That mesh stopped short of the door: a bridge was added. |
| `left alone, it has a navigation mesh that this tool did not write` | The mesh of the cell is not in the key file. Delete it in the Creation Kit to have it written here. |
| `not given, the floor goes through its pieces` | A master of a collection patch was not passed to the program. `tools/navmesh.ps1` passes them all. |
| `written`, `up to date` | All is well. |

Problems of the rooms, for which nothing is written:

| Message | Meaning |
|---|---|
| `no mesh of the castle where the door ... leads, nor a free way from one` | The arrival marker is too far from the castle's mesh, or something stands between them. |
| `no floor where the door ... leads, nor a free way to it` | The same on our side. |
| `was changed by hand, its doors are left as they are` | Our copy of a mesh of the castle is more than the castle's with a bridge. |
| `stands outside` | A load door of ours in a worldspace: to be linked in the Creation Kit. |
| `is too large for one navigation mesh` | More than 32767 points or triangles in a cell. |
| `nobody can walk from a door to N thing(s) to use at height ...` | A chest, a register, a workbench or a display of ours has no floor within 200 that is joined to a load door: a storey, or a part of one, is cut off. |

The last one is `StoreyCheck`, which `-Check` runs too. A floor that no door leads to is left out of the mesh, and what remains has nothing wrong: only what stands on the missing
floor tells. Look at the last step before it with `-Picture`: a step above 22, or a gap.

Problems of a plugin (`-Check`):

| Message | Meaning |
|---|---|
| `is missing`, `is out of date`, `should no longer be there` | The rooms changed since the last run: run the tool again. |
| `no navigation mesh, nobody can walk there` | The tool was not run after the cell was added. |
| `is placed away from the navigation mesh` | Someone stands in a wall, on furniture, or in a place too narrow. |
| `is linked to ... triangles instead of one`, `do not arrive on its triangle`, `does not name the triangle that leads to it` | The door is not linked, or its arrival marker moved: run the tool again. |
| `no way leads there from the bed of the guest` | A guest cannot walk to a place of our rooms where their day leads: it is off the floor, on an island, or behind a door or boards that what they wait for does not open. With rooms behind the message: only these rooms of the Collection Hall show, those on one of the ways to the place. |
| `nothing keeps people from the wall that stands there` | A doorway of the Collection Hall that [may be a wall](../../docs/mods/hall-rooms.md) has no box of layer `L_NAVCUT` that comes with the wall. |
| `the guest stands away from the floor` | The place of the guest in their room is not on the mesh of the castle. |
| `no guest goes to ...`, `the way there goes through ...` | A room where guests have no business (`VisitCheck.Private`) is at the end of their day, or on the shortest way to it. |
| `missing in the map`, `the map puts it in another cell`, `the map does not have its doors`, `the map (NAVI) names ...`, `an island is a mesh without doors` | The map of the meshes no longer goes with them: run the tool again. |
| `its header does not name its cell`, `no triangle`, `points to nothing`, `its neighbour is ...`, `flat or upside down`, `lies over another one`, `the list of doors disagree`, `its extent is not the one of its points`, `its grid cannot be read`, `missing in its grid`, `cuts an edge` | The mesh itself is broken. Ours: run the tool again. |

## The themes in the castle's cells

The cells of the castle keep their own meshes: the pieces that an element of the decoration themes brings there are not cut out of them. Under
a piece that stands in the way, the works lay a box of layer L_NAVCUT that shows with it, and people walk around it (`tools/works/README.md`).
`-Check` therefore looks at every follower of the marker of an element in a castle cell, its own pieces and the restyle copies, against the
walkable triangles of the cell (ours where we override a mesh of the castle, the castle's otherwise; every floor under a piece, not only the
nearest). A piece whose collision lies in the column above a triangle, between 22 and 250 above it, is a problem:

`<piece> stands where the people of the castle walk: hang it 250 above the floor, put it against a wall, or give it a size (tools/scenery.ps1 -Solids, then the works) so that they walk around it`

The boxes are judged in each theme whole. `a piece stands N units from <place>: leave 160` names a door, a bed, a workbench, someone or a
marker where someone is sent. `people can no longer walk from ... to ...` means that the boxes close the way; with `on a way 160 wide`, that they
make it narrower than that, where the castle is not narrower itself.

Pieces without collision pass, and so does what stays under 22, a rug. Lazz's own pieces, shown through the layers, are not judged: he placed
them. Some of them already stand in that band. A copy at the very place of one of them, a restyle, passes; so does a piece whose origin lies
within 16 units of the origin of one of them and whose collision stays inside its column: banners on Lazz's banner posts, heads in the niches of
the piers. Each is printed with the piece of Lazz that lets it be, then each cell says how many pieces of the themes it looked at.

## What is proven, and what is not

`-Prove` rebuilds the fields of the interior meshes of `Skyrim.esm` and `SkystoneCastle.esp` from their points, triangles and doors, and prints how many come out equal.
Not reproduced: cover, preferred paths and water, which are written as none, and the simplified copy that the map keeps of large islands.

Nothing here replaces a walk in the game. The tool only sees the collision that `tools/scenery` can read, and the castle's own meshes do not know the furniture that we add to its rooms.
