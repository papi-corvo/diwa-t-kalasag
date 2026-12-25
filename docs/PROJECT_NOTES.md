# Diwa't Kalasag — Project Notes

Last updated: 2026-12-25

## What the game is

A 2D side-view game set in the **Spanish colonial era in the Philippines**.
The gameplay loop is inspired by **Kingdom Two Crowns**: a lone leader walks
the land, recruits villagers, assigns jobs, and builds structures to keep the
settlement alive.

Setting rules:

- The world is the Spanish colonial Philippines. No folklore creatures
  (no aswang, tikbalang, diwata, and so on). The threats, when they come,
  must come from that era and setting (for example Guardia Civil, Spanish
  soldiers, or tulisan/bandits).
- Keep names and art in that era. Current test names: Siga, Kababayan,
  Manggagawa, Magsasaka, Tanod, Bahay Kubo, Bakod, Bukid, Bantayan.

## Engine and how to run

- Godot **4.8** stable, Mono (C#), renderer GL Compatibility, .NET 10.
- Main scene: `Scene/world.tscn`.
- Run from the editor (F5) or `dotnet build "Diwa-t Kalasag.csproj"` then run.
- Editor addons: `addons/godot_mcp`, `addons/godot_ai`, `addons/GodotTogether`.
- Autoload `MCPRuntimeProbe` exists only for the MCP playtest tools
  (`addons/godot_mcp/`). It is not game code.

## Controls

| Key | Action (Input Map name) |
|---|---|
| A | Walk left (`Left`) |
| D | Walk right (`Right`) |
| Shift | Sprint (`Sprint`), 85 px/s instead of 50 px/s |
| E | Interact / recruit (`Interact`) |
| Q or Esc | Quit the game (`QuickExit`) |

The player moves in `_PhysicsProcess`. There is no jump yet.

## Scene layout — `Scene/world.tscn`

```
World (Node2D, Script/World.cs)
├─ Background (Node2D, visible = false)
│  ├─ ParallaxLayer  (Parallax2D) → Sprite2D
│  ├─ ParallaxLayer2 (Parallax2D) → Sprite2D
│  └─ ParallaxLayer3 (Parallax2D) → Sprite2D
├─ TileMap_Layers (Node2D)
│  ├─ Grass (TileMapLayer, z_index 3)
│  ├─ Dirt  (TileMapLayer, z_index 2, position y 64)
│  ├─ Tree  (TileMapLayer)
│  └─ Wall  (TileMapLayer)
├─ Ground (StaticBody2D, position 0, 64)
│  └─ CollisionShape2D (WorldBoundaryShape2D → floor line at y = 64)
├─ Ilog (Polygon2D, z_index 3, Script/Ilog.cs, Shaders/ilog_water.gdshader)
│  └─ Name (Label, "Ilog")
├─ YSort (Node2D, y_sort_enabled)
│  ├─ TestPlayer (instance of Scene/test_player.tscn, z_index 1)
│  └─ TestSubjects (Script/TestSubjects.cs)
│     ├─ Siga      (StructureTest, built)
│     ├─ Bantayan  (StructureTest, Kind 1, built)
│     ├─ BahayKubo (StructureTest, Kind 2, blueprint)
│     ├─ Bukid     (StructureTest, Kind 3, blueprint)
│     ├─ Bakod     (StructureTest, Kind 4, blueprint)
│     └─ Kababayan1..4 (NpcTest, Kababayan)
└─ HUD (CanvasLayer)
   ├─ FPS  (Label, top-left, "FPS: 60")
   ├─ Info (Label, under FPS, "Ani: N")
   └─ Hint (Label, bottom-left, "E: recruit Kababayan")
```

### Player — `Scene/test_player.tscn`

```
TestPlayer (CharacterBody2D, Script/PLayerMovement.cs)
├─ AnimatedSprite2D (idle / walk)
├─ CollisionShape2D (CapsuleShape2D)
└─ Camera2D (position 0,-26; zoom 4,4; process_callback = Physics; no smoothing)
```

The camera is a child of the player and is locked to it. Position smoothing is
off on purpose: smoothing left the camera at fractional pixel positions and
made the 4x pixel art shimmer.

## Scripts

| File | What it does |
|---|---|
| `Script/PLayerMovement.cs` | Player movement (speed 50, sprint 85), gravity, sprite flip, idle/walk animation, QuickExit quit. |
| `Script/World.cs` | Sets the `HUD/FPS` label text each frame. |
| `Script/TestSubjects.cs` | Test bed logic: finds the nearest Kababayan in 42 px, recruits on `Interact`, gives jobs, counts Ani, updates `HUD/Info` and `HUD/Hint`. |
| `Script/Npc.cs` | One NPC with a role (Kababayan, Manggagawa, Magsasaka, Tanod). Horizontal walking only. Shapes and name label are set in code. |
| `Script/Structure.cs` | One structure with a kind (Siga, Bantayan, BahayKubo, Bukid, Bakod) and state Blueprint → Building → Built. Build bar, label, collision. |
| `Script/Ilog.cs` | Tool script on `Ilog`. Sets the shader `surface_y` to the top edge of the drawn water shape, so the river can be moved, scaled or reshaped. |

## Test subjects (placeholder shapes for NPCs and structures)

These stand in for real NPCs and structures until pixel art is ready. They are
plain Godot shapes with a name label. The prefabs are:

- `Scene/TestSubjects/NpcTest.tscn` — `Node2D` + `Body` (Polygon2D) + `Carry` (Polygon2D) + `Name` (Label).
- `Scene/TestSubjects/StructureTest.tscn` — `StaticBody2D` + `Body` + `CollisionShape2D` + `Name` + `ProgressBg` + `ProgressFill`.

### Places (nodes in `YSort/TestSubjects`)

| Node | Kind | Start | Position | Shape |
|---|---|---|---|---|
| Siga | 0 | built | 160, 64 | orange block 24x14 (the camp / recruitment point) |
| Bantayan | 1 | built | 290, 64 | brown block 22x58 (guard post) |
| BahayKubo | 2 | blueprint | 350, 64 | brown block 40x28 |
| Bukid | 3 | blueprint | 420, 64 | green plot 46x8 |
| Bakod | 4 | blueprint | 500, 64 | grey block 52x34 |

Every place node sits with its feet on the ground line y = 64. Blueprints show
as a see-through blue shape with "(blueprint)" in the label and no collision.
Built places show their own colour and name.

### Villagers (nodes `Kababayan1..4`)

Start at x = 190, 208, 226, 244 on y = 64. As Kababayan they patrol 12 px left
and right of home at 16 px/s.

| Role | Value | Shape | Job |
|---|---|---|---|
| Kababayan | 0 | tan circle, r 6 | Idles/paces. Press E within 42 px to recruit. |
| Manggagawa | 1 | blue rectangle 12x16 | Walks to a blueprint, stands 30 px left of it, adds 25%/s (4 s per build). Takes the next job when done. |
| Magsasaka | 2 | green circle, r 6 | Walks to the Bukid (x - 36), works 3 s, carries a yellow crop mark to Siga (x + 26), +1 Ani. Repeats. |
| Tanod | 3 | red circle, r 6.5 | Walks to the Bantayan (x - 26) and stands guard. No combat yet. |

### Job rules

On recruit (E), and again when a Manggagawa finishes a build, the villager takes
the first open job in this order:

1. Blueprint (not Siga) that has no Manggagawa yet → **Manggagawa**.
2. Built Bukid with no Magsasaka yet → **Magsasaka**.
3. Built Bantayan with no Tanod yet → **Tanod**.
4. Nothing open → stays **Kababayan** and paces near Siga.

Job assignment lives in `TestSubjects.TryGiveJob`. Walking speed is 40 px/s.
NPCs do not collide with anything; they walk on the ground line only.

### Collision note

Structures are `StaticBody2D` on **collision layer 2, mask 0**. The player
(layer 1) walks through them on purpose: the player can only walk left/right,
so a solid structure would block the path to the camp. Collision is enabled
only when a place is built. Change `Structure.cs` if structures should block
the player again.

## Water shader — Ilog (test river)

`Shaders/ilog_water.gdshader` (canvas_item) draws the pixelated river water in
the style of Kingdom's water (Noio's "sexy water"):

- Reflection: reads the screen above the waterline, flips it around the surface
  line, and draws it inside the river rectangle.
- Waves: three rolling sine layers with different speeds and directions, added
  together. They roll in place; there is no current.
- Perspective: wavelength and wave height grow with depth (`persp`), so rows near
  the bottom roll longer and taller.
- Pixel look: every sample is rounded to whole world pixels, so the 4x zoom keeps
  hard pixel steps. No textures are used; all waves are math.
- Colour: shallow to deep water colour, bright crest lines, rolling sparkles, and
  a breathing foam line on the surface.

Node: `World/Ilog` (Polygon2D, z_index 3, `Script/Ilog.cs`). Material:
`ShaderMaterial_ilog`. Its position, scale and polygon are free: the style
does not depend on them.

The river can be moved, scaled or reshaped without deforming the look:

- All waves, crests, sparkles and foam are computed from world coordinates, so
  the pattern keeps its size when the polygon is stretched or the node is
  scaled. Widening adds more water at the same scale.
- `Script/Ilog.cs` (tool script) sets `surface_y` to the top edge of the drawn
  shape. The reflection line and the foam line always sit on the top edge, in
  the editor and in the game.
- `depth_range` is a style constant (100 world px), not the height of the river.
  Rows deeper than 100 world px keep the bottom look, so a deeper river only adds
  more water below. A shallower river shows only the top rows of the default look.
- Pixel size and screen mapping follow the camera zoom and window size by
  themselves. No uniform needs to match the camera.
- Copy the node to make more rivers or pools at any height. They line up
  seamlessly side by side, because the waves use world coordinates.
- The `Name` label is a child of `Ilog`, so scaling the node also scales the
  label.

| Uniform | Value | Meaning |
|---|---|---|
| surface_y | (auto) | World y of the water surface; set by `Script/Ilog.cs` |
| depth_range | 100 | World px depth of the perspective and colour fade (style) |
| pixel_size | 1 | One drawn block in world px |
| wave_strength | 3 | Wave displacement in world px at the bottom |
| wave_speed | 1 | Wave speed multiplier |
| reflectivity | 0.62 | How much of the flipped scene shows vs. water colour |
| sparkle_strength | 0.9 | Glint strength |
| shallow_color / deep_color / foam_color | colours | Water palette |

Only things drawn before the water appear in the reflection: the river has
z_index 3, so the player (z_index 1), the tiles and the NPCs are mirrored. The
reflection samples the screen texture, so the river must be inside the camera
view to read correct pixels. Rows that mirror content above the top of the
screen repeat the top screen row.

## Project settings changed

In `project.godot`:

- `rendering/textures/canvas_textures/default_texture_filter=0` — Nearest (pixel art).
- `rendering/2d/snap/snap_2d_transforms_to_pixel=true` — rounds drawn nodes to whole pixels.
- `physics/common/physics_interpolation=true` — smooth motion between physics ticks.

Do not turn on `snap_2d_vertices_to_pixel` together with transforms snap.

## Art assets already in the project

- `Assets/From_Aseprite/`: Player.png, CharSet-Sheet.png, NPC'S.png, structures.png, Grass.png, PlatformGrass.png, BG_Terrainnnn.png, UI's.png, SkeletonFrame.png, SkeletonFrame1.png (plus .aseprite sources).
- `Assets/background/`: background_layer_1.png, background_layer_2.png, background_layer_3.png (used by the hidden Background layers).

## Known limits and next ideas

- No enemies yet. Era-appropriate threat ideas: Guardia Civil / Spanish soldiers or tulisan. The next wave should use the same test shapes.
- No jump, no pathfinding, no save/load, no combat balance.
- The player can walk off the drawn map (the floor is an infinite line) and the camera has no limits.
- Tree and Wall tile layers sit outside `YSort`, so the player always draws in front of them.
- Kababayan 1–4 stand close, so their name labels overlap a bit.
- The test river `Ilog` has no collision: it is a placeholder shape, not a
  painted tile layer. The player walks on the ground line y = 64, which is not
  tied to the top of the river shape.
- `Background` parallax layers stay hidden (as before the scene cleanup).

## Git state at the time of writing

- Only commit: `977dcdb Initial commit`.
- Uncommitted work: scene cleanup (`Scene/world.tscn`, `Scene/test_player.tscn`), camera fix and project settings (`project.godot`), test subjects (`Script/Npc.cs`, `Script/Structure.cs`, `Script/TestSubjects.cs`, `Scene/TestSubjects/`), the river water shader (`Shaders/ilog_water.gdshader`, `Script/Ilog.cs`, `Ilog` node in `Scene/world.tscn`), docs (`docs/PROJECT_NOTES.md`), and editor addons.

## Aseprite live bridge (outside the game repo)

- Server and Aseprite extension live in `../tools/aseprite-mcp` (sibling of this repo, not committed).
- Extension installed in Aseprite 1.3.2; pairing token in `~/.config/aseprite-mcp/token`; port 9123.
- Call tools from the terminal: `cd "../tools/aseprite-mcp" && node mcp-call.mjs <tool> ['json']` (helper starts the server, waits for Aseprite, runs one tool, stops). `--list` shows all tools; `aseprite_help` prints the usage guide.
- Needs Aseprite open with File > MCP Bridge window kept open. The extension reconnects on its own (up to 5 s).
- Do not add a second aseprite-mcp server in the chat client at the same time: one server per port 9123.
