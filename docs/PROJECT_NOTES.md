# Diwa't Kalasag — Project Notes

Last updated: 2027-01-01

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
| E | Interact: open the store table panel near the table; else the nearest of the recruit hand, the teach menu and the craft menu (`TestSubjects.ActionNear`: Kababayan, teachable joined Kababayan, craft stone by the Siga); else open the purse alone. E also closes an open panel or purse (`Interact`). Ground coins need no key: the player picks them up by walking up to them |
| Left mouse | Click the shut pouch to open it alone; click the X on the open pouch to shut it; drag coins. In the craft and teach menus click a row; in Panday click or Space to strike; in Paghasa hold the button on the blade and drag left and right; in Paninimbang the mouse moves the finger under the spear |
| R | Reset the table/hand test; in the table panel it also resets the purse and clears dropped coins |
| Esc | Close the open panel or purse (`ui_cancel`); otherwise quit with QuickExit |
| Q or Esc | Quit the game (`QuickExit`) — Esc does not quit while a panel or the purse is open |
| 1 | Debug: hold Sunrise (0.27) |
| 2 | Debug: hold Morning (0.36) |
| 3 | Debug: hold Noon (0.50) |
| 4 | Debug: hold Afternoon (0.64) |
| 5 | Debug: hold Sunset (0.73) |
| 6 | Debug: hold Dusk (0.80) |
| 7 | Debug: hold Night (0.90) |
| 8 | Debug: hold Midnight (0.00) |
| 0 | Debug: run the day/night cycle again (240 s day) |
| T | Debug: cycle the rain Off → Light → Heavy → Off |
| H | Debug: show or hide the day/night and rain panel |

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
├─ Sky (CanvasLayer, layer -2)
│  └─ Stars (ColorRect, Shaders/sky_stars.gdshader: sky gradient, stars, test sun/moon, test clouds)
├─ Weather (CanvasLayer, layer 1)
│  └─ Rain (ColorRect, Shaders/rain.gdshader: rain streaks, ground and body splashes)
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
│     ├─ Pandayan  (StructureTest, Kind 5, blueprint)
│     ├─ Kababayan1..4 (NpcTest, Kababayan)
│     └─ Guardia1 (NpcTest, Guardia, patrols both sides: x 64..632)
└─ HUD (CanvasLayer, layer 2)
   ├─ FPS  (Label, top-left, "FPS: 60")
   ├─ Info (Label, under FPS, "Ani: N")
   ├─ Hint (Label, bottom-left, "E: recruit Kababayan")
   ├─ Labels (Control, Script/WorldLabels.cs: place names, NPC role names, "!")
   ├─ Debug (Control, Script/DebugControls.cs: day/night + rain test panel and keys; drawn under the purse panels)
   ├─ Purse (Control, Script/Purse.cs: store table prompt, panel, purse — drawn over Labels and Debug)
   └─ Craft (Control, Script/UI/CraftPanel.cs: craft menu, teach menu, Panday/Paghasa/Paninimbang minigames — drawn over Purse)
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
| `Script/WorldLabels.cs` | HUD text for world things, drawn in screen pixels (sharp at any zoom) with a dark outline: place names from `Structure.LabelText` at `Structure.LabelAnchor`, NPC role names from `Npc.RoleName` at `Npc.LabelAnchor`, and the "!" mark while `Npc.MarkVisible` at `Npc.MarkAnchor`. The world `Name` Labels in the prefabs are hidden; `mouse_filter` is Ignore so the purse still gets mouse input. `HUD/Labels` comes before `HUD/Purse`, so the open table panel covers the labels behind it. Labels never stack: place labels keep their anchors; an NPC label that would touch a place label, the table prompt (`Purse.PromptRect`) or an already placed NPC label moves up one row (`WorldLabels.RowGap` 7 px, up to 6 rows), keeping its own X. NPC labels are placed left to right, so four Kababayan names alternate two rows. Font, colour and outline are unchanged. Checked with screenshots: 4 Kababayan in two rows; Guardia label two rows above the table prompt while Guardia passes the table; Manggagawa label one row above `Bukid (blueprint)` while building. |
| `Script/World.cs` | Sets the `HUD/FPS` label text each frame. |
| `Script/DayNightCycle.cs` | Day/night tint on `World/DayNight` (CanvasModulate) over a 240 s day (4 min, `DayLengthSeconds`; was 60 s), plus the weather: sets the tint on the world canvas, the river `ambient_tint`, the Background layers, the viewport clear colour, the Sky layer (`sky_color`, `sky_top_color`, `cloud_color`, `time_of_day`, `star_amount`) and the Rain layer (`rain`, `tint`, `hit_count`/`hit_data` for rain splashes on the player, NPCs and store table). Rain eases in and out and darkens the same tint. `SetTimeOfDay(t)`, `SetRain(amount)`, `TintAt(t)`, `SkyAt(t)`, `StarsAt(t)`. Raises `GameEvents.DayAdvanced(day)` on each midnight wrap while the cycle runs (`Day` starts at 1). |
| `Script/DebugControls.cs` | Debug keys on `HUD/Debug` for the day/night and rain test: 1–8 jump to a time of day and hold it, 0 runs the cycle again, T cycles the rain Off → Light → Heavy, H shows or hides the panel. The panel is drawn top right in screen pixels and ignores the mouse. |
| `Script/TestSubjects.cs` | Scene hub for the village: places the base, draws the craft stone at Siga x − 16 (13 px wide stone with an iron bar, kept left of the Siga art; range 18 px, `StoneX`, `StoneNear`), finds the nearest unjoined Kababayan in 42 px (`RecruitTarget`, the arrow follows it) and the nearest joined free Kababayan with something to learn (`TeachTarget`), picks the nearest E action in reach (`ActionNear`: Recruit, Teach or Craft; the stone wins when the player is closer to it than to any Kababayan, so prompts do not fight; `ActionNpc` is the Kababayan for recruit or teach), updates `HUD/Info` (`Ani` from `VillageState`) and `HUD/Hint` (E: table, then the nearest of recruit "E: Pay 10 to recruit Kababayan", teach "E: Turuan ang Kababayan" and stone "E: Gawa ng kagamitan", then the tool hint from `JobBoard.MissingHint()` or "E: Open purse"). The hint is hidden while the purse or the craft panel is open. Gives player actions to the rules: `Recruit` (joins, then job or idle), `OnJobDone`, `OpenCraft`, `OpenTeach`, `CloseCraft`, `BeginLesson`, `EndLesson`, `FinishCraft` (pays the cost from the purse, adds the copy to the rack, learns or teaches it, raises the events, lets a taught villager take the copy at once). Pandayan copies (plan 3.6): `CanRequestCopy(tool)` (Pandayan built and a free villager knows the tool), `RequestCopy(tool)` (adds to the `ToolWorkshop` copy queue), `UpdatePandayan(dt)` every physics frame: one villager at a time, the first free villager who knows the next queued tool walks to the forge (`Npc.StartCopy`, stand x = Pandayan x - 30), works `ToolDef.CopySeconds` (20 s), then the cost is paid when the purse can pay, the copy goes to the rack, `ToolCrafted(tool, false)` is raised and the villager is free again (`jobs.AssignOrIdle`). A copying villager is not free, not a teach target and not a copy worker for another request. Also `PlayerOffsetFrom` and `NpcGapAhead`. Probe hooks: `DebugState()` (Ani, day, coins, panel open, recipes, rack, `copyQueue`, `copy` worker/progress, place states, NPC role/target/joined/knows), `DebugOpenCraft`, `DebugOpenTeach`, `DebugPickTool(index)` (tool table index), `DebugSkipMinigame(ok)`, `DebugRequestCopy(index)`, `DebugAddCoin(value)` (puts a coin of that value in the purse; `Purse.DebugAddCoin`). |
| `Script/Systems/GameEvents.cs` | Static C# events between the rules, scene nodes and HUD: `JobStarted(npc, place)`, `StructureBuilt(place)`, `DayAdvanced(day)`, `PlayerLearned(tool)`, `ToolCrafted(tool, byHand)`, `VillagerTaught(npc, tool)`, `ToolReserved(tool, npc)`. Listeners subscribe in `_Ready` and unsubscribe in `_ExitTree`. New events arrive with the phase that first raises them. |
| `Script/Systems/VillageState.cs` | Plain C# village rule state: `Ani`, `AddAni(amount)`, and `Calendar`. Tools, coins summary, known places and the save view join with their phases. |
| `Script/Systems/Calendar.cs` | Plain C# calendar: `Day` (starts at 1), `OnDayAdvanced(day)` from `GameEvents.DayAdvanced`. Raid days and the Bantayan warning join in phase 2. |
| `Script/Systems/JobBoard.cs` | Plain C# job list: `TryAssign(npc)` in order blueprint → Manggagawa, built Bukid → Magsasaka, built Bantayan → Tanod. A job opens only when the work has a tool in `ToolDefs`, the villager knows it (`Knowledge`) and the rack has one; if not, the next job is tried. Takes the tool (`npc.HoldTool`), raises `ToolReserved` and `JobStarted`. `AssignOrIdle` returns the held tool to the rack, assigns the next job or makes him idle. `MissingHint()` gives the plan 3.7 hint ("Walang marunong ng Pukpok. Turuan ang Kababayan." / "Kailangan ng Pukpok. Gawa sa Siga."). |
| `Script/Data/ToolDefs.cs` | Tool table: `ToolId` (Pukpok, Asarol, Sibat), `ToolDef` (name, coin cost, work role, empty ingredient list ready for materials, copy time), `Ingredient`. Table (phase 1b): Pukpok (cost 5, Manggagawa, copy 20 s), Asarol (cost 5, Magsasaka, copy 20 s), Sibat (cost 8, Tanod, copy 20 s). |
| `Script/Systems/ToolWorkshop.cs` | Plain C# tool rack at the Siga: `Count`, `Has`, `Add`, `Take`, `Return`. Also the Pandayan copy queue: `CopyQueue`, `CopyQueueCount`, `HasCopyWaiting`, `NextCopy`, `EnqueueCopy`, `TakeCopy`. |
| `Script/Systems/Knowledge.cs` | Plain C# knowledge: what the player knows (`PlayerKnows`, `PlayerLearn`) and what each villager knows (`Knows`, `Teach`, `Count`), one lesson at a time (`LessonNpc`, `BeginLesson`, `EndLesson`), `HasSomethingToTeach`, `CanTeach`, max 3 tools per villager. |
| `Script/UI/CraftPanel.cs` | `HUD/Craft` (`Control`, added after `Purse` in `world.tscn`): craft menu ("Gawa Pukpok (5)"; with a built Pandayan also "Ipagawa Pukpok (5)" for each tool a free villager knows), teach menu ("Turuan: Pukpok (5)"), click a row, grey when the purse cannot pay, notice line ("Ipapagawa: Pukpok.", "Kulang ang barya..."), panel grows taller when the menu has many rows (up to 6 rows), `E / Esc` close handled by `Purse`. `CraftGame` base draws the wooden frame, title, progress pips, message line, success line ("Nagawa!" + "Alam mo: Pukpok" or "Alam: Pukpok") and closes 1.2 s after the win; pointer hooks `PointerDown/Up/Move`; `DebugCoolOut` does nothing when a game has no misses. `PandayGame` (Pukpok): anvil with glowing iron bar (cools with misses), timing bar with soft and perfect zone, marker sweep 240 px/s; click or Space strikes; 3 good hits make the hammer, 3 misses cool the iron out and the same game restarts free. `PaghasaGame` (Asarol): hold the left button on the blade and drag it left and right across the whetstone; a one-way drag of 40 px or more is one stroke, shorter drags do nothing; 6 strokes make the hoe; mouse only (Space does nothing), no misses. `PaninimbangGame` (Sibat): the mouse moves the finger along the shaft of the spear; further from the hidden balance point the spear tilts more; 14 px or closer fills the bar over 2.5 s in total to make the spear; no pips, own hold bar, no misses. Takes the mouse only while open; freezes the player. |
| `Script/Npc.cs` | One NPC with a role (Kababayan, Manggagawa, Magsasaka, Tanod, Guardia). Horizontal walking only, eases to a stop at the goal; Kababayan paces 6–12 px to either side of home and pauses 1.2–1.9 s at patrol ends. Guardia patrols the whole village: from 64 (Siga x - 96) to 632 (right edge of the last place, Pandayan, + 20) at 16 px/s and pauses 0.5–1.1 s at each end. Both ends come from `TestSubjects` (`GuardPatrolLeftX`, `GuardPatrolRightX`), so they follow the base and the fence. Shapes, tools (and the Guardia rifle) and shadow are set in code. The tool look comes from `Npc.Tool` (a `ToolId?` from the rack), not from the role; the Guardia keeps his rifle. `Joined` (set by `Join()` after the paid recruit), `IsFree` (joined, idle, not watching, not making a copy) and `Watching` (lesson: walks to `TestSubjects.WatchStandX` beside the craft stone, faces the player, `Cheer()` hops on a good strike) model the villager states. Pandayan copies: `CopyTool` (a `ToolId?` from `StartCopy(tool, standX)`), `CopyAtStand`, `Copying`; `DoCopy` walks to the forge stand, faces the forge and works (body dip) until `StopCopy()`. The `Name` label is hidden; `RoleName`, `LabelAnchor`, `MarkVisible` and `MarkAnchor` feed `WorldLabels` (role name and "!"). Notices the player, hops and shows a "!" on job changes, and keeps 11 px behind other NPCs. |
| `Script/Structure.cs` | One place with a kind (Siga, Bantayan, BahayKubo, Bukid, Bakod, Pandayan) and state Blueprint → Building → Built. Build bar, collision. Look drawn in code (`_Draw`): Siga campfire (stones, logs, flame), Bantayan watchtower (posts, deck, ladder, roof), Bahay Kubo nipa hut (posts, bamboo wall, door, window, roof), Bukid field (soil, rice shoots), Bakod bamboo fence (rails, posts), Pandayan forge and workbench (four posts, open thatch shed roof, stone forge with embers, anvil on a stump, hanging tools; 40x40). A blueprint draws the same main shape in see-through blue; detail parts show when built. The `Name` label is hidden; `LabelText` / `LabelAnchor` give the text and world point for `WorldLabels`; `Width` / `Height` give the footprint. Raises `GameEvents.StructureBuilt` when it reaches Built. |
| `Script/Ilog.cs` | Tool script on `Ilog`. Sets the shader `surface_y` to the top edge of the drawn water shape, so the river can be moved, scaled or reshaped. Owns the river splash rings (`Splash(x, depth)`, called by `Script/WorldCoins.cs` only) and the night light columns (`WaterLight` nodes in group "water_lights"). |
| `Script/StoreTable.cs` | Store table, world side: a small side-view table (32x13 world px) with a payment box at `world.tscn` position (100, 64), drawn in code. `PlayerNear` is true when the player is within `InteractRange` (28 world px). `PromptScreenPos()` gives the screen point at the top middle of the world box; the HUD draws the interaction label there. It hides while the panel is open. Holds the box coins, `Price` (12), `InBoxTotal`, `Paid` signal; the world box frame turns green when paid. Also owns the HUD panel layout in screen pixels (set by `Purse.SetScreenSize`): `PanelRect`, `TableOrigin`, the isometric mapping (`PlaneToScreen`, `BoxToScreen`, `ScreenToBoxFloor`, `ScreenDeltaToBoxDelta`) and the coin physics. |
| `Script/Purse.cs` | Purse, store table and recruit hand, HUD side: a `Control` on `HUD` (`world.tscn`), drawn in screen pixels so all text is sharp. The purse is always on the left edge as a Filipino abaca (sako) drawstring pouch, drawn in code: weave dashes, a banig woven band (rust with cream stitches), a rolled hem, gathered folds, and a braided cord with a gold knot and two tassels. Shut, it is a tied sack that swells with the coins in it. Open, its mouth shows the inside and the coins. The purse starts with 9 coins (1,1,1,5,5,5,10,10,25, total 63) and holds up to `PurseCapacity` 21 coins, packed in a round container (`PouchRadius` 60 around `PouchCenter`; coin radius `PurseRadius` 11 px, scaled down from 15, so coin centers stay within 49 and the hit test radius is 14). Pouch coin sprites scale with the radius: cell = `CoinCellPerPx` 2.8 x radius = 30.8 px (was 42 px); the held coin (44.8 px), box coin (36.4 px) and hand coin (42 px) keep their old size. Checked: open pouch shows 9 smaller coins with readable 1/5/10/25 digits. The coins fall with gravity, collide as circles (three passes), bounce and slide on the round cloth wall, pile on the cloth or on each other, hop in Z and settle facing the player; a coin that loses its support falls again. Opening the pouch jostles the coins so they resettle. The pouch opens by itself near the table, a Kababayan or the craft stone (`hub.ActionNear`), and shows its inside for 1.2 s after a walk-by pickup hops in (`PouchPeekTime`). Shut, click the sack or press E with nothing else in reach to open it alone (loose purse mode, player frozen); the X badge at the top right, E or Esc shuts it. Near the table it draws "E: Pay at the table" over the world box; E opens the table panel on the right (top-down isometric table and box) with the pouch open. Drag a coin from the pouch into the box; the mouse speed at release becomes the throw. Drag a box coin back to the pouch. Exact price pays (`Paid` signal), overpay shows "Too much", `R` resets table, purse and dropped coins, E or Esc closes the panel. Recruit mode: near a Kababayan, E opens a panel with an open hand (grey sleeve, fingers, thumb, palm) with the pouch open; drag coins onto the palm. Exact price shows "Paid!" for 0.5 s, the coins are spent, the panel closes and `TestSubjects.Recruit` runs. Unpaid coins go back to the purse on close (a coin that does not fit falls on the ground at the player's feet); `R` resets the hand. A coin let go over the world (not the box, palm or panels) becomes a world coin: ground or river. |
| `Script/WorldCoins.cs` | Dropped coins in the world (`YSort/WorldCoins`). Ground coins fall, hop, flip and rest on the ground line (y = 64). A ground coin dropped while the pouch is full (21 coins; a coin held from the pouch counts as inside: `purseCoins.Count + 1 >= PurseCapacity`, passed to `Drop` as `fullPouch`) does not stay: on its ground hit it bounces off the ground (`CoinState.Bounce`) and hops over the bank into the river (first full water rows under it, `BounceDepth` 12 = depth 12; `BounceTime` 0.42 s, `BounceHeight` 24 world px). There it is a river coin: the release direction decides the skips (entry splash plus three skips, with the spout on the sink hit), and with no direction it sinks straight down with the ring and spout at the entry. With fewer than 21 coins in the pouch the coin stays on the ground as before. A new coin added to a full pouch (R key) uses `PopFromPlayer(value, bodyWorld)`: it starts on the player's body (the player origin) with an upward pop (`PopUp` 110 px/s) and a sideways speed (`PopSide` 22 px/s) that is left, right, or small toward the center (picked at random each time); it arcs up and then down to the ground line, and the ground hit bounces it into the river with `ToWater` set (straight sink, ring and spout at the entry, x = where it landed: about 13.6 px left or right of the player, or about 2-3 px off center for the center pop). It never flies from the pouch; the pouch has no coin to show for it. A coin heading for the water draws its sprite on `RiverFx` (above the player), with its shadow still on the ground layer. Checked at noon: R x12 from 9 coins stops at 21 (mixed 1/5/10/25 coins in the pouch); eight R presses at 21 give ring x values -12.8, 13.6, -3.4, -13.6, 13.6, 13.6, -2.1, -13.6 (depth 12, about 1.4 s after the key); frames show the coin pop up from the body, curve left above the head, land on the ground left of the player, drop into the bank and water, then the ring and spout. Checked at noon with real mouse drags: full pouch (9) straight ground drop at x 40 gives one ring at x 40, depth 12 (pouch 9 → 8); pouch with 8 gives no ring and the coin rests on the ground at x -40; reset (9) and a right flick gives rings at x 63.9 → 79.9 → 95.9 → 111.8 (depth 12 → 13.5). The ground and river coin sprite is drawn at `CoinSize` 8 world px per sheet cell (was 12; the coin art inside the 12 px cell is 8 x 9 px, so a coin is about 16 x 18 screen px at zoom 3, was 24 x 27). Walking up to a coin picks it up for the pouch while the pouch has room (under 21 coins): `TryWalkOver(playerX, playerDir)` takes the nearest ground coin within 22 px in front of the walking player, so a coin at the feet stays on the ground; `HasPickupNear(playerX)` reports a coin within 22 px. A coin dropped over the drawn river shape skips three times on the water in the throw direction (each skip lower), then sinks and fades away; a straight drop (no throw speed) does not skip and sinks straight down where it hit the water. The skip direction follows the mouse speed at release (`TrySkipDirection`): right skips right, left skips left, and the downward part sends the skips down-left, down or down-right toward the near bank (a deeper water row), clamped inside the river shape (`ClampToRiver`). An upward part never pulls the coin back to the far bank. With no left, right or downward part, or a raw release speed under 12 world px/s, there is no skip: the coin goes straight to the sink state at the entry point. Each hit splashes foam droplets (1 px specks that fall back) and a splash ring on the water at the landing point and depth. The sink hit (the last skip landing, or the entry point for a straight drop) also raises a little upward water spout at the coin, inside the ring: `SplashSpout`, a 2 px foam column (1 px tip, two short side stubs) that rises to 8 world px and falls back in 0.30 s, drawn on `RiverFx`. Checked at noon: straight drop, small drift and up-only give one ring at the entry (x 60, depth 24) and the coin sinks in place with the spout at the entry; right gives rings at x 60→76→92→108; a purse drag held still and released gives one ring; skip frames show the spout on the coin at the last landing (about 0.84 to 0.98 s after the drop), gone by 1.02 s while the coin still sinks. River effects draw on a child `RiverFx` at z_index 4 so they show above the dirt and water tiles. `ClearAll` removes dropped coins when the purse resets. |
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
  - Craft stone and Pandayan (purse `Pay`/`CanPay`): exact coins first; when the purse has
    no exact coins, larger coins pay and the change comes back into the pouch as coins
    (25, 10, 5, 1), so a 5-cost craft, lesson or copy still works with only a 10- or
    25-coin. `FindPayment` picks the smallest overpay whose change coins fit in the pouch
    (21); `AddChange` puts them in. Nothing is taken when even that cannot cover the cost.
  - Ground: a coin let go over the world becomes a world coin at the mouse point. It drops,
    hops and rests on the ground line (y = 64). Only while the pouch is full (no room, a held
    coin from the pouch still counts as inside) a coin dropped on the ground bounces off the
    ground and hops into the river (first full water rows under it); then the river rules
    apply: it skips in the throw direction and sinks, or sinks straight down without one.
    Walking up to a ground coin (within 22 px, in
    front of the walking player) hops it into the pouch (`WorldCoins.TryWalkOver`); the pouch
    shows its inside while the coin drops in. A coin at the player's feet stays on the ground.
    The pouch holds at most 21 coins (`PurseCapacity`). Only while the pouch is full
    (21 coins) a coin dropped on the ground bounces into the river.
  - River: a coin let go over the drawn river shape goes to the water. It skips three times in the throw direction: right (normal skip),
    left, down-left, down or down-right (toward the near bank; lower each time), then the coin sinks and fades away. A straight drop (no throw speed) does not skip: the coin sinks straight down at the entry point, with the ring and the little upward foam spout there. Checked: rings for set throws land at x 60→76→92→108 (right), and a straight drop gives only the one ring at x 60; 60→44→28→12 (left), x 60 and depth 24→40→56→72 (down), and 60→71.3→82.6→93.9 with depth 24→35.3→46.6→57.9 (down-right); a real mouse flick left and down-right also skips that way. It is
    gone for good (until R in the table panel resets the purse test).
  - A coin let go over the table or hand panel (not the box or palm) goes back where it came
    from. A coin let go on the pouch (open mouth or shut sack) goes into the purse.
- E order: open the table, else the nearest of recruit hand, teach menu and craft menu (`hub.ActionNear`), else open the purse.
  The HUD hint uses the same rule: the table's world prompt, "E: Pay 10 to recruit Kababayan",
  "E: Turuan ang Kababayan", "E: Gawa ng kagamitan", or "E: Open purse".
- `R` adds one coin to the pouch (`AddRandomCoin`), its value picked at random from `AddCoinValues` (1, 5, 10, 25). It does not reset anything. It works with the loose purse open and in the world view (the pouch then shows its inside for 1.2 s while the coin falls in). When the pouch is full (21 coins) the new coin does not go in: it pops out of the player's body in a curve (up then down, to the left, to the right, or a bit toward the center, random each time), lands on the ground and bounces into the river (`Purse.PopCoinFromPlayer` → `WorldCoins.PopFromPlayer`). In the table panel R still resets the game; in the recruit hand it returns the hand coins (coins that do not fit fall at the player's feet and bounce into the river). Dropped coins on the pouch and walk-by pickups need room in the pouch (under 21 coins). Checked: 9 coins, R x12 gives 21 (mixed values); the pouch stays at 21 on each next R, and each pop coin makes one ring at depth 12: x -12.8, 13.6, -3.4, -13.6, 13.6, 13.6, -2.1, -13.6. The loose purse hint line reads "R: add 1 coin      E / Esc: close".

## Test subjects (NPC sprites and place looks)

NPCs use their pixel art. Places are drawn in code with small world-pixel shapes
(no textures) and a name label. The prefabs are:

- `Scene/TestSubjects/NpcTest.tscn` — `Node2D` + `Shadow` (Polygon2D, drawn first, behind the sprite) + `AnimatedSprite2D` + `Carry` (Polygon2D) + `Name` (Label) + `Marker` (Node2D with `Outline` and `Fill` Polygon2D, the recruit arrow). `Tool` and `Mark` ("!") are added in code.
- `Scene/TestSubjects/StructureTest.tscn` — `StaticBody2D` + `CollisionShape2D` + `Name` + `ProgressBg` + `ProgressFill` (the look is drawn by `Structure._Draw`, there is no `Body` node).

### NPC animations

All NPCs use the grey-shirt man sheet `Assets/From_Aseprite/animations-Sheet.png`
(192x96, 6 columns x 3 rows, 32x32 cells). The `AnimatedSprite2D` in
`NpcTest.tscn` has two looping animations: `idle` at 3 fps (4 frames, loop
1.33 s) and `walk` at 4.5 fps (6 frames, loop 1.333 s):

| Animation | Sheet row | Frames (9x25 regions, x at 12 + 32 per column) |
|---|---|---|
| `idle` | top, y 4 | 4 frames (columns 1 to 4), body bobs 1 px |
| `walk` | bottom, y 68 | 6 frames (all columns): stride, pass, stride, wide step, wide step, close |

The second row (y 32) holds the old 4-frame walk and is not used.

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
lower on the short frames (walk frames 2 and 5) so they stay in the hand.

Walk speed and playback are tied together (`NaturalSpeed` = 5.25 px/s):
`SpeedScale = clamp(speed / 5.25, 0.6, 4.2)` while walking, and 1 while standing.
The walk covers 7 px of stride per 1.333 s cycle at its authored 4.5 fps
(5.25 px/s), so the feet stay on the ground at every walk speed in the game:
`PatrolSpeed` 14 px/s plays at 2.67x (12 fps, 0.5 s per cycle), `GuardSpeed`
16 px/s at 3.05x (13.7 fps, 0.44 s per cycle) and `WalkSpeed` 20 px/s at 3.8x
(17.1 fps, 0.35 s per cycle). The 4.2 cap is 22 px/s, just above `WalkSpeed`.
Each NPC starts on a random idle
frame, a random patrol direction and a random first pause, so four Kababayan
do not breathe or pace in sync. A Kababayan picks a random 6–12 px spot on the
other side of home at each patrol end.

### Places (nodes in `YSort/TestSubjects`)

| Node | Kind | Start | Position | Footprint | Look (drawn in code) |
|---|---|---|---|---|---|
| Siga | 0 | built | 160, 64 | 24x14 | campfire: two stones, two logs, three-tone flame (the base / recruitment point) |
| Bantayan | 1 | built | 375, 64 | 22x58 | watchtower: bamboo posts, cross braces, deck, ladder, window, thatch roof |
| BahayKubo | 2 | blueprint | 418, 64 | 40x28 | nipa hut: posts, floor beam, bamboo wall, door, window, thatch gable roof |
| Bukid | 3 | blueprint | 473, 64 | 46x8 | field: soil bed with seven rice shoots |
| Bakod | 4 | blueprint | 534, 64 | 52x34 | bamboo fence: two rails, six posts with light caps |
| Pandayan | 5 | blueprint | 592, 64 | 40x40 | forge and workbench: four posts, open thatch shed roof, stone forge with embers, anvil on a stump, hanging tools |

Every place node sits with its feet on the ground line y = 64. The Siga is the
base. `TestSubjects.PlaceAroundBase` puts the other places in a row to the
right of the base fence art (`BaseRightReach` 192 = fence right end from Siga
x) with `PlaceGap` 12 px between places: x 375, 418, 473, 534, 592 (Pandayan).
The scene positions match; move the Siga and the row follows it at runtime.
The Guardia patrol ends also follow the base and the last place
(`GuardPatrolLeftX` = Siga - 96 = 64, `GuardPatrolRightX` = last place right
edge + 20 = 632 with Pandayan).
Blueprints show the same main shape in see-through blue with "(blueprint)" in
the label and no collision; inner detail marks show when built. Built places
show their full colours and name. Checked at noon (1920x1080, zoom 3): Siga
fire, Bantayan tower, and blue silhouettes for Bahay Kubo, Bukid, Bakod and
Pandayan in the row right of the fence; after `AddBuildProgress(100)` all six
draw their full look, with label anchors above each height.

### Villagers (nodes `Kababayan1..4`)

Start at x = 190, 208, 226, 244 on y = 64. As Kababayan they pace 6–12 px left
or right of home at 14 px/s, with a random 1.2–1.9 s pause at each end.

| Role | Value | Look | Job |
|---|---|---|---|
| Kababayan | 0 | Grey-shirt man, `Kababayan` label | Idles/paces. Press E within 42 px to recruit. |
| Manggagawa | 1 | Grey-shirt man, hammer, `Manggagawa` label | Walks to a blueprint, stands 30 px left of it, hammers 25%/s (4 s per build). Takes the next job when done. |
| Magsasaka | 2 | Grey-shirt man, hoe, `Magsasaka` label | Walks to the Bukid (x - 36), hoes for 3 s, puts the hoe away, carries a yellow crop mark to Siga (x + 26), +1 Ani. Repeats. |
| Tanod | 3 | Grey-shirt man, spear, `Tanod` label | Walks to the Bantayan (x - 26) and stands guard. No combat yet. |
| Guardia | 4 | Grey-shirt man, rifle (wooden stock, steel barrel), `Guardia` label | Patrols both sides of the village: 64 (left of Siga) to 632 (right of Pandayan + 20) at 16 px/s, short pause at each end. Not recruited, no combat yet. `Guardia1` starts at x 420. |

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

## Water shader — Ilog (river)

`Shaders/ilog_water.gdshader` (canvas_item) draws the pixel river water,
ported from the Kingdom water demo in `docs/kingdom_water_project/`
(`water/kingdom_water.gdshader`) into this project's world-space river node.
The river is a `Polygon2D` stretched on x and y, so the demo's screen-space
code was adapted: depth is `d = wp.y - surface_y` in world px, and the
reflected world point is converted to screen UV with the actual x and y
screen-to-world steps (`dFdx` / `dFdy` of `world_pos`).

- Clock: `t = floor(flow_time * anim_fps) / anim_fps`. `anim_fps` is 60
  (smooth every frame). The demo used 10 for a hand-animated step look, but
  at 60 fps it held every water frame for 6 display frames and felt laggy.
  Lower it (e.g. 10) to get the stepped look back.
- Mirror push (demo step 1): smooth value noise on wide, flat cells
  (`ripple_size` 28 x 3 world px) drifts downstream (left to right, +x) with
  the current: `drift = t * current_speed` (`current_speed` 8 px/s), `p =
  vec2((wx - drift) / 28, row / 3)`. The demo scrolled the rows down; on this
  river that read as flowing the wrong way, so the drift is along +x now.
  Two noise samples (`p` and `p + vec2(58.3, 31.7 + t * 0.4)`, the second
  slides slowly so the wobble changes in place) give the push `n * amplitude(5, 3) *
  gust * vec2(mix(0.3, 1.0, grow), grow)`; `gust = mix(0.35, 1.5, wind)` with
  `wind` 0.3, `grow = smoothstep(0, calm_band, d)` with `calm_band` 24 px,
  and the push is rounded to whole world px.
- Splash rings (demo step 2): `splash_count` / `splash_data[8]` (x, depth,
  age, life 1.4 s). Each ring is one thin ellipse and uses the perspective of
  its own depth: `r = (4 + age * 30) * mix(size_far, size_near, persp)`,
  `rd = vec2(wx - x, (d - y) / mix(flat_far, flat_near, persp))`, band
  `1 - step(1.5, abs(length(rd) - r))`. This is the same thin geometry as the
  first version (a thicker, rounder ring with an inner ring was tried and
  rejected as too thick). Two small changes make the thin line easier to see
  in daylight: the band keeps full strength for the first 35% of the life and
  then fades to 0 at 1.4 s (earlier: linear fade), and the line mixes to
  `foam_color` at 0.70 (earlier: `edge_color` at 0.55). The ring pushes the
  mirror down by 2.4 px (earlier 2.0). Count is 0 until a script sends
  splashes. Checked at noon: still at 0.47 s and 14 frames over 1.5 s show the
  thin ring on each skip hit, spreading right and fading; it is visible in
  the full frame.
- Mirror (demo step 3): the scene `d` px above the far bank is sampled
  (squashed by `reflection_stretch`, 1 = true mirror), pushed by the offset
  and clamped above the surface. Sampled at once per world pixel.
- Body (demo step 4): `body = mix(water_color, deep_color, k)` with
  `k = clamp(d / fade_depth)`; mirror amount `reflectivity * (1 - deep_fade *
  k)`, faded near the top of the screen. Demo values: `water_color` (0.23,
  0.33, 0.33), `deep_color` (0.08, 0.13, 0.17), `edge_color` (0.62, 0.74,
  0.70), `reflectivity` 0.55, `deep_fade` 0.6, `fade_depth` 90 px.
- Light columns (demo step 5a): `light_count` / `light_data[16]` (x, height
  above the waterline, strength, half width) and `light_tint[16]` draw
  broken vertical glow streaks under torches or fires; the row jitter is
  `round((noise - 0.5) * 8 * gust)`. Count is 0 until a script sends lights.
- Glints (demo step 5b): short horizontal dashes on some rows, drifting
  downstream (+x; the demo had them drifting left, base 14.3 px/s before the
  perspective speed scale): `gz = floor(zplane)` (the plane row, so dashes are
  thin near the far bank and taller near the bottom),
  `g = vnoise(vec2((wx - t * 14.3 * spd + hash(gz, 3) * 550) / (11 * scl), gz * 0.73))`.
  More lines toward the bottom so the faster lower flow shows:
  `glint_gate = mix(0.82, 0.56, persp)` (share of rows with glints),
  `glint_cut = mix(0.80, 0.73, persp)` (noise cut, longer dashes),
  `glint_fade = mix(1.0, 0.65, k)` (stays visible to the near bank),
  `glint = step(glint_cut, g) * step(glint_gate, hash(gz, 9)) * grow * glint_fade`,
  mixed to `edge_color` by `glint_amount` 0.35. Splash rings mix to
  `edge_color` at 0.55. With this, glint rows appear from depth 8 to 106 world
  px (13 row groups; before the change the deepest was 76). Glint pixels per
  depth quarter: 795 / 393 / 1563 / 3183 (2-30 / 30-58 / 58-86 / 86-112 px).
- Perspective and river parallax (shader group `perspective`, `Ilog.cs` sets
  `river_depth` = bottom edge y - top edge y = 114 world px): the water is
  treated as a flat plane that comes toward the viewer. `depth_p = d /
  river_depth` (0 at the far bank, 1 at the near bank), `persp = smoothstep(0,
  1, depth_p)`, then:
  - flow speed `spd = mix(speed_far 0.35, speed_near 1.8, persp)`: the ripple
    push drift (`current_speed`), glint drift, light-column break drift and the
    rain-ring growth all use it, so the lower rows of the river move faster than
    the upper rows;
  - feature size `scl = mix(size_far 0.7, size_near 1.45, persp)`: ripple
    cells, glint dashes and coin splash rings get bigger toward the bottom;
  - plane depth `zplane = river_depth * sqrt(depth_p)`: grows fast near the far
    bank (thin, compressed rows) and slow near the near bank (tall rows), so
    flat lines and glints lie down on the water instead of looking like
    screen-space stripes;
  - ring flatness `flat = mix(flat_far 0.24, flat_near 0.45, persp)`: the coin
    splash ring and rain rings are flat ellipses near the far bank (y radius =
    x radius x flat) and rounder near the bottom; each coin ring uses the
    perspective of its own depth. The mirror push grows from 0.75 to 1.3 x
    toward the bottom.
  - Parallax check (measured, frozen clock, glint layer only, camera still, 0.5 s
    steps): depth 8-11 px -> 9 screen px (3 world px), depth 24 -> 12 (4), depth
    37 -> 15 (5), depth 55 -> 21-24 (7-8), depth 76 -> 30 (10). Expected from
    the formula: 8.0, 11.1, 15.3, 22.3, 30.6 screen px. Matches 0.71-1.00.
    After the denser glints (4-30 / 30-58 / 58-86 / 86-112 px bands, 0.5 s
    steps): 9 / 21 / 30 / 36 screen px (3 / 7 / 10 / 12 world px), expected
    9.4 / 17.8 / 29.1 / 37.1 screen px, matches 0.86-0.97.
- Waterline (demo step 6): the first world px row under the far bank mixes
  to `edge_color` at 0.6; the second row is darkened to 0.75.
- Day/night: the project tint comes from the engine's CanvasModulate, not
  from the demo's `unshaded` + `ambient`. The mirror sample is divided by
  `ambient_tint` (set by `Script/DayNightCycle.cs`) because the screen is
  already tinted, so the result is land x tint.
- Rain ripples (kept from the project, `Shaders/rain.gdshader` +
  `Script/DayNightCycle.cs`): `rain` (0..1) and `rain_time` draw many small
  drops on the water. Spots on a world grid of 19x12 px each run their own
  ring cycle: a 1 px impact dot, then a 1 px outer ring (flat ellipse,
  height 0.30 of width) and an inner ring born later and softer. The rings
  spread fast then slow and fade out; they grow with `grow` (0.55 to 1).
  `ripple_density` 0.55 is the share of spots in heavy rain, so light rain
  has fewer rings. Each ring also pushes the mirror sample along its normal
  (up to `ripple_distort` 1.5 world px). Rings use `foam_color`
  (`ripple_strength` 0.85) and get the day/night tint with the rest.
- Pixel look: samples snap to world pixels, the push is rounded to whole
  pixels. No textures; all shapes are math.
- Wired objects (`Script/Ilog.cs` keeps the node `World/Ilog` a `Polygon2D`):
  - Splash rings: `Ilog.Splash(worldX, depth)` keeps up to 8 rings, 1.4 s each.
    Only `Script/WorldCoins.cs` calls it, in `Splash()` for every river coin hit
    (drop and each skip), at the coin's depth (`waterY - river top`). The old
    WorldCoins ring and wave-line drawing (springs, ring lines) is gone, so the
    river shows only the shader ring. Player walking does not make rings.
    WorldCoins still draws the small foam droplets on a coin hit.
  - Light columns: `Script/WaterLight.cs` (exports Color, Energy 1, HalfWidth
    5) adds itself to the group "water_lights". Ilog sends each light above
    the waterline and within the river x range to the shader, strength = Energy
    x darkness, darkness = 1 - luminance of `ambient_tint` (so columns show at
    night only, off at noon). `WaterLight` nodes sit at the Siga fire (y -9)
    and the Bantayan tower torch (y -52). The shader divides the column by
    `ambient_tint` so the glow keeps the flame colour after the engine tint.
  - Flow check (measured): before the perspective change, the glint mask
    shifted +21 screen px (+x, right) in 0.5 s, about 14 px/s. With the 60 fps
    clock every 1/60 s step changes the water (0 of 11 unchanged); the old
    10 fps clock left 8 of 11 steps unchanged. Live average 60 fps. The flow is
    still left to right; the parallax speeds are in the perspective bullet.
  - Still open: other fires (Bahay Kubo when built); the old WorldCoins rings
    and wave lines are removed, and player steps no longer make rings.
  - Night FPS check (measured, 6 s each, 0.25 s samples, no screenshots):
    noon 60.00 avg, night 0.90 60.00 avg, midnight 60.00 avg, min 60.0.
    The 55 reading seen before was a single sample during a probe with PNG
    readbacks, not a night slowdown.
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
| rain | 0 (auto) | Rain strength 0..1; set by `Script/DayNightCycle.cs` |
| rain_time | (auto) | Rain clock in seconds; set by `Script/DayNightCycle.cs` (same clock as the rain layer) |
| ripple_density | 0.55 | Share of water spots that ripple in heavy rain |
| ripple_strength | 0.85 | Brightness of the ripple rings in `foam_color` |
| ripple_distort | 1.5 | How far a ripple pushes the mirror, in world px |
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

## Day and night cycle and weather (test)

`World/DayNight` (`CanvasModulate`, `Script/DayNightCycle.cs`) tints the whole
world canvas with one colour that changes over a 240 s day (`DayLengthSeconds`,
4 min, `DefaultDayLengthSeconds` = 240; the first test used 60 s). This is about
the length of a Kingdom Two Crowns day. With the keys below one full day is:
daylight (sunrise 0.27 to sunset 0.73) 1:50, dusk/night (0.73 to 0.27) 1:34 of
which full night (0.88 to 0.27) is 1:34 minus the dusk fade; measured speed
0.00419 day/s (238.8 s per day over a 2 s sample), default 240 s.
`StartTime` 0.36 starts in the morning; time of day 0 = midnight, 0.25 = sunrise,
0.5 = noon, 0.75 = sunset. The tint keys go midnight (cool blue 0.40, 0.47,
0.74), sunrise (warm 1.00, 0.76, 0.64), noon (white 1, 1, 1), sunset (1.00,
0.68, 0.52), dusk, and back to night, eased with smoothstep.

Sky and weather are faked with two shaders (no textures, no particles):

- Sky layer (`World/Sky`, `CanvasLayer` layer -2, `Stars` ColorRect,
  `Shaders/sky_stars.gdshader`): draws the empty sky behind the world as a
  vertical pixel-art gradient. `SkyKeys` in `DayNightCycle` gives a top colour
  (`sky_top_color`) and a horizon colour (`sky_color`) for every time of day:
  blue by day, purple-blue top with an orange-pink horizon at sunrise and
  sunset, dark navy at night; rain darkens both. The gradient ends on the ground
  line (`horizon_y` 64). On top of the gradient, in order:
  - Stars: three layers of 1x1 and 2x2 art px dots that twinkle on `star_time`,
    in a far layer (`star_parallax` 0.35) and above the horizon only.
    `star_amount` fades them in at dusk and out at sunrise (`StarsAt(t)`: 1 at
    night, 0 from 0.26 to 0.72, 0.55 at dusk 0.80); rain clouds lower it
    (`1 - rain * 0.85`).
  - Sun: a stepped pixel disc (13 art px radius: warm edge, golden mid, hot
    core), a two-step round halo (17.5 and 22 art px) and 8 short rays (4
    straight, 4 diagonal, 2 art px wide), from `time_of_day`. It rises on the
    left at 0.25, arcs to the top at noon (0.5) and sets on the right at 0.75;
    it fades out near the horizon. The river mirror reflects it.
  - Test moon: a crescent moon with two craters, from `time_of_day`. It rises
    at sunset (0.75), arcs to the top at midnight (0.0) and sets at sunrise
    (0.25).
  - Clouds (temporary): puffy pixel-art clouds with a flat bottom. Cells of
    150 x 64 art px, 45% chance of one cloud per cell (a few clouds on screen).
    Each cloud is 5 round puffs on a flat base (`cloud_sdf`/`cloud_layer`),
    about 80-115 art px wide, whole shape inside its cell (never cut off). Lit
    top rim (lighter), base colour body, bottom band 18% darker. They drift
    left to right on `star_time` (3 art px/s) and stay in the upper sky: they
    fade out 56-92 art px above the ground line (`smoothstep`), so the sky near
    the ground stays clear. Colour is `cloud_color` = white x scene tint,
    dimmed at night, so clouds turn warm at sunrise/sunset, blue-grey at night
    and grey in rain. Clouds draw over the stars, sun and moon. `cloud_amount`
    0 turns them off.
  Everything snaps to art pixels (`pixel_size` 3 = camera zoom). The world
  tiles, trees, river and characters draw on top, so the sky shows only where
  the scene is empty.
- Rain layer (`World/Weather`, `CanvasLayer` layer 1, `Rain` ColorRect,
  `Shaders/rain.gdshader`): draws pixel-art rain over the world and under the
  HUD (HUD is layer 2). Three layers of slanted 1 px art px streaks (far
  short/dim/slow to near long/bright/fast; `wind` 0.22 art px sideways per art
  px down). Each drop column has its own speed, gap and phase, so no two drops
  fall in step. Small ground splashes (a 2 px tick, then two 1 px specks) land
  on the ground line (`ground_y` 63, placed with `cam_center`). The same
  splashes also land on the top edges of the player, every NPC and the store
  table (`hit_count` / `hit_data[16]`: x0, x1, top world y, seed).
  `DayNightCycle.BuildRainHits` fills this list each frame from the node
  positions: player head top = origin y - 8 (width 10 px), NPC top = feet y -
  25 (width 8 px), table box top (98..114 at y 38) and table-top edges (84..98
  and 114..116 at y 51). `rain` (0..1) fades the rain in and out and sets how
  many columns carry drops and how strong the splashes are. The rain colour is
  `rain_color` x the scene tint, so it matches the light of the current time of
  day.
- Rain changes the whole scene through the same tint: `DayNightCycle` multiplies
  the day/night tint by `lerp(white, RainDarken.lerp(RainNight, nightness), RainAmount)`
  before it applies it. Rain therefore reaches the world canvas, the river
  `ambient_tint`, the background, the sky colour and the rain at once. The rain
  eases in or out over 1.2 s (`RainFadeSeconds`).
  - By day `RainDarken` = (0.80, 0.84, 0.90) darkens and cools the scene
    (overcast sky).
  - At night the rain factor is eased toward `RainNight` = (1.15, 1.10, 0.97):
    it lifts red and green a little and keeps blue, instead of darkening the
    already dark night tint (which turned the player and NPCs near the ground
    line into near-silhouettes). The lift comes from `NightRainKeys` /
    `NightnessAt(t)`: 1 at night (0.88 to 0.26 midnight), 0.8 in late night
    (0.20), 0 from sunrise to sunset, 0.35 at dusk (0.80). So heavy rain at
    night is only slightly brighter than a clear night and stays blue.
  - Measured at 1920x1080, world area around the ground line, before -> after:
    clear night unchanged (luminance 38.5); night + heavy rain 32.3 -> 42.1
    (player area 33.0 -> 43.1), still below clear noon with heavy rain (142.8);
    dusk + heavy rain 62.3 -> 69.4; noon + heavy rain and noon clear unchanged.
    In the screenshots the Kababayan shirts, sleeves, faces and the player now
    stand out from the fence and dirt at night in heavy rain; the sky, moon,
    stars and river stay dark navy.
- River ripples: the river shader (`World/Ilog`) also gets `rain` and
  `rain_time` from `DayNightCycle`. When it rains, drops keep landing on the
  water: many small flat pixel rings (an outer ring, then a softer inner ring),
  each with a bright 1 px impact dot, spread out and fade. Rows nearer the
  camera get bigger rings. Each ring also pushes the reflection sample a little
  (up to 1.5 world px), so the mirror wobbles under the drops. The rings are
  mixed into the water colour with `foam_color`, so the engine's CanvasModulate
  tints them exactly like the waves, dashes and foam line. Light rain has fewer
  rings than heavy rain, and the rings fade in and out with the rain.
- `RainAmount` is the current strength (0 off, 1 heavy); `RainTarget` is the
  target. Call `SetRain(amount)` on `World/DayNight` or set `RainTarget`.
  `SetRain(0.55)` is light rain, `SetRain(1)` heavy.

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
  tint each frame. The sky therefore darkens with the world. The `Sky/Stars`
  layer draws the same colour, so sky and stars match the old sky exactly when
  rain is off.
- HUD (`HUD` CanvasLayer, layer 2: FPS, Info, Hint, world labels, debug panel,
  purse, store table and recruit hand panels): not tinted, so text and the purse
  stay readable at night.
- Coins, picking up coins, drops, the table panel and the recruit hand have no
  dependency on the tint; they keep working the same at any time of day.
- Test hooks: call `SetTimeOfDay(t)` on `World/DayNight` to jump, or set
  `DayLengthSeconds = 0` to hold one time. `TintAt(t)` returns the colour,
  `StarsAt(t)` the star amount and `NightnessAt(t)` the night share of the rain
  factor. `SetRain(amount)` and `RainTarget` set the rain;
  `RainAmount` is the current value.

### Debug keys for day/night and rain

`HUD/Debug` (`Control`, `Script/DebugControls.cs`) listens for keys:

| Key | Action |
|---|---|
| 1 | Sunrise 0.27 (hold) |
| 2 | Morning 0.36 (hold) |
| 3 | Noon 0.50 (hold) |
| 4 | Afternoon 0.64 (hold) |
| 5 | Sunset 0.73 (hold) |
| 6 | Dusk 0.80 (hold) |
| 7 | Night 0.90 (hold) |
| 8 | Midnight 0.00 (hold) |
| 0 | Run the cycle again at the chosen time speed |
| - | Time speed slower: one step toward a longer day (0.25x, 0.5x, 1x, 2x, 4x) |
| = (or +) | Time speed faster: one step toward a shorter day |
| T | Rain: Off → Light (0.55) → Heavy (1.0) → Off |
| H | Show or hide the debug panel |

A preset sets `DayLengthSeconds = 0` and jumps to that time, so it stays until
0 is pressed. The panel (top right, screen pixels) shows the time name, time
value, held/running, the time speed and the rain state. The time speed keys step
through `SpeedSteps` in `DebugControls`: 0.25x = 960 s per day, 0.5x = 480 s,
1x = 240 s (default, `DefaultDayLengthSeconds`), 2x = 120 s, 4x = 60 s. The panel
line reads, for example, `Time speed: 1x  (240 s per full day, 4:00 = 0.1 game
h per real s)`, or `Time speed: 0.25x  (clock held; 960 s per full day when
resumed)` while a preset is held. The start step matches `DayLengthSeconds` on
`World/DayNight` (nearest step). Changing speed while a preset is held keeps the
clock stopped; key 0 resumes at the chosen speed. Checked: default 240 s; =
steps 120 -> 60 and stops at 60; - steps back up to 960 and stops; held keeps
0 and key 0 resumes at the chosen step. It starts visible. It ignores the mouse
and draws under the purse panels, so the purse, the table panel and the recruit
hand keep working while it is shown.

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

- Planned expansion (tools made by hand in minigames, the player teaches
  villagers one tool at a time, named Guardia officers with memory like the
  Nemesis system): `docs/MECHANICS_EXPANSION_PLAN.md`. Plan for review. Phase 0
  (Foundation: `GameEvents`, `VillageState`, `Calendar`, `JobBoard`, no visible
  change) and phase 1 (Pukpok tool, craft stone, craft and teach menus, Panday
  minigame, rack, knowledge, tool and knowledge job rule), phase 1b (Asarol
  with Paghasa, Sibat with Paninimbang, lessons for every tool, one lesson at a
  time, max 3 tools, Pandayan place and Ipagawa copies) are in; checked by
  build, headless probes, and a real-input UI walkthrough of phase 1 (recruit
  hand drag, E at the stone, click a menu row, Panday with a real click and
  Space, teach menu, student walking to the stone and taking a job). Phase 1b
  was checked by build and headless probe, then by a real-input walkthrough of
  phase 1b: Ipagawa row click and copy (paid on completion, rack +1), Paghasa
  with real mouse drags (6 drags won), Paninimbang with the real mouse (the
  spear follows the cursor and the hold bar fills to a win), the Pandayan look
  at noon. The Pukpok win in that walkthrough used the probe win hook after
  blind Space taps cooled the iron out; real Panday input was checked in
  phase 1. A later live check with a screenshot (`docs/pandayan_copy_worker.png`):
  click Ipagawa Pukpok, the worker walks to the forge stand (Pandayan x - 30 =
  562) and works there facing the forge; the copy waits at the forge when the
  purse cannot pay (3 coins) and finishes when the purse can pay again.
- Coin fit: fixed by change in `Purse.Pay`. The start purse (63) pays the early
  loop without the R key: a headless probe runs recruit, craft Pukpok, teach
  Pukpok, craft Asarol, recruit, teach Asarol (5 from a 25-coin), craft Sibat
  and teach Sibat (8 from a 10-coin) and ends with 7 coins. The table box and
  the recruit hand still need the exact price.
- No enemies yet. Era-appropriate threat ideas: Guardia Civil / Spanish soldiers or tulisan. The next wave should use the same test shapes.
- No jump, no pathfinding, no save/load, no combat balance.
- The player can walk off the drawn map (the floor is an infinite line) and the camera has no limits.
- Tree and Wall tile layers sit outside `YSort`, so the player always draws in front of them.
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
