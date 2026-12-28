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
| E | Interact: open the store table panel near the table; else open the recruit hand panel near a Kababayan; else open the purse alone. E also closes an open panel or purse (`Interact`). Ground coins need no key: the player picks them up by walking up to them |
| Left mouse | Click the shut pouch to open it alone; click the X on the open pouch to shut it; drag coins |
| R | Reset the table/hand test; in the table panel it also resets the purse and clears dropped coins |
| Esc | Close the open panel or purse (`ui_cancel`); otherwise quit with QuickExit |
| Q or Esc | Quit the game (`QuickExit`) — Esc does not quit while a panel or the purse is open |

The player moves in `_PhysicsProcess`. There is no jump yet.

### Movement feel (glide to stop)

The player and the NPCs ease to a stop, like Kingdom Two Crowns, instead of
halting on the same frame.

- Player (`PLayerMovement.cs`): `Accel` 600 px/s², `Decel` 140 px/s².
  Let go at 50 px/s → stops in 0.36 s after about 9 px. Let go at sprint
  85 px/s → 0.61 s after about 26 px. Turn around: brake to 0, then step the
  other way, about 0.44 s in total. The walk pose stays on while
  `|velocity.X| > 6` px/s (about 0.3 s after let go at walk speed); idle
  starts when slower.
- NPCs (`Npc.MoveX`): speed is `min(speed, √(2 · 60 · distance))`, so the walk
  eases off over the last `speed² / 120` px: about 3.3 px at 20 px/s (0.33 s)
  and about 1.6 px at 14 px/s (0.23 s). The NPC lands exactly on its spot
  (stand, farm, drop, guard post). Kababayan also stands a random 1.2–1.9 s
  (`PatrolPauseMin` / `PatrolPauseMax`) at each end of its patrol before it
  turns back; that is long enough to show a full idle breath (one loop is
  1.33 s).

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
│  ├─ WorldCoins (Script/WorldCoins.cs: dropped ground coins, river splash layer)
│  └─ TestSubjects (Script/TestSubjects.cs)
│     ├─ Siga      (StructureTest, built)
│     ├─ Bantayan  (StructureTest, Kind 1, built)
│     ├─ BahayKubo (StructureTest, Kind 2, blueprint)
│     ├─ Bukid     (StructureTest, Kind 3, blueprint)
│     ├─ Bakod     (StructureTest, Kind 4, blueprint)
│     ├─ Kababayan1..4 (NpcTest, Kababayan)
│     └─ Guardia1 (NpcTest, Guardia, patrols both sides: x 64..564)
└─ HUD (CanvasLayer)
   ├─ FPS  (Label, top-left, "FPS: 60")
   ├─ Info (Label, under FPS, "Ani: N")
   ├─ Hint (Label, bottom-left, "E: recruit Kababayan")
   ├─ Labels (Control, Script/WorldLabels.cs: place names, NPC role names, "!")
   └─ Purse (Control, Script/Purse.cs: store table prompt, panel, purse — drawn over Labels)
```

### Player — `Scene/test_player.tscn`

```
TestPlayer (CharacterBody2D, Script/PLayerMovement.cs)
├─ AnimatedSprite2D (idle / walk)
├─ CollisionShape2D (CapsuleShape2D)
└─ Camera2D (position 0,-26; zoom 3,3; process_callback = Physics; no smoothing)
```

The camera is a child of the player and is locked to it. Position smoothing is
off on purpose: smoothing left the camera at fractional pixel positions and
made the 4x pixel art shimmer.

## Scripts

| File | What it does |
|---|---|
| `Script/PLayerMovement.cs` | Player movement (speed 50, sprint 85), accel/decel glide to stop, gravity, sprite flip, idle/walk animation, QuickExit quit. `Frozen = true` while the HUD table panel is open: no walking, and Esc does not quit. |
| `Script/WorldLabels.cs` | HUD text for world things, drawn in screen pixels (sharp at any zoom) with a dark outline: place names from `Structure.LabelText` at `Structure.LabelAnchor`, NPC role names from `Npc.RoleName` at `Npc.LabelAnchor`, and the "!" mark while `Npc.MarkVisible` at `Npc.MarkAnchor`. The world `Name` Labels in the prefabs are hidden; `mouse_filter` is Ignore so the purse still gets mouse input. `HUD/Labels` comes before `HUD/Purse`, so the open table panel covers the labels behind it. |
| `Script/World.cs` | Sets the `HUD/FPS` label text each frame. |
| `Script/TestSubjects.cs` | Test bed logic: finds the nearest Kababayan in 42 px (`RecruitTarget`, the arrow follows it), gives jobs, counts Ani, updates `HUD/Info` and `HUD/Hint` ("E: Pay 10 to recruit Kababayan", hidden while the purse panel is open). Recruiting goes through the hand coin panel: `Purse.OpenRecruit` opens it, and `Recruit(npc)` runs after the price is paid (`RecruitPrice` 10). Also `PlayerOffsetFrom` and `NpcGapAhead` for NPC reactions and spacing. |
| `Script/Npc.cs` | One NPC with a role (Kababayan, Manggagawa, Magsasaka, Tanod, Guardia). Horizontal walking only, eases to a stop at the goal; Kababayan paces 6–12 px to either side of home and pauses 1.2–1.9 s at patrol ends. Guardia patrols the whole village: from 64 (left of Siga) to 564 (right of Bakod) at 16 px/s and pauses 0.5–1.1 s at each end. Shapes, tools (and the Guardia rifle) and shadow are set in code. The `Name` label is hidden; `RoleName`, `LabelAnchor`, `MarkVisible` and `MarkAnchor` feed `WorldLabels` (role name and "!"). Notices the player, hops and shows a "!" on job changes, and keeps 11 px behind other NPCs. |
| `Script/Structure.cs` | One structure with a kind (Siga, Bantayan, BahayKubo, Bukid, Bakod) and state Blueprint → Building → Built. Build bar, collision. The `Name` label is hidden; `LabelText` / `LabelAnchor` give the text and world point for `WorldLabels`. |
| `Script/Ilog.cs` | Tool script on `Ilog`. Sets the shader `surface_y` to the top edge of the drawn water shape, so the river can be moved, scaled or reshaped. |
| `Script/StoreTable.cs` | Store table, world side: a small side-view table (32x13 world px) with a payment box at `world.tscn` position (100, 64), drawn in code. `PlayerNear` is true when the player is within `InteractRange` (28 world px). `PromptScreenPos()` gives the screen point at the top middle of the world box; the HUD draws the interaction label there. It hides while the panel is open. Holds the box coins, `Price` (12), `InBoxTotal`, `Paid` signal; the world box frame turns green when paid. Also owns the HUD panel layout in screen pixels (set by `Purse.SetScreenSize`): `PanelRect`, `TableOrigin`, the isometric mapping (`PlaneToScreen`, `BoxToScreen`, `ScreenToBoxFloor`, `ScreenDeltaToBoxDelta`) and the coin physics. |
| `Script/Purse.cs` | Purse, store table and recruit hand, HUD side: a `Control` on `HUD` (`world.tscn`), drawn in screen pixels so all text is sharp. The purse is always on the left edge as a Filipino abaca (sako) drawstring pouch, drawn in code: weave dashes, a banig woven band (rust with cream stitches), a rolled hem, gathered folds, and a braided cord with a gold knot and two tassels. Shut, it is a tied sack that swells with the coins in it. Open, its mouth shows the inside and the coins. The purse holds 9 coins (1,1,1,5,5,5,10,10,25, total 63) in a round container (`PouchRadius` 60 around `PouchCenter`; coin centers stay within `PouchRadius - PurseRadius` 45). The coins fall with gravity, collide as circles (three passes), bounce and slide on the round cloth wall, pile on the cloth or on each other, hop in Z and settle facing the player; a coin that loses its support falls again. Opening the pouch jostles the coins so they resettle. The pouch opens by itself near the table or a Kababayan (recruit range), and shows its inside for 1.2 s after a walk-by pickup hops in (`PouchPeekTime`). Shut, click the sack or press E with nothing else in reach to open it alone (loose purse mode, player frozen); the X badge at the top right, E or Esc shuts it. Near the table it draws "E: Pay at the table" over the world box; E opens the table panel on the right (top-down isometric table and box) with the pouch open. Drag a coin from the pouch into the box; the mouse speed at release becomes the throw. Drag a box coin back to the pouch. Exact price pays (`Paid` signal), overpay shows "Too much", `R` resets table, purse and dropped coins, E or Esc closes the panel. Recruit mode: near a Kababayan, E opens a panel with an open hand (grey sleeve, fingers, thumb, palm) with the pouch open; drag coins onto the palm. Exact price shows "Paid!" for 0.5 s, the coins are spent, the panel closes and `TestSubjects.Recruit` runs. Unpaid coins go back to the purse on close (a coin that does not fit falls on the ground at the player's feet); `R` resets the hand. A coin let go over the world (not the box, palm or panels) becomes a world coin: ground or river. |
| `Script/WorldCoins.cs` | Dropped coins in the world (`YSort/WorldCoins`). Ground coins fall, hop, flip and rest on the ground line (y = 64). Walking up to a coin picks it up for the pouch when the pouch has room: `TryWalkOver(playerX, playerDir)` takes the nearest ground coin within 22 px in front of the walking player, so a coin at the feet stays on the ground; `HasPickupNear(playerX)` reports a coin within 22 px. A coin dropped over the drawn river shape skips three times to the right on the water (each skip lower), then sinks and fades away. Each hit pushes the water springs (rows of springs per depth, like the prime31 2D water model, so the push spreads out as waves), throws up small foam droplets (1 px specks that fall back) and starts a flat ripple ring that spreads out on the surface. River effects draw on a child `RiverFx` at z_index 4 so they show above the dirt and water tiles. `ClearAll` removes dropped coins when the purse resets. |
| `Script/HandCoins.cs` | Coin physics for the recruit hand (palm space: x = screen x, y = screen y / 0.62). Same rules as the store box coins (slide, coin hits, hop, flip, rest), with the palm ellipse rim (`PalmA` 96, `PalmB` 46 / 0.62) instead of the box walls. Used by `Purse`. |

### Box coin physics (`StoreTable`)

Coins in the box are simulated in floor space (box floor 150x104 floor px, coin radius 13)
and drawn isometrically by `Purse.DrawBoxCoin`. The throw strength comes from the mouse
speed while dragging (smoothed, `ThrowScale` 0.55, capped at `MaxThrow` 680 floor px/s):

- Slide: velocity drops by `SlideDecel` 560 floor px/s²; a fast throw slides across the box.
- Walls: hitting a box wall mirrors that velocity part and keeps `WallRest` 0.55 of it.
- Coin hits: overlapping coins are pushed apart and share speed along the hit line (`CoinRest` 0.45).
- Hop: `Z` and `VelZ` under gravity 900 screen px/s²; each landing keeps `HopRest` 0.45.
- Flip: `Flip` angle turns at `FlipSpeed` (from the throw strength); drawn as a squash by
  `|cos(Flip)|`, so the coin goes edge-on and back. It eases flat when the coin calms down.
- Rest: below `RestSpeed` 10 floor px/s with no hop, the coin lies flat and stops (`Resting`).

| Screen point | Panel point |
|---|---|
| Table floor (fx, fy) | `TableOrigin + (fx - fy*0.42, fx*0.16 + fy*0.62)` |

## Recruit hand minigame (`Purse` + `HandCoins`)

A Kababayan is not recruited with a single E press any more. Near one (42 px),
the HUD hint reads "E: Pay 10 to recruit Kababayan" and the arrow points at the
target. The pouch is already open beside the hand. E opens the hand panel (`Purse.OpenRecruit`):

- Panel: "Recruit Kababayan", "Price: 10", the open hand and "In hand: X / 10".
  The palm center is at panel top + 190 px, half-width 96 px, half-height 46 px.
- Drag a purse coin onto the palm: the drag speed becomes the toss (same
  `ThrowScale` 0.55 limit), and the coin slides, bounces off the palm rim,
  hops and flips until it rests. Drag a palm coin back to the purse.
- Exact price (`HandCoins.Total == TestSubjects.RecruitPrice`) → "Paid!"; no
  more coins can be moved. After 0.5 s the panel closes, the paid coins are gone
  from the purse, and the Kababayan takes a job (`TestSubjects.Recruit`, same
  job order as before).
- Overpay shows "Too much". E or Esc closes the panel; coins on the palm go
  back to the purse. `R` resets the hand.

## Purse states and world coins

- The purse is always on the left edge as an abaca (sako) pouch with a banig band. Shut, it is a
  tied sack that swells with the coins in it; its coins are hidden and cannot be taken. Open,
  its mouth shows the inside and the coins piled up in the round pouch. Near the table or within
  recruit range of a Kababayan the pouch opens by itself (the player can still walk). After a
  coin hops in from a walk-by pickup, it shows its inside for 1.2 s (`PouchPeekTime`), then
  shuts again when the player is out of range.
- Open the purse alone by clicking the shut sack or pressing E when no table or Kababayan is in
  reach (loose purse mode: the pouch shows its inside and the player cannot walk). The X badge
  at the top right of the open pouch, E or Esc shuts it.
- Near the table or a Kababayan, E opens that panel and the pouch stays open beside it. E/Esc
  closes the whole panel; the pouch shuts when the player walks out of range.
- One rule: the ground keeps a coin, the river loses it, the box and the hand spend it at their
  exact price.
  - Box: same as before. Exact price pays and locks the box; "Too much" can be sent back.
  - Recruit hand: same as before. Exact price pays, the newcomer takes the coins and joins.
  - Ground: a coin let go over the world becomes a world coin at the mouse point. It drops,
    hops and rests on the ground line (y = 64). Walking up to a ground coin (within 22 px, in
    front of the walking player) hops it into the pouch (`WorldCoins.TryWalkOver`); the pouch
    shows its inside while the coin drops in. A coin at the player's feet stays on the ground.
    A full pouch (9 coins) takes no more coins: the coin stays on the ground.
  - River: a coin let go over the drawn river shape goes to the water. It skips three times to
    the right on the water (lower each time). Each hit pushes the water springs (spring-based ripples, like the prime31 2D water model), throws up foam droplets and a flat ripple ring, then the coin sinks and fades away. It is
    gone for good (until R in the table panel resets the purse test).
  - A coin let go over the table or hand panel (not the box or palm) goes back where it came
    from. A coin let go on the pouch (open mouth or shut sack) goes into the purse.
- E order: open the table, open the recruit hand, else open the purse.
  The HUD hint uses the same order: the table's world prompt,
  "E: Pay 10 to recruit Kababayan", or "E: Open purse".
- `R` in the table panel resets the 9-coin purse, the table and the hand, and clears dropped coins.

## Test subjects (NPC sprites and placeholder structure shapes)

NPCs use their pixel art. Structures still use plain Godot shapes with a name
label until their art is ready. The prefabs are:

- `Scene/TestSubjects/NpcTest.tscn` — `Node2D` + `Shadow` (Polygon2D, drawn first, behind the sprite) + `AnimatedSprite2D` + `Carry` (Polygon2D) + `Name` (Label) + `Marker` (Node2D with `Outline` and `Fill` Polygon2D, the recruit arrow). `Tool` and `Mark` ("!") are added in code.
- `Scene/TestSubjects/StructureTest.tscn` — `StaticBody2D` + `Body` + `CollisionShape2D` + `Name` + `ProgressBg` + `ProgressFill`.

### NPC animations

All NPCs use the grey-shirt man sheet `Assets/From_Aseprite/animations-Sheet.png`
(128x64, 4 columns x 2 rows, 32x32 cells). The `AnimatedSprite2D` in
`NpcTest.tscn` has two 4-frame looping animations, timed as authored in
`animations.aseprite`: `idle` at 3 fps (loop 1.33 s) and `walk` at 4.5 fps
(loop 0.889 s):

| Animation | Sheet row | Frames (9x25 regions, x at 12 / 44 / 76 / 108) |
|---|---|---|
| `idle` | top, y 4 | 4 frames, body bobs 1 px |
| `walk` | bottom, y 36 for frames 1 and 3, y 35 for frames 2 and 4 | 4 frames: stride left, pass, stride right, pass |

Every frame is cut 9x25 with the feet on the bottom row. The sprite has
`centered = false` and `offset = (-4, -25)`, so the feet sit on the node origin
(ground line y = 64). `Npc.cs` plays `walk` while the NPC moves and `idle`
while it stands. It flips the sprite, the carry box and the role tool to face
the walk direction.

Each role also carries a small tool drawn in code, the same way as the carry
box (1 px wood-brown shaft, steel head, right hand at x 5..6 px):

| Role | Tool | Shape (px, relative to the feet) |
|---|---|---|
| Kababayan | none | — |
| Manggagawa | hammer | 1x9 shaft, 7x3 head across the top |
| Magsasaka | hoe | 1x16 shaft, 4x3 blade at the bottom, pointing forward |
| Tanod | spear | 1x23 shaft, leaf tip up to 7 px above the head |

The Magsasaka puts the hoe away while carrying a crop (the carry box is drawn
in the same hand).

Work motion: `sprite.Position.Y` dips 1 px for the first 35% of each beat
while the NPC works (`WorkDip`) — every 0.24 s for the Manggagawa hammer
(`WorkBeatBuild`) and every 0.45 s for the Magsasaka hoe (`WorkBeatFarm`).
The carry box and the tool ride the same dip. While walking they sit 1 px
lower on the short frames (old sheet frames 2 and 4) so they stay in the
hand.

Walk speed and playback are tied together (`NaturalSpeed` = 9 px/s):
`SpeedScale = clamp(speed / 9, 0.6, 2.2)` while walking, and 1 while standing.
At `WalkSpeed` 20 px/s the walk plays at 2.2x (about 10 fps, 0.4 s per cycle);
at `PatrolSpeed` 14 px/s it plays at 1.56x (7 fps). This keeps the feet from
sliding, because the old 4-frame walk only covers about 8 px of stride per
cycle (9 px/s at its authored 4.5 fps). Each NPC starts on a random idle
frame, a random patrol direction and a random first pause, so four Kababayan
do not breathe or pace in sync. A Kababayan picks a random 6–12 px spot on the
other side of home at each patrol end.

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

Start at x = 190, 208, 226, 244 on y = 64. As Kababayan they pace 6–12 px left
or right of home at 14 px/s, with a random 1.2–1.9 s pause at each end.

| Role | Value | Look | Job |
|---|---|---|---|
| Kababayan | 0 | Grey-shirt man, `Kababayan` label | Idles/paces. Press E within 42 px to recruit. |
| Manggagawa | 1 | Grey-shirt man, hammer, `Manggagawa` label | Walks to a blueprint, stands 30 px left of it, hammers 25%/s (4 s per build). Takes the next job when done. |
| Magsasaka | 2 | Grey-shirt man, hoe, `Magsasaka` label | Walks to the Bukid (x - 36), hoes for 3 s, puts the hoe away, carries a yellow crop mark to Siga (x + 26), +1 Ani. Repeats. |
| Tanod | 3 | Grey-shirt man, spear, `Tanod` label | Walks to the Bantayan (x - 26) and stands guard. No combat yet. |
| Guardia | 4 | Grey-shirt man, rifle (wooden stock, steel barrel), `Guardia` label | Patrols both sides of the village: 64 (left of Siga) to 564 (right of Bakod) at 16 px/s, short pause at each end. Not recruited, no combat yet. `Guardia1` starts at x 420. |

### Alive behaviour

- Notice the player: a Kababayan within 40 px (`NoticeRange`) stops, turns to
  the player, and keeps looking 0.9 s (`NoticeHold`) after the player leaves.
  Then it goes on with its patrol.
- Hop and mark: an NPC hops 3 px for 0.22 s (`HopHeight`, `HopTime`) when it
  is recruited or takes a new job (`StartJob`), when it is left with no job
  (`BecomeIdle`), and when a Magsasaka drops a crop at Siga. A yellow "!"
  pops 3 px up over the head for 0.6 s (`MarkTime`) on `StartJob`.
- Ground shadow: a dark 12x4 px oval under the feet (alpha 0.32, `Shadow` in
  `NpcTest.tscn`). It is 85% as wide on the short frames (old sheet frames 2
  and 4), and during a hop it stays on the ground (moves down in local space
  by the hop height) and shrinks to 75% as the NPC reaches the top.
- Recruit arrow: a yellow down arrow with a dark outline (`Marker`) bounces
  1.3 px around y -47 above the Kababayan that E will recruit
  (`Npc.SetHinted`, set from `TestSubjects`). It hides as soon as the NPC is
  recruited or the player leaves the 42 px range. Popup text lines were left
  out on purpose.
- Personal space: an NPC step is clamped so it stays 11 px behind the nearest
  NPC ahead (`Spacing`, `TestSubjects.NpcGapAhead`), so a moving NPC ahead is
  followed smoothly at that gap. If the NPC ahead stands still, a Kababayan
  waits 0.5 s (`PatrolBlockedWait`), then turns back and picks a spot on the
  other side of home (if that side is also blocked it stays and tries again
  after a pause). Workers (Manggagawa, Magsasaka, Tanod) wait 1 s
  (`BlockedWait`), then walk past, because the other NPC may be working or
  looking at the player. Idle Kababayan never overlap.

### Job rules

When the recruit hand price is paid, and again when a Manggagawa finishes a build, the villager takes
the first open job in this order:

1. Blueprint (not Siga) that has no Manggagawa yet → **Manggagawa**.
2. Built Bukid with no Magsasaka yet → **Magsasaka**.
3. Built Bantayan with no Tanod yet → **Tanod**.
4. Nothing open → stays **Kababayan** and paces near Siga.

Job assignment lives in `TestSubjects.TryGiveJob`. Walking speed is 20 px/s, with
the glide to stop described under Movement feel. NPCs do not collide with
anything; they walk on the ground line only.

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
  line (nudged by the waves), lightly tints it toward the water colour, and lets
  it fade slowly with depth (`reflection_depth`, 48 world px). The river is calm:
  the bank, grass, player, table and buildings mirror clearly most of the way
  down the water. `reflectivity` 0.82 keeps the mirror strong.
- Flow: the river is seen from the side. The top edge is the far bank (land),
  the bottom edge is the near bank. The water flows along world x, left bank to
  right bank: `current_speed` (world px/s, positive = left to right) moves the
  wave crests, the foam line, the sparkles and the flow dashes downstream.
  Every flow line uses the same current, so the dashes stay flat (no sideways
  shear).
- Waves: three sine layers, all travelling downstream (+x, left to right) at
  the current speed x 0.95, 1.20 and 1.45, added together. Each layer is a rigid
  slide (phase depends on x - speed * t only), so fronts never shear, and the
  beats between layers also run downstream: no wave line creeps or looks like
  it moves against the current. They are gentle (`wave_strength` 1.8,
  `wave_speed` 0.8) and move the reflection only about half a world pixel, so the
  mirror stays almost straight. All crests lean downstream (to the right): lower
  rows sit ahead of higher rows, so the wave lines lean with the current and never
  cross like an X.
- Wave bands: a soft light band on each crest and a faint darker trough just
  ahead of it, both moving downstream with the waves.
- Flow dashes: short light lines on single world-pixel rows that slide downstream.
  Each row has its own seed, length and speed, and only some rows and cells hold
  a dash (`streak_strength`). Each dash has its own brightness. They are sparse
  and fade in near the surface, so the water reads as moving without looking
  like noise.
- Perspective: wavelength and wave height grow with depth (`persp`), so rows near
  the bottom roll longer and taller.
- Pixel look: every sample is rounded to whole world pixels, so the camera zoom
  keeps hard pixel steps. No textures are used; all waves are math.
- Colour: green-teal water palette (shallow `0.18, 0.47, 0.43`, deep
  `0.05, 0.21, 0.21`, less blue than before; each step uses the square root of
  depth), soft wave bands, sparse glints on the crests, and a breathing foam line
  on the surface.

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
- `depth_range` is a style constant (44 world px), not the height of the river.
  Rows deeper than 44 world px keep the bottom look, so a deeper river only adds
  more water below. A shallower river shows only the top rows of the default look.
  The visible river strip at the bottom of the screen is about 24 to 42 world px
  tall, so it shows the full range from shallow to deep.
- Pixel size and screen mapping follow the camera zoom and window size by
  themselves. No uniform needs to match the camera.
- Copy the node to make more rivers or pools at any height. They line up
  seamlessly side by side, because the waves use world coordinates.
- The `Name` label is a child of `Ilog`, so scaling the node also scales the
  label.

| Uniform | Value | Meaning |
|---|---|---|
| surface_y | (auto) | World y of the water surface; set by `Script/Ilog.cs` |
| flow_time | (auto) | Water time in seconds; set by `Script/Ilog.cs` (own clock, never jumps like `TIME`) |
| depth_range | 44 | World px depth of the perspective and colour fade (style) |
| reflection_depth | 48 | World px below the surface where the bank reflection fades out |
| pixel_size | 1 | One drawn block in world px |
| wave_strength | 1.8 | Wave displacement in world px at the bottom |
| wave_speed | 0.8 | Wave speed multiplier |
| current_speed | 8 | Downstream speed, world px/s (positive = left to right) |
| streak_strength | 0.45 | Strength of the flow dashes along the current |
| reflectivity | 0.82 | How much of the flipped scene shows vs. water colour |
| sparkle_strength | 0.5 | Glint strength |
| shallow_color / deep_color / foam_color | colours | Water palette |

Only things drawn before the water appear in the reflection: the river has
z_index 3, so the player (z_index 1), the tiles and the NPCs are mirrored. The
reflection samples the screen texture, so the river must be inside the camera
view to read correct pixels. Rows that mirror content above the top of the
screen repeat the top screen row.

## Day and night cycle (test)

`World/DayNight` (`CanvasModulate`, `Script/DayNightCycle.cs`) tints the whole
world canvas with one colour that changes over a 60 s day (`DayLengthSeconds`).
`StartTime` 0.36 starts in the morning; time of day 0 = midnight, 0.25 = sunrise,
0.5 = noon, 0.75 = sunset. The tint keys go midnight (cool blue 0.40, 0.47,
0.74), sunrise (warm 1.00, 0.76, 0.64), noon (white 1, 1, 1), sunset (1.00,
0.68, 0.52), dusk, and back to night, eased with smoothstep.

What the tint covers, and why it lines up:

- World canvas (tiles, `Ilog`, player, NPCs, structures, `WorldCoins` and its
  `RiverFx` splash layer): `CanvasModulate` tints them all with the same colour.
- River shader: the engine's `CanvasModulate` tints the river's final colour
  like every other world object, so the water colour, bands, dashes, glints and
  foam are not tinted in the shader. The reflection is the special case: it is
  sampled from the screen texture, which already holds the tinted land, and the
  engine then tints the output again. `DayNightCycle` sets the same colour as
  the `ambient_tint` shader uniform, and the shader divides the reflection
  sample by it. Result: land x tint, matched to the land it mirrors, no double
  darkening. (Note: in Godot 4.8 a canvas_item shader's `COLOR` does not carry
  `CanvasModulate`; the engine multiplies it in after the shader.)
- Parallax `Background` (CanvasLayer, layer -1, currently hidden): a
  `CanvasModulate` does not reach another `CanvasLayer`, so `DayNightCycle` sets
  `Modulate` on the CanvasItems under it to the same colour.
- Empty sky: the viewport clear colour is outside every canvas, so `DayNightCycle`
  multiplies the start clear colour (`RenderingServer.DefaultClearColor`) by the
  tint each frame. The sky therefore darkens with the world.
- HUD (`HUD` CanvasLayer: FPS, Info, Hint, world labels, purse, store table and
  recruit hand panels): not tinted, so text and the purse stay readable at night.
- Coins, picking up coins, drops, the table panel and the recruit hand have no
  dependency on the tint; they keep working the same at any time of day.
- Test hooks: call `SetTimeOfDay(t)` on `World/DayNight` to jump, or set
  `DayLengthSeconds = 0` to hold one time. `TintAt(t)` returns the colour.

## Project settings changed

In `project.godot`:

- `display/window/size/mode=3` — the game opens fullscreen (borderless, desktop size) in its own window. `viewport_width=1536` and `viewport_height=864` are the base window size. Because the game starts in fullscreen, the Godot 4.8 editor does not embed the run scene in its panel ("Game embedding not available when the game starts in fullscreen"); the run scene opens on its own screen. Do not set `display/window/size/mode` to windowed, or the game goes back into the editor panel.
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
