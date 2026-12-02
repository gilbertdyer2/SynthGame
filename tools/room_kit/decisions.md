# Shared decisions for the overnight drafts (2026-12-02)

## Look (decided by the user)
- **Soft Stone** (Fez × Tunic): smooth darker planes, soft gradient light, violet shadows, lit top edges, dither only where light changes.
- **Mid-high detail**, with a little less noise on the ground. `shared/eng.js` already has quieter paving at detail 2: fewer speckles, fewer lighter slabs, less moss. Render at detail 2 with `LOOKS.stone`.
- Characters keep their current models (`shared/actors8.json`: player, e1 sousaphone, e2 nyatiti, e3 cornet, e4 bassoon, mb1 trombone mech, 8 facings each).

## Room system principles (from the user's feedback on the earlier room drafts)
The earlier drafts felt simple, over-engineered to mechanics rather than environmental and fun, didn't flow, were mostly indoors, and had overhead clutter (rafters) hiding enemies.
1. **Outdoors first.** Combat happens on open-sky terraces, plazas, streets, stairs and bridges. Indoor spaces are special: safe zones and the odd special room.
2. **Nothing overhead on a fighting floor.** No rafters, canopies, bridges or awnings over walkable combat floor. Overhangs are allowed only within about 1.5 m of a room's back edges, over planters, or over connectors (where they fade out).
3. **A seamless floor.** A stretch of the city is one continuous walk. Rooms are combat spaces joined by connectors (stairs, ramps, bridges, alleys), the camera never cuts inside a stretch, and there are no doors or fades.
4. **The climb is literal.** Every room is entered from below and left from above. Connectors are mostly stairs that gain 3–6 m. Now and then a room is itself a big stair (a fight on flights and landings). Seen from far away, the city is terraces stacked up a hill.
5. **Gates are grief veils, not doors.** Entering a room's floor starts its one wave, and its openings fill with a shimmering standing-wave veil (rose). Releasing the room dissolves the veils: the light lifts a little and a soft released tone joins the ambience.
6. **Tension and release.** Tight climbs, alleys and ledges lead into larger plazas and overlooks, but not on a fixed beat: sometimes two tight rooms in a row, sometimes two open rooms, with special rooms breaking the rhythm.
7. **Readable framing for the fixed camera** (yaw 45°: back edges at the top of the screen, front edges at the bottom).
   - Tall things (facades, retaining walls of the next terrace) stand behind a room's back edges.
   - Front edges stay low: parapets, drops, planters, low walls.
   - Centres stay open, and obstacles sit at the edges.
8. **Rooms don't need to be memorable.** Most are good, plain, environmental spaces. A few special rooms carry the memorable moments: Busker's Steps, Bandshell, melody-door puzzle, overlook, safe zones, workbench, bosses.

## World (from the brief, `look/brief.md`)
- The city is the last hub, and the people left.
- The player is the synth's manifestation, silent.
- The camp is a lush old festival field outside the city limits. The tour bus takes you to a different side entry each run.
- The climb runs from the low city (street music, jazz), through the market terraces and civic gardens, to the concert district and the amphitheater at the crown.
- Safe zones are warm and musical: recording studio, practice rooms, record shop, luthier.
