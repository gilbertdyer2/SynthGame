# Building rooms

Rooms of the city run are `RoomLayout` assets (`Assets/Game/City/Rooms/`). You edit them in the
Scene view with **SynthGame > City > Room Editor**; the game builds the room from the asset when a
scene loads, so there is nothing to rebuild after an edit.

## Quick start

1. Open *SynthGame > City > Room Editor*. Pick a layout in the field at the top (the eight lookbook
   rooms are there to copy from), or press **New…** for a 16 × 12 m slab.
2. Press **Game angle** to look at the room the way the game camera does (you can still orbit with
   Alt-drag; the preview shows all sides of every block).
3. Build with the modes below, then press **Playtest ▶**. It saves, builds `Room_Playtest.unity`
   with only this room, and starts the game.
4. To put the room in the run: *Room* tab → **Add to the city run** → **Rebuild City Demo scene**.
   The order is the `Run Rooms` list on `Assets/Game/Resources/SynthGame/CityKit.asset`.

The preview is not part of whatever scene you have open and is never saved with it. Undo/redo work
on every edit.

## Modes

| Mode | What you do |
|---|---|
| **Voxels** | Pick a block in the palette (each block is a top tile + side tiles). **Add**: click a face to put a block against it, drag to lay a flat layer; clicking empty space builds at the *work plane* (height 0 = floor level; `,` and `.` move it). **Erase**, **Paint** (retype existing blocks), **Box** (drag a rectangle, release to fill it *Box height* cells out from the face; Shift-release carves), **Vines** (how overgrown a wall is, 0–3), **Pick** (or Ctrl/Cmd-click) to take a block type from the room. `[` `]` change the brush size. Shift with Add erases. "New block type" combines any three tiles. |
| **Props** | Choose a sprite (trees, bushes, lanterns, furniture, instruments…), click to stand it on whatever is under the cursor. Click a prop to select, drag to move, Delete or Shift-click to remove. *Solid* makes it block movement and shots; *Hanging* hangs it below the point. |
| **Lights** | Click to place a point light above the surface (colour presets, intensity, radius, flicker). Lights colour the pixels around them and get a soft glow; lantern and lamp-post sprites are props you place separately. 32 per room. |
| **Spawns** | Choose an enemy and a wave, click the floor. Waves spawn in order when the player enters; the exit opens when the last one is beaten. A room with no spawns is a safe zone with its exit open. |
| **Markers** | Player start and exit gate (and which way the gate faces). |
| **Room** | Name, tier preset (**Apply** copies a tier's lighting, fog and sky; then tune the copy under *Look*), detail boxes, wires, validation warnings, run membership. |

**Walkable** (top bar) tints the floor green, obstacles red and pits blue.

## What the game makes of your voxels

Cells are 0.5 m. For each column of the grid:

- anything solid in the first 2 m above the ground → **obstacle** (blocks movement, shots and sight);
- otherwise, solid directly below the ground plane → **floor**;
- otherwise → **pit**: water, a channel, the drop off a ledge. Blocks walking, but notes and enemy
  bullets fly over it.

Blocks 2 m up and higher never collide, so awnings, bridges overhead and roofs are free decoration.
All walkable floor is at height 0; build floors as the layer just under the work plane. Give a
ledge some depth (a few cells of cliff below the floor) so its edge reads.

*Detail boxes* (Room tab) are free-form boxes for things thinner than a voxel or far outside the
room: signs, tarps, posts, the city below. They are visual unless marked *solid*.

## Tips

- The *Room* tab warns when the start, the exit or a spawn can't be reached. Spawns closer than
  about 3 m to the player are mirrored across the room at runtime, so keep them away from the start.
- Lighting is stepped along each colour's palette ramp, so a few well-placed lights do more than
  many; emissive tiles (lit windows, neon signs) glow on their own.
- To start from a lookbook room, duplicate its asset in the Project window and open the copy.
  Re-running *Import Lookbook Mock (kit + rooms)* overwrites the eight originals, not your copies.
