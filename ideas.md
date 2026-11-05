# Ideas & Roadmap

_Written 2026-10-29, after getting the night scene looking right._

---

## Where we are

What already works:

- **Movement:** a 1x1 tile grid with 0.3-second game ticks and click-to-move pathfinding (RuneScape-style).
- **Sprites:** procedural pixel-art sprites (trees, a customizable character, the torch and flame) plus the 8-direction hero sheet.
- **The `PixelLit` shader:**
  - one flat light color per art pixel
  - torch light in stepped rings
  - rim light when a light is behind a sprite
  - box-mapped "world pixels" on the ground and 3D objects
- **Shadows:** sprites cast real shadows through their hidden "shadow twin".
- **Atmosphere:** a generated night sky, moonlight, fog, heavy bloom on the flames, and tilt-shift depth of field.
- **Tools:** a one-click scene builder (Tools > 2D-HD > Build Sample Scene).

**The big realization:** the tick and tile system already in the game is the same foundation Old School
RuneScape uses, and OSRS has some of the most loved boss design anywhere. Every attack there is readable
because it happens *on tiles* and *on ticks*: "stand here, move on tick 3, don't be in the cross."
Pair that with HD-2D visuals and you have a real pitch:

> **Tick-based boss fights you can read like sheet music, in a world lit by torches.**

---

## The engine vision: three pillars

1. **Bosses are data.** You design attacks by drawing them as text and scheduling them in ticks. No new
   code per boss: you write a boss the way you'd write a recipe.
2. **Maps are pictures.** Draw a small PNG where 1 pixel = 1 tile, and a button turns it into a level.
   Then hand-decorate on top.
3. **Light is gameplay.** The lighting system is the best-looking thing in the project, so make it
   matter: torches you light and lose, darkness that hides attacks, rim light that reveals weak spots.

---

## Next steps (in order)

Each milestone leaves you with something playable. Sizes are rough: **S** = an evening,
**M** = a weekend, **L** = a couple of weekends.

### Milestone 1: Make the world editable
| Task | Size | Why |
|---|---|---|
| Turn Tree, Torch, Rock and Player into **prefabs** | S | Right now they only exist when the builder makes them. As prefabs you can drag them into any scene and edit one to update all. |
| Set the **Move increment snap to 1**, then Cmd-drag (Ctrl on Windows) objects that already sit on a tile center | S | They move one tile at a time and stay on x.5, z.5. Don't use absolute grid snapping: it lands on tile corners. |
| **Map from image** (`*_map.png` → scene, see the workflow below) | M | The fastest possible way to make levels. |
| Split the builder into **"Build Map"** (overwrites terrain) and a **"Decor"** root it never touches | S | So rebuilding a map doesn't erase what you placed by hand. |

### Milestone 2: Combat core
| Task | Size | Why |
|---|---|---|
| `Health` component (HP, take damage, die) | S | Everything else builds on it. |
| Click an enemy to walk up and attack it, with an attack speed in ticks | M | OSRS-style. Reuses the pathfinding. |
| Pixel **hitsplats** (damage numbers that pop up) | S | Instantly feels like a game. |
| **Hit feedback:** white flash on the sprite, tiny screen shake, a 1-frame hit-stop | S | This "juice" is most of what makes combat feel good. |

### Milestone 3: The boss framework (the heart of the engine)
| Task | Size | Why |
|---|---|---|
| **Telegraphs:** glowing danger tiles that count down in ticks, then hit | M | The core of every boss mechanic. |
| **ASCII attack patterns** (see below) | S | Design an attack by typing it. |
| **Boss timelines:** a list of "on tick N, do X" | M | Bosses become data, not code. |
| **Phases** at HP thresholds (new timeline, arena changes) | S | Turns a fight into a story. |
| **Tick debugger:** pause, step one tick, show upcoming danger tiles | M | Makes testing your own bosses fun instead of painful. |

### Milestone 4: The HD-2D signature (elevation and water)
| Task | Size | Why |
|---|---|---|
| **Tile heights:** cliffs, ledges and stairs, and movement that follows them | L | Layered cliffs are *the* HD-2D look, and they make maps far more interesting. |
| **Pixel water:** stepped ripples, with torch light reflected as pixel streaks | M | Water plus torchlight in the stepped lighting will look incredible. |

### Milestone 5: Atmosphere quick wins
- **A lantern on the hero:** a point light that follows the player. One line of setup, huge mood.
- **Embers** rising from torches and **fireflies** over the grass (pixel particles that glow under Bloom).
- **Wind:** a gentle wobble on the top rows of tree sprites, done in the shader.
- **Light-able torches:** walk past an unlit torch to light it. This doubles as the starter scene's goal (see below).
- **Day/night cycle:** swap moon ↔ sun, fade ambient and fog color, turn the torches on at dusk.

### Milestone 6: First real content
- The starter scene below, with its tutorial boss.

---

## Map-making workflow

### Is it hard? Do I need Blender?

**No, and mostly no.** The grid takes care of itself, for two reasons:

- **Walkability is automatic.** `PlayerController` decides whether a tile is blocked by checking for a
  collider on it. Anything with a collider blocks the tiles it covers, and nothing else is needed. You
  never "register" objects with the grid.
- **Textures are automatic on boxy shapes.** Any flat-faced 3D object using a PixelLit material with
  *World Pixels* turned on, plus a `SurfaceTexture` component, gets its texture laid out at 16 pixels per
  unit, the same size as the sprites. No UV unwrapping for ground, walls, cliffs or crates.

The only rule is to **think in whole tiles**: sizes in whole units, placed on tile centers (x.5, z.5).

### The three tiers (use them together)

| Tier | Tool | Use it for | Effort |
|---|---|---|---|
| 1. **Paint** | A pixel editor (Aseprite, Piskel, even Paint) | The whole layout: ground, paths, trees, rocks, torches, water, heights | Very fast |
| 2. **Place** | The Unity Scene view with snapping, plus prefabs | Hand-placed details: NPCs, chests, a special tree, boss spawn | Fast |
| 3. **Model** | ProBuilder (inside Unity) or Blender | Unique set pieces: a bridge, a ruined shrine, a staircase | Slower, so do it rarely |

### Day-to-day workflow

1. **Sketch the map** in a pixel editor at 1 pixel = 1 tile. A 64×64 image is already a big area.
2. **Paint with a legend.** Each color means something:

   | Color | Means |
   |---|---|
   | Green | Grass |
   | Tan | Dirt path (a different ground texture) |
   | Dark green | Tree (random seed) |
   | Gray | Rock |
   | Orange | Torch |
   | Blue | Water (blocked) |
   | Black | Nothing (edge of the world) |
   | Red | Player start |
   | Purple | Boss spawn |

   Later, a second image (`forest_height.png`) can hold tile heights as shades of gray, for cliffs.
3. **Save it** as `Assets/Maps/forest_map.png`. The `_map` suffix lets the importer set it up
   automatically (Read/Write, no blurring), just like `_sheet` files already are.
4. **Build:** Tools > 2D-HD > Build Map. It creates the ground, trees, rocks and torches.
5. **Decorate by hand** under the "Decor" object: drag in prefabs, and hold Ctrl (Cmd on Mac) while
   dragging to snap.
6. **Press Play** and walk around. Blocking already works because of the colliders.
7. **Iterate:** edit the PNG and rebuild. Your Decor survives.

Text maps work too, for small arenas. These use the same idea as the character templates in `CharacterSprite`:
```
"T T T T T T T",
"T . . f . . T",
"T . . . . . T",
"T f . B . f T",     T = tree, f = torch, B = boss, P = player start, # = rock
"T . . . . . T",
"T . . P . . T",
"T T T T T T T",
```

### If you do use Blender (or ProBuilder)
- **1 Blender unit = 1 tile.** Make footprints whole tiles (2×3, not 2.3×2.7).
- **Pivot at the bottom center** of the footprint, so it drops onto a tile cleanly.
- **Skip the UVs on boxy shapes.** Give it the `Rock` material plus a `SurfaceTexture` component (the component
  supplies the texture; the material alone renders plain white). This only works cleanly on flat, boxy faces.
  Slanted or curved surfaces will look stretched, so those still need real UVs or a new shader mode.
- **Add a BoxCollider** that covers exactly the tiles it should block.
- **Try ProBuilder first.** It's a free Unity package that models inside the editor with grid snapping.
  Use Blender only for organic shapes.

### What *is* hard (and is on the roadmap)
- **Elevation.** Movement currently assumes flat ground (y = 0). Cliffs and stairs need per-tile heights
  and movement that knows about steps (Milestone 4). This is the one place maps get more complicated.
- **Big maps.** One huge plane works for now. Much later, maps could be split into chunks that load as you walk.

---

## Boss engine design

### Building blocks
- **Tick:** the heartbeat (0.3 s). Every boss action lands on a tick.
- **Pattern:** a shape of tiles, drawn as text, relative to an anchor (the boss, the player, or the arena center).
- **Telegraph:** a pattern shown as warning tiles for N ticks, then it **hits**.
- **Timeline:** a list of `tick → action` lines that loops.
- **Phase:** a timeline plus changes to the arena, entered at an HP threshold.

### Drawing attack patterns
`O` is the anchor (the boss or the player), `X` is a danger tile and `.` is a safe tile.
```
Cross        Ring          Checker       Line (aimed at the player)
..X..        .XXX.         X.X.X         ..O..
..X..        X...X         .X.X.         ..X..
XXOXX        X.O.X         X.O.X         ..X..
..X..        X...X         .X.X.         ..X..
..X..        .XXX.         X.X.X         ..X..
```

### Writing a boss timeline
One simple text file per boss, editable while the game runs:
```
boss: Rockwarden
hp: 300

phase 1:
  tick 0:  telegraph Cross at boss for 3 ticks
  tick 5:  telegraph Ring at player for 2 ticks
  tick 9:  summon Pebble x2
  loop at tick 12

phase 2 (below 50% hp):
  arena: torches go out
  tick 0:  telegraph Checker at center for 3 ticks
  tick 3:  telegraph Checker (flipped) at center for 3 ticks   # stand where it just hit!
  loop at tick 8
```

### Player-side mechanics to choose from
- **OSRS-flavored:**
  - attack styles (melee, ranged, magic)
  - protection stances you switch on the right tick
  - eating food costs a tick
  - "tick-perfect" movement is rewarded
- **Octopath-flavored:**
  - bosses have **shields** with weaknesses (fire, light, pierce...)
  - hitting a weakness enough times **breaks** them: they're stunned for some ticks and take extra damage
  - fits perfectly into tick combat
- **Recommendation:** OSRS-style tick combat plus Octopath's shields and Break. It's readable, skill-based, and has
  a satisfying "I broke it!" moment.

### Tools that make it fun to create
- **Tick debugger:** pause, step tick by tick, and preview the next 5 ticks of danger tiles as ghosts.
- **Hot reload:** save the boss text file and the fight updates without stopping Play mode.
- **Practice arena:** a scene with a boss picker, infinite HP and a "restart phase" button.

---

## Boss ideas that show off the tech we built

- **The Moth Matriarch:** drawn to light, she snuffs torches one by one, and her telegraphs are only
  visible inside torch light. Relight torches to fight back.
- **Rockwarden:** a golem of stone blocks (real 3D cubes with the stone texture). Falling rocks are
  telegraphed by **real shadows** that grow on the ground before impact.
- **Your Shadow:** a boss made of the player's own shadow (we literally have shadow twins). It repeats
  your moves from 4 ticks ago, so the tile you stood on becomes the danger.
- **The Metronome:** a clockwork boss that **speeds up the tick rate** each phase (0.3 s → 0.25 s → 0.2 s).
  A boss that could only exist in a tick engine.
- **The Lantern Knight:** carries a lantern. Its armor has a weak point that only shows as a **rim-light
  glint** when the light is behind it, so you position yourself to see it.
- **Will-o'-Wisps:** a "Simon says" boss. Wisps light up floor tiles in a sequence, and you repeat it on the beat.
- **The Moon:** the final boss. The moonlight slowly turns red, fog closes in, and the arena shrinks
  as the darkness eats tiles from the edges.

---

## Starter scene ideas

### ⭐ Recommended: "The Last Lit Clearing"
Night. You wake beside a single burning torch in a small clearing. Every other torch in the world has gone
dark, and the fog beyond the clearing is thick.

- **Goal:** carry the flame and **relight torches**. Each one lights a pool of land, pushes the fog back a
  little and reveals more of the map. Light *is* progress.
- **Teaches:** click-to-move (walk to a torch), blocked tiles (trees and rocks), the camera (rotate to find
  hidden torches behind trees, and notice the rim light giving them away).
- **Ending:** lighting the last torch of the clearing wakes the **Rockwarden**, the tutorial boss.
  It only uses Cross and falling rocks, to teach "read the tiles, move on the tick."
- **Why it's right:** it's built entirely from things that already work (torches, fog, light pools, rocks)
  and makes the lighting, the best part of the game, the core mechanic.

### Alternatives
- **Lanternfall Village at Dusk:** a small hamlet with NPCs, a well and lanterns. The sun sets during the intro
  (day/night cycle) and the first enemies appear when it's dark. Cozier, and good for dialogue later.
- **The Moonlit Shrine:** a ruined shrine on a cliff with the moon huge behind it. Needs elevation first,
  but it would make the best title-screen shot.

---

## Game names

| Name | Vibe |
|---|---|
| **Cinderpath** ⭐ | A nod to *Octopath*, plus torches and embers. Short and memorable. |
| **Twelve Torches** ⭐ | Premise in the name: relight twelve torches, each guarded by a boss. |
| **Lanternfall** ⭐ | Cozy-melancholy. Works as a world or a town name. |
| Wickwarden | The hero as keeper of the flames. |
| Gloamreach | Dark-fantasy JRPG energy. |
| Emberwatch | Night watch, bonfires, vigilance. |
| Hollowmoon | The final boss is the moon. |
| Kindlewood | The forest of the starter scene. |
| Duskward | "Toward dusk" and "warding against dusk". |
| Tickborne | For the tick-combat crowd. |
| Moth & Lantern | Indie, storybook, a bit whimsical. |

**Favorite combo:** *Cinderpath* as the game, *Kindlewood* as the starter forest, *Lanternfall* as the
first village, and *Twelve Torches* as the structure of the quest.

---

## Parking lot (someday, not now)
- Dialogue boxes and NPCs with portraits (generated, of course)
- Inventory, food and equipment
- Save and load
- Music: chiptune vs orchestral HD-2D style (Octopath's soundtrack is a big part of its feel)
- Controller support
- A web build to share with friends
