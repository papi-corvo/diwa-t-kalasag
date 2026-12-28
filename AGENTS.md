# Diwa't Kalasag — project instructions

Godot 4.8 (.NET / C#), 2D pixel-art side-view game.

- Main scene: `Scene/world.tscn`; player test scene: `Scene/test_player.tscn`.
- Code: `Script/*.cs`. Shaders: `Shaders/*.gdshader`. Art: `Assets/`.
- Project notes (files, controls, systems): `docs/PROJECT_NOTES.md` — read it before changing behavior.
- Camera zoom is 3 (each world pixel is 3 px on screen). HUD text and the purse are drawn in screen pixels.

## Game skills — load one before you start

Skill instructions are in `.agents/skills/<name>/SKILL.md`. Read that file, and any
`references/` file it names, before you change code or assets. If no row fits, or you
are unsure, read `.agents/skills/router/SKILL.md` first.

| When the task is about... | Load this skill |
| --- | --- |
| You are unsure which skill fits, or the task is a whole new game | `router` |
| C# scripts, `.csproj`, build errors, `[Export]`, `[Signal]`, signals as events | `godot-csharp` |
| Scenes, `.tscn`, nodes, autoloads, "node not found", freed instance, bad `res://` path | `godot-nodes-scenes` |
| Signals, groups, event bus; a handler fires twice or never | `godot-signals-groups` |
| Player/NPC walking, `CharacterBody2D`, floor detection, slopes | `godot-2d-movement` |
| Bodies, Areas, collision layers/masks, raycasts, Area signals | `godot-physics` |
| TileMap layers, TileSet, terrain, runtime cells | `godot-tilemap` |
| Custom `Resource`, `.tres`, data for items/enemies/settings | `godot-resources` |
| Writing or fixing a shader (`.gdshader`, `canvas_item`), compile errors | `godot-shaders` |
| Shader effect math: dissolve, outline, rim, post effects (e.g. water) | `shader-programming` |
| HUD, menus, Controls, anchors, Containers, Theme, focus, resize drift | `godot-ui-control` |
| HUD flow, readable bars, safe areas, controller navigation in menus | `game-ui-ux` |
| Animation: `AnimatedSprite2D`, `AnimationPlayer`, `AnimationTree`, tweens | `godot-animation` |
| Sound, music, `AudioStreamPlayer`, audio buses | `godot-audio` |
| Sound/music design choices: layers, loops, mixing | `audio-design` |
| Export presets, export templates, CLI export, build size | `godot-export` |
| Camera follow, zoom, bounds, deadzone, look-ahead, shake offset | `camera-systems` |
| Hit/jump feel: screen shake, hit-stop, knockback, eased tweens | `game-feel` |
| Making or sourcing art: sprites, tilesets, icons, palette, licence records | `create-game-assets` |
| Look and mood: lighting, materials, particles, reflections, "make it feel..." | `game-visuals` |
| Save/load, slots, autosave, "continue" button, corrupted saves | `save-systems` |
| InputMap actions, buffering, controller, deadzones, rebinding | `input-systems` |
| Enemy/NPC AI: patrol, chase, state machines, steering | `game-ai` |
| Behavior trees, state trees, utility AI for NPCs or guards | `ai-behavior-trees-utility-ai` |
| NPC talk, dialogue trees, branching conversations | `dialogue-systems` |
| Laying out a level, gating, pacing, soft-lock checks | `level-design` |
| Seeded RNG, loot tables, noise terrain, generated maps | `procedural-gen` |
| Jitter, tunneling, damping, fixed timestep, collision matrix | `physics-tuning` |
| Low FPS, stutter, draw calls, pooling, GC spikes (measure first) | `performance-optimization` |
| GDScript code (addons, editor scripts) | `godot-gdscript` |
| Headless GDScript tests or CI scripts | `godot-gdscript-headless-testing` |
| 3D nodes, cameras, lights, meshes (this game is 2D) | `godot-3d-essentials` |
| Multiplayer, RPCs, network sync (this game is single player) | `godot-multiplayer` |
| Platformer movement, jumps, level rules | `platformer` |
| Shooter gunplay and feel | `fps-shooter` |
| RPG stats, quests, inventory, progression | `rpg` |
| Roguelike runs, permadeath, item pools | `roguelike` |
| Tower defense waves, towers, economy | `tower-defense` |
| Survival crafting, resources, day/night | `survival-crafting` |
| Puzzle rules and progression | `puzzle` |
| Card game rules, deck and hand UI | `card-game` |
| Visual novel branches, flags, text flow | `visual-novel` |
| Design doc (GDD) or feature notes kept true to the code | `game-docs` |
| Quick throwaway prototype of one mechanic | `prototype-fast` |
| Autonomous improve/playtest loop on the game | `game-loop` |
| Game jam entry under a deadline | `game-jam` |
| Publish or update the game on itch.io | `itch-publish` |
| Publish or update the game on Steam | `steam-publish` |

Two or more skills can apply at once (for example `godot-shaders` + `shader-programming`).
Load all that fit.

## Working rules

- Keep answers brief, in simple English (ASD-STE100 style).
- Update `docs/PROJECT_NOTES.md` when behavior, files or controls change.
- Check the change: build or run the game before you say it works.
- Put temporary files in the system temp folder and delete them when done.
- Do not commit or push unless the user asks.
- Do not spend money, credits or paid quota (paid MCP tools, paid APIs) without asking first.
