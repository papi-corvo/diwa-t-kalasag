# Diwa't Kalasag: Mechanics Expansion Plan

Date: 2027-01-01
Status: plan for review. No code changed.

This plan answers two requests:

1. Tools must be made before they can be used. The player makes the first
   copy of a tool by hand, in a short minigame. Then the player teaches a
   villager to make it, one tool at a time. This matters most in the early
   game.
2. A system close to the Nemesis system (Shadow of Mordor, 2014; Shadow of War,
   2017): enemies with names, ranks, traits, and memory of what the player did
   to them.

Revision: the teaching rule. The player makes the first copy, then teaches
villagers one tool at a time; each lesson is the tool minigame. A single
Panday NPC no longer copies every tool. The people the player teaches do the
work. Section 3 shows the change.

The plan expands the architecture so both systems can be built in small steps.

## 1. What the game has now

| File | Lines | What it does now |
|---|---|---|
| `Script/TestSubjects.cs` | 252 | One hub: places the row around the Siga, finds the recruit target, gives jobs in a fixed order, counts Ani, sets the HUD hint. |
| `Script/Npc.cs` | 567 | One class for all roles. A `switch` on `NpcRole` runs patrol, build, farm, guard or Guardia patrol. The tool look comes from the role. |
| `Script/Structure.cs` | 307 | Five kinds (Siga, Bantayan, BahayKubo, Bukid, Bakod), state Blueprint to Building to Built. Look drawn in code. |
| `Script/Purse.cs` | 1431 | One `Control` with three modes: purse, store table panel, recruit hand. Owns the coin physics on screen. |
| `Script/StoreTable.cs`, `HandCoins.cs`, `WorldCoins.cs` | 1237 | Box, palm and world coin physics. Coins are the signature feel of the game. |
| `Script/DayNightCycle.cs`, `DebugControls.cs` | 638 | 240 s day, sky, rain. No day counter and no day event. |
| `Script/WorldLabels.cs`, `PLayerMovement.cs`, `Ilog.cs`, `WaterLight.cs`, `World.cs`, `ParallaxBackground.cs` | 536 | HUD labels, player walk, river, light, FPS, parallax. |

What works: recruit with the hand coin minigame, job order, build, farm, Ani
counter, Guardia patrol with no job, day/night, rain, river.

What is missing for the two requests:

- A tool is not a thing. A Manggagawa gets a hammer because it is a
  Manggagawa. There is no item, no cost, no making.
- No combat, no enemies with a goal, no raids. The Guardia only walks.
- No memory, no names for enemies, no day count, no save. Memory dies when the
  game closes.
- `TestSubjects` mixes scene placement, rules, jobs and HUD text. Every new
  system would grow this one file.

## 2. Pillars

| Pillar | Rule |
|---|---|
| Gawa muna bago gamit | Make before use. A role cannot start work until its tool exists. The first copy of each tool is made by the player's hand. |
| Turuan bago ipagawa | Teach before you ask another to make. A villager cannot make or use a tool until the player teaches him. One lesson teaches one tool. |
| Kaalaman ay nasa tao | Knowledge lives in named villagers. A taught villager carries it for life. More workers mean more lessons. |
| Ang kaaway ay may alaala | The enemy remembers. A named officer returns changed by what the village did to him. |
| The player prepares, never swings | Keep the Kingdom Two Crowns rule. The player does not fight. The player builds, recruits, crafts, and judges. |
| Every system starts with a hand action | The coin physics is our signature. The bribe for an officer is paid on the palm, with the same minigame as recruiting. |

## 3. System A: Kagamitan at Kaalaman (tools and knowledge)

### 3.1 Rule

Two rules join here:

- A tool is a real item in the village. It sits in the tool rack at the Siga.
  A role needs its tool before a villager can start the work.
- The player is the teacher. The player makes the first copy of a tool by
  hand in a minigame. A villager cannot make or use that tool until the
  player teaches him. One lesson teaches one tool.

| Tool | Work it gives | Minigame | Coin cost |
|---|---|---|---|
| Pukpok (hammer) | Manggagawa builds | Panday: strike the hot iron on beat | 5 |
| Asarol (hoe) | Magsasaka farms | Paghasa: drag the blade on the whetstone | 5 |
| Sibat (spear) | Tanod guards and fights | Paninimbang: balance the spear on the finger | 8 |

Numbers are `[ASSUMPTION]`; tune later.

### 3.2 The player makes the first copy

- A craft stone sits left of the Siga (x = Siga x - 16, range 18 px). The
  player stands there, presses E, and the craft panel opens.
- The panel lists the three tools. A tool you can pay for shows
  "E: Gawa Pukpok (5)". Tools you cannot pay for show the cost in grey.
- Pick a tool: its minigame starts. Coins are paid only on success. Closing
  the panel or failing costs nothing. There is no way to lose a tool.
- On success the tool goes to the rack (Siga), and the player knows the
  recipe ("Alam mo: Pukpok") for life.
- The player can always make more copies by hand at the stone, even before
  he teaches anyone.

Why a craft stone at the Siga first: the player must be able to make the
first hammer before any workshop exists. The Siga is the heart of the camp.

### 3.3 The three minigames

All three draw in screen pixels on a new `HUD/Craft` Control, in the same
style as the purse. Mouse only, plus Space for the strike. Each takes 5 to
12 seconds. Each is short on purpose: it is a small hand skill, not a chore.
The same minigame serves two moments: the first copy at the stone, and each
lesson to a villager. One hand skill per tool, used many times.

- **Panday (Pukpok).** A glowing iron bar lies on an anvil. A marker sweeps
  across a bar with a soft and a perfect zone. Click or Space strikes. 3 good
  hits make the hammer. A miss cools the iron one step; 3 misses cool it out
  and the same game restarts free.
- **Paghasa (Asarol).** The player holds the left mouse button on the blade
  and drags left and right across the whetstone. One full stroke adds one
  step. 6 strokes make the blade. Strokes shorter than 40 px do nothing.
- **Paninimbang (Sibat).** The spear lies on a finger. The mouse moves the
  finger along the shaft. Move away from the true balance point and the spear
  tilts more. Keep the tilt small for 2.5 s in total (the bar fills) to make
  the spear.

One shared base handles the panel frame, title, bar, success and close
(`CraftGame`). Each minigame is a small class with `Tick` and `Draw`.

### 3.4 Rack, reserve, return

- `ToolWorkshop` holds rack counts: `Pukpok: 1`, `Sibat: 0`, and so on.
- When a villager takes a job, one tool of that role moves from the rack to
  the villager. The tool drawn in the hand comes from the item, not from the
  role.
- When the villager goes back to Kababayan (job done, no open job), the tool
  goes back to the rack.
- The rack has no recipe lock now. Knowledge is the lock, and it lives in
  people.

### 3.5 Teaching a villager

- A new Kababayan knows no skill. He waits near the Siga.
- The player walks to a free Kababayan and presses E. The teach panel opens.
  It lists the tools the player knows and this villager does not know:
  "E: Turuan: Pukpok (5)".
- Pick a tool: the player plays its minigame again, and the villager stands
  beside the stone and watches. On success the player pays the tool cost, one
  copy goes to the rack, and the villager learns the tool ("Alam: Pukpok").
  On fail or close, no coins are lost and the lesson is not learned.
- A lesson makes a real copy. Nothing is wasted: the new student can take
  the copy from the rack and start work at once.
- One lesson at a time. A villager learns one tool, uses it, and takes the
  next lesson only when the player gives it. No villager can hold two
  lessons at once. Max 3 learned tools per villager `[ASSUMPTION]`.
- The player teaches every lesson in this plan. A learned villager cannot
  teach another one yet (see decision 6).
- A learned villager takes the work of his tool: Pukpok gives Manggagawa,
  Asarol gives Magsasaka, Sibat gives Tanod. He can also make copies of any
  tool he knows (3.6).
- To grow the workforce, the player teaches more villagers. Two Manggagawa
  cost two Pukpok lessons. Every new tool the player learns can be taught to
  each villager.
- E order becomes: table, recruit, teach, craft stone, loose purse. The craft
  stone is far enough left of the Kababayan homes (right of the Siga) that
  the prompts do not fight.

### 3.6 Learner copies at the Pandayan

- New place kind `Pandayan` (forge and workbench). It is a blueprint in the
  row (new size, placed by `PlaceAroundBase`). Look: four posts, open shed
  roof, forge with embers, anvil, hanging tools.
- With a built Pandayan, the player can ask for a copy at the craft stone.
  The panel shows "E: Ipagawa Pukpok (5)" for each tool that at least one
  free villager knows.
- A free villager who knows that tool walks to the Pandayan and works. One
  copy takes 20 s. Coins are paid when the copy is done. The copy goes to
  the rack.
- If the player gives that villager a job, the copy work pauses. Nothing is
  lost.
- With no Pandayan, the player makes copies by hand at the stone, and taught
  villagers can only use tools they know. The early game is hands-on; the
  mid game hands the repeat work to the people the player taught.
- One villager works the Pandayan at a time. A second request waits in line
  `[ASSUMPTION]`.

### 3.7 Job rule with tools and knowledge

The job order stays: Manggagawa, Magsasaka, Tanod, then idle. A job is open
only when its place needs work, its tool is in the rack, and a free villager
knows that tool. If the first job does not fit, try the next one.

The HUD hint says what is missing:

- A blueprint needs a hammer, no villager knows Pukpok: "Walang marunong ng
  Pukpok. Turuan ang Kababayan."
- A villager knows Pukpok, no hammer in the rack: "Kailangan ng Pukpok. Gawa
  sa Siga."
- A free taught villager with a free tool: no hint needed.
- Near a bounded Kababayan: "E: Pay 10 to recruit Kababayan" (unchanged).

This makes the first loop: recruit a Kababayan, learn that no one knows a
hammer, make the hammer by hand, teach the Kababayan Pukpok, then he builds.

### 3.8 Example: first 10 minutes

1. Day 1, morning. The player has 63 coins in the purse. Four Kababayan wait
   near the Siga. The Bahay Kubo, Bukid and Bakod are blueprints.
2. The player pays 10 on the palm. The Kababayan hops and waits near the
   Siga. He has no skill and gets no job. The blueprint hint says no one
   knows Pukpok.
3. The player walks to the stone by the Siga, opens the craft panel, and
   strikes the iron on beat. He pays 5. The Pukpok drops into the rack with
   a hop. "Alam mo: Pukpok."
4. The player presses E on the Kababayan and picks Pukpok. He strikes the
   iron again while the villager watches. He pays 5. A second Pukpok goes to
   the rack and the villager learns Pukpok. The hint at the blueprint is
   gone.
5. The villager takes one Pukpok, walks to the Bahay Kubo, and builds it.
6. The player makes the Asarol once, then teaches it to a second Kababayan.
   The second villager takes the Asarol and the Bukid starts to give Ani.
   The Sibat comes next, for a Tanod.
7. The player builds the Pandayan. Now the craft panel offers "Ipagawa" for
   known tools, and taught villagers make copies while the player does other
   things.

### 3.9 Room to grow: a table of skills

- Every skill is one row in `SkillDefs`: id, name, tool item, minigame class,
  coin cost, the work it unlocks, the time for one copy.
- A new skill needs one row, one minigame class and one small drawing. No new
  system.
- Skills can be tools now (Pukpok, Asarol, Sibat) and other work later
  (cooking, weaving, mending, and more). Any work that can be made can become
  a minigame the player learns once and teaches to villagers.
- Each new skill gives the player two moments: learn it once (the first
  copy), then teach it to each worker (one lesson each). This is how the
  game gets many minigames without turning them into chores.

### 3.10 Small signs of life

These cost little and make the village feel awake:

- The student walks to the stone during a lesson and faces the player. He
  hops when the strike lands.
- A learned villager with no work stands near the Siga with his tool on his
  back. He faces the place that needs work.
- Every villager shows his name and what he knows ("Alam: Pukpok, Asarol")
  when the player stands near him.
- A villager lost to the Guardia is remembered with his name and his skills
  in the officer's memory (5.5).

## 4. System B: the first raid (the base for the Alaala)

The Nemesis-like system needs enemies that act. Keep the fight simple: one
lane, automatic, no player swing.

- **Who comes.** A raid (Hukbo) walks in from the right edge of the village.
  The first raid comes at sunrise of day 4. Later raids come every 3 to 4
  days, and sooner if tribute is refused (later feature).
- **Warning.** With a built Bantayan, a bell warns one day before ("Sasapit
  ang hukbo bukas"). Every raid gets a banner when it starts.
- **The line.** Bakod first (it blocks them; they hit it). Then the Tanod
  steps forward from the Bantayan and fights. Then places in the row, then
  the Siga.
- **Fight.** One enemy faces one defender at a time, 12 px apart. Each has
  HP, an attack timer and a small HP bar. Tanod: HP 30, spear 7 damage every
  0.9 s. Guardia soldado: HP 18, 5 damage every 1.0 s. All `[ASSUMPTION]`.
- **Losses.** A fallen Tanod is down for the rest of the raid and sits out
  one day. A Guardia who falls is out of the raid (he is "beaten"; his fate is
  in System D). If the Guardia reach the Siga, they take half the Ani and
  leave; the Siga fire goes out until the player relights it with E.
- **No player harm.** The player cannot be hurt. The player watches and
  chooses (System D).
- **Repairs.** A broken Bakod is a new state (Broken). A Manggagawa rebuilds
  it for coins (or Ani). A place damaged by a raid shows cracks and is
  repaired the same way.
- **The day counter.** `DayNightCycle` raises a `DayAdvanced` event when the
  clock passes midnight. A small `Calendar` keeps the day number and the
  next raid day.

Items a raid needs that do not exist yet: `Enemy` node (same sprite sheet,
code-drawn rifle, rank marks), `RaidDirector`, place HP, downed state for
Tanod, raid banner.

## 5. System C: Alaala (the enemy remembers)

This is our Nemesis-like layer. It sits on top of System B.

### 5.1 What we take from the Nemesis system

| Nemesis (Shadow of Mordor / War) | Diwa't Kalasag |
|---|---|
| Named captains made by the game, each with a look, strengths and weaknesses | Named Guardia Civil officers made from a seed: name, rank, look marks, traits |
| An orc that beats you is promoted and remembers you | An officer who beats the village is promoted and remembers the village |
| An orc that survives a defeat comes back scarred, sometimes with a new strength | An officer who survives a defeat comes back with a new mark and a counter to the tool that beat him |
| Power struggles and a ladder of ranks | Rank slots (Kabo, Sarhento, Teniente, Kapitan); wins open the next rank |
| Branding turns an enemy into a servant | Utang na loob: spare or bribe an officer on the palm, and he secretly helps you |
| Army screen with the whole enemy ladder | Ulat (report) panel: known officers, rank, traits, last memory, status |
| Permadeath of the player gives weight | Named villagers. A lost villager is gone, and the officer remembers the name he took |

What is ours, not from Nemesis: the colonial setting and ranks, the
"utang na loob" ally, the hand-coin bribe, tool-based traits, and daytime
raids.

### 5.2 Officers and ranks

- Ranks: **Kabo** (corporal), **Sarhento** (sergeant), **Teniente**
  (lieutenant), **Kapitan** (captain).
- Roster: 2 Kabo, 2 Sarhento, 1 Teniente, 1 Kapitan (6 slots).
- Start: 2 Kabo and 1 Sarhento are known. The other slots are vacant. A
  vacant slot fills by promotion of an officer with a win, or by a new
  arrival from the town after 2 days.
- The raid leader is the highest filled rank that the day pressure allows:
  Kabo from day 4, Sarhento from day 8, Teniente from day 14, Kapitan after
  the player refuses tribute twice (tribute is a later feature).
- Soldiers per leader: Kabo 1, Sarhento 2, Teniente 3, Kapitan 4.

### 5.3 Identity from a seed

- A save seed and an officer index make the same officer every time.
- Given name and surname come from two pools of era names (for example
  Isidro, Tomas, Andres, Ramon, Pablo, Elias, Crispin, Basilio; del Rosario,
  Mercado, Reyes, Santos, Bautista, Cruz, Salazar, Villanueva).
- A title comes from the first trait: "Isidro Mercado, ang Matigas ang Ulo".
- The look is the Guardia sprite plus drawn marks: hat type (salakot or
  wide hat), sash colour, mustache, scar, eyepatch, bandolier, limp. Marks
  come from the seed and from memory (a lost eye adds the eyepatch).

### 5.4 Traits

Each officer has 2 strengths or weaknesses at the start, one more slot for a
counter-trait learned in play. Traits change real numbers in the fight.

| Trait | Kind | Effect |
|---|---|---|
| Matigas ang Ulo (stubborn) | Strength | Does not flee. Takes 1 extra hit. |
| Mabilis ang Kamay (quick hand) | Strength | Attacks 20% faster. |
| May Baril (has a rifle) | Strength | One shot at range at the start of the fight; 8 damage. |
| Sanay sa Bakod (used to fences) | Strength | Breaks Bakod twice as fast. |
| Mahusay sa Utos (good at command) | Strength | Brings 1 extra soldier. |
| Sugapa (greedy for bribes) | Weakness | Bribe price is 25% lower. |
| Takot sa Apoy (afraid of fire) | Weakness | Refuses to pass a lit Siga; if the fire is lit, he leaves after his soldiers fall. |
| Takot sa Sibat (afraid of spears) | Weakness | Takes 25% more spear damage. |
| Mahina ang Tuhod (weak knees) | Weakness | Walks 25% slower. |
| Bulag sa Dilim (blind in the dark) | Weakness | Raids that start before sunrise are 25% weaker. |

### 5.5 Memory (Alaala)

Each officer keeps a short log (last 6 entries). One entry:

```
Day 4 | Beaten | Cause: Sibat | Lost: 1 soldier | Tactic: Tanod line
Day 7 | Won    | Cause: Siga  | Took: Isko (Kababayan) | Stole: 4 Ani
```

The log changes the officer in three ways:

- **Scar.** After a defeat he survived, he gains one look mark and a grudge
  line. After a win, his rank points go up.
- **Counter-trait.** After 2 defeats to the same cause, he learns the counter:
  Sibat gives "Sanay sa Sibat" (spear damage -30%), Bakod gives "Sanay sa
  Bakod", fire gives "Ganid sa Apoy" (will not stop for a small fire). The
  card shows it, so the player can change plan.
- **Grudge line.** On the next meeting, a card shows name, rank, title,
  traits, scars and one line that names the past: "Natalo ako sa sibat mo,
  araw 4. Ngayon, may sagot na ako." Lines come from small pools per cause.

Villagers get names too. A villager taken by the Guardia is removed for good,
and his name stays in the officer's memory. This is the stake that Nemesis
gets from the player dying.

### 5.6 The Ulat (report) panel

A HUD panel (later the Aklat ledger from the study) lists every known
officer: name, rank, title, traits, marks, status (Active, Turned, Fallen)
and last memory line. It opens from the Siga with E when the purse is shut
(after recruit and craft in the E order). It is the "army screen" of our
game, in local form.

## 6. System D: Hatol and Utang na loob (judgment and debt)

When the last soldier of a raid is down and the officer still stands, he
kneels and drops his weapon. The player walks to him and presses E. A small
panel, **Hatol**, offers three choices:

| Choice | What happens |
|---|---|
| Tapusin (finish) | He is gone. His slot becomes vacant. A new officer fills it later; sometimes a "kapatid" (brother) with a grudge for the same officer. |
| Bitawan (let go) | He flees. He remembers mercy: +1 grudge point toward the village, and a chance to accept a bribe later. |
| Suhol (bribe) | The palm coin panel opens with his price. Exact price: he becomes **Turned**. Overpay: "Too much". Close: he waits. |

- Bribe price: 15 for Kabo, 25 for Sarhento, 40 for Teniente, 60 for
  Kapitan, modified by traits (Sugapa -25%).
- **Turned** means utang na loob. He is a secret ally. A turned officer gives
  one benefit per raid: warning of the exact raid day, a 1-day delay of the
  raid, the rival officer weakened (-1 soldier), or in the next raid he
  fights for the village. The benefit is picked by rank.
- **Exposure.** Each raid, a turned officer has a 20% chance to be found out.
  If so, he is gone, and the next raid brings 1 extra soldier.
- The bribe uses the same palm minigame as recruit: exact price pays, overpay
  shows "Too much". This joins the signature coin feel to the enemy system.

## 7. Architecture

### 7.1 Shape

Keep the project style: one `world.tscn`, code-drawn art, no new assets, no
new dependencies. Add three layers under the scene nodes:

```
Scene nodes (view)          Plain C# systems (rules)       Data tables (numbers)
World/YSort/...      ->     Script/Systems/*.cs      <-    Script/Data/*.cs
HUD/* (Controls)            hold state, no nodes           static tables
```

The rules live in plain C# classes, so a probe or a test can call them
without a scene. Scene nodes call the rules and draw the result.

### 7.2 New files

| File | Type | Job | Phase |
|---|---|---|---|
| `Script/Data/ToolDefs.cs` | static | `ToolId`, `ToolDef`, recipe table, costs, minigame class, work role | 1 |
| `Script/Data/OfficerDefs.cs` | static | `OfficerRank`, `TraitId`, trait table, name pools, grudge lines | 3 |
| `Script/Systems/GameEvents.cs` | static | C# events between rules, nodes and HUD | 0 |
| `Script/Systems/VillageState.cs` | plain | Ani, day, coins summary, tools, known places; save view | 0 |
| `Script/Systems/JobBoard.cs` | plain | Job list, tool rule, `TryAssign(npc)` (from `TestSubjects.TryGiveJob`) | 0 |
| `Script/Systems/ToolWorkshop.cs` | plain | Rack counts, `CanCraft`, `Add`, `TakeFor(role)`, `Return`, copy queue for the Pandayan | 1 |
| `Script/Systems/Knowledge.cs` | plain | What each villager knows, one lesson at a time, `CanTeach`, `Teach`, `Knows` | 1 |
| `Script/Systems/EnemyRoster.cs` | plain | Seeded officers, rank slots, traits, memory log, promote, replace, turn, expose | 3 |
| `Script/Systems/RaidPlan.cs` | plain | What a raid brings: leader, soldiers, trait changes | 2 |
| `Script/Systems/SaveService.cs` | plain | `Save()` / `Load()` to `user://diwa_save.json`, version field | 4 |
| `Script/Systems/Calendar.cs` | plain | Day number, next raid day, warning flag | 2 |
| `Script/Enemy.cs` | Node2D | Raid soldier and officer: walk, HP, attack, HP bar, look, rank marks | 2 |
| `Script/RaidDirector.cs` | Node | Runs one raid: spawn, order, end, outcomes; calls the roster | 2 |
| `Script/UI/CraftPanel.cs` | Control | Craft menu, teach menu and the three minigames (`CraftGame` base) | 1 |
| `Script/UI/OfficerCard.cs` | Control | Intro card, memory card, Ulat report | 3 |
| `Script/UI/JudgePanel.cs` | Control | Hatol panel; calls `Purse.OpenBribe(price, onPaid)` | 4 |

Changes to existing files:

- `TestSubjects.cs` becomes the scene hub only: placement, player offsets
  and hint text. Job and tool logic move out. Rename to `Village.cs` is
  proposed `[CALL]`; the node path can stay `YSort/TestSubjects` in phase 0.
- `Npc.cs`: tool look comes from `Npc.Tool` (a `ToolId?`), not from the role.
  `Npc.Knows` (from `Knowledge`) sets which roles he can take. Add `Watch`
  (lesson) and `CraftCopy` (Pandayan) states, then `Fight` and `Flee`. Keep
  the role `switch` for now; split into task classes only if it passes 800
  lines.
- `Purse.cs`: add a `PanelMode.Bribe` mode that reuses the recruit hand
  layout with a new price and title. Do not split the 1431-line file in this
  work; the drawing state is shared too much to make a split safe now.
- `Structure.cs`: add `Pandayan` kind and look; add HP and `Broken` state to
  Bakod and places; repair path through the Manggagawa.
- `DayNightCycle.cs`: raise `DayAdvanced` on midnight wrap; the `Calendar`
  listens.
- `Scene/world.tscn`: Pandayan node, `HUD/Craft`, `HUD/OfficerCard`,
  `HUD/JudgePanel`, `YSort/Enemies`, `World/RaidDirector`.

### 7.3 Events (`GameEvents`)

`PlayerLearned(tool)`, `ToolCrafted(tool, byHand)`, `VillagerTaught(npc, tool)`,
`ToolReserved(tool, npc)`, `JobStarted(npc, job)`,
`StructureBuilt(place)`, `StructureBroken(place)`, `DayAdvanced(day)`,
`RaidWarned(day)`, `RaidStarted(plan)`, `RaidEnded(outcome)`,
`OfficerDefeated(officer)`, `OfficerSurrendered(officer)`,
`OfficerTurned(officer)`, `OfficerPromoted(officer)`,
`OfficerExposed(officer)`, `VillagerLost(npc, byOfficer)`.

Each listener subscribes in `_Ready` and unsubscribes in `_ExitTree`.

### 7.4 Data flow: one build job

```
Player at craft stone, E
  -> CraftPanel starts Panday minigame
  -> success: GameEvents.ToolCrafted(Pukpok, true) -> player knows Pukpok
  -> ToolWorkshop.Add(Pukpok, 1)
Player recruits Kababayan (palm minigame, unchanged) -> npc waits, knows nothing
Player at free Kababayan, E, picks Pukpok
  -> CraftPanel starts Panday minigame; npc enters Watch state
  -> success: GameEvents.ToolCrafted(Pukpok, false)
     -> ToolWorkshop.Add(Pukpok, 1); Knowledge.Teach(npc, Pukpok)
     -> GameEvents.VillagerTaught(npc, Pukpok)
  -> JobBoard.TryAssign(npc)
     -> first open blueprint: BahayKubo -> needs Pukpok, npc knows Pukpok, rack has 1
     -> ToolWorkshop.Take(Pukpok) -> npc.Tool = Pukpok
     -> npc.StartJob(Manggagawa, BahayKubo) -> GameEvents.JobStarted
  -> Npc builds; Structure.AddBuildProgress (unchanged)
  -> built: GameEvents.StructureBuilt; npc.OnJobDone -> JobBoard -> returns tool or takes next
```

### 7.5 Data flow: one raid with memory

```
Calendar: raid day at sunrise -> RaidDirector picks RaidPlan from EnemyRoster
  -> GameEvents.RaidWarned (Bantayan bell, one day before)
  -> raid start: Enemy nodes walk in -> combat with Tanod / Bakod
  -> outcome:
     - village wins, all soldiers down: officer kneels -> JudgePanel
         Tapusin: roster.Remove(id); memory closed; slot vacant
         Bitawan: roster.Adapt(id, cause, "spared"); mark + grudge
         Suhol: Purse.OpenBribe(price) -> paid -> roster.Turn(id)
     - village wins, officer escaped: roster.Adapt(id, cause, "fled")
     - village loses: roster.RecordWin(id, stolenAni, captives); promote
  -> RaidDirector ends; Calendar sets next raid day
  -> SaveService.Save() at dawn and after each raid
```

### 7.6 Rules for the code

- One home for numbers: data tables in `Script/Data/` and constants in the
  system that owns them. Scene nodes do not hold game numbers.
- Rules get the player's actions as calls (for example `TryAssign`,
  `RecordEncounter`), not by reading scene nodes.
- Scene nodes still do all drawing, in the current style.
- Save JSON has a `version`. Loading ignores fields it does not know and
  fills missing fields with start values.
- Probe hooks on the scene hub: `DebugSetDay`, `DebugSpawnRaid`,
  `DebugGrantTool`, `DebugSkipMinigame(ok)` so the headless check pattern
  still works without real mouse input.

## 8. Phases

Each phase ends with a working game and one check. Build after each phase.

| Phase | Work | Done when |
|---|---|---|
| 0. Foundation | `GameEvents`, `VillageState`, `JobBoard`, `Calendar`; hub slims; no visible change | Build 0 errors. Probe: recruit, build, farm, Ani count as before |
| 1. Gawa muna bago gamit | Tools, rack, craft stone, Pukpok minigame, player learns Pukpok, teach one villager, tool and knowledge rule in jobs | Probe: with no Pukpok, a recruit waits; craft Pukpok, rack 1 and player knows it; teach a Kababayan, rack 2 and he knows it; a taught villager takes the tool and becomes Manggagawa; an untaught one does not |
| 1b. All tools, lessons and Pandayan | Asarol and Sibat minigames; lessons for every tool; one lesson at a time and max 3 tools; Pandayan place and `Ipagawa` copies | Probe: taught Asarol unlocks Magsasaka, taught Sibat unlocks Tanod; a villager with no skill cannot take a job; at the Pandayan a villager who knows Pukpok makes a copy for coins |
| 2. First raid | Enemy, RaidDirector, Calendar, Bakod HP and repair, Siga theft and relight, banners | Probe: raid day 4; win path (Bakod holds, Tanod wins) and lose path (Ani taken, fire out); relight works |
| 3. Alaala | Seed roster, names, looks, traits, memory log, scars, counter-traits, cards, Ulat, named villagers | Probe: officer loses to spear, returns with scar, grudge line and Sanay sa Sibat; Ulat lists him; lost villager is gone and named in his memory |
| 4. Hatol and hierarchy | Kneel state, Hatol panel, bribe on the palm, Turned and exposure, promotions, arrivals, save and load | Probe: bribe exact price turns officer; save, reload, roster and memory intact; promotion fills a vacancy |
| 5. Polish | Numbers, more trait and line pools, Aklat link | Play-test notes fixed |

Phase 0 is a pure move: it must not change any visible behavior. This keeps
the current game safe while the new layers go in.

## 9. Starting numbers (all `[ASSUMPTION]`)

- Tools: Pukpok 5 coins, Asarol 5, Sibat 8. Copy time at the Pandayan 20 s.
- Teaching: one lesson is one play of the tool minigame and pays the tool
  cost. One lesson at a time per villager. Max 3 learned tools per villager.
  One copy job at the Pandayan at a time.
- Minigames: Panday 3 hits; Paghasa 6 strokes, 40 px minimum; Paninimbang
  2.5 s inside the tilt band.
- Combat: Tanod HP 30, hit 7 per 0.9 s. Soldado HP 18, hit 5 per 1.0 s.
  Officer extra HP: Kabo +22, Sarhento +37, Teniente +52, Kapitan +72.
  Bakod HP 60; other places HP 30.
- Raid: first raid day 4, then every 3 to 4 days. Leader soldiers: 1 / 2 /
  3 / 4. Steal half the Ani on a loss.
- Roster: 6 slots (2/2/1/1). Start 2 Kabo, 1 Sarhento. New arrival after
  2 days. Counter-trait after 2 defeats to the same cause.
- Bribe: 15 / 25 / 40 / 60. Exposure 20% per raid.

## 10. Not in this plan

- Player fighting, jumping or weapons for the player.
- Tool durability, tool quality levels, material items (bamboo, iron). The
  recipe has an input list so materials can come later.
- Villagers teaching each other or learning by watching on their own. In
  this plan the player teaches every lesson. The rule is written so this can
  change later (decision 6).
- Tulisan as a second faction. The trait and roster tables leave room for a
  faction field.
- A new art pipeline. Every new look is drawn in code, like the places now.
- Map generation, controller support, multiple save slots, music.

## 11. Risks

- **Scope.** Four new systems. The phases keep each one playable alone. Do
  not start a phase before the one above it passes its check.
- **Combat depth.** Keep it one lane, timers and HP. Depth comes from traits
  and memory, not from combat inputs.
- **Lesson grind.** The player plays a minigame for the first copy and again
  for each villager taught. Keep each game short (5 to 12 s) and the same
  length in a lesson. If it feels long, a short lesson (one strike instead of
  three) can come later.
- **Minigame feel.** The coin panels feel good because the mouse moves real
  coins. The three craft minigames must feel the same: direct mouse, short,
  clear feedback. Prototype the Panday minigame first and judge it before
  making the other two.
- **Memory text.** The Alaala only feels real if the card says the right
  past in plain words. Keep line pools short and true to the log.
- **Balance.** A counter-trait should make the player change plan, not make a
  raid impossible. The other answers (Bakod, fire, more Tanod, bribe) must
  always work.

## 12. Decisions to confirm

1. Tool cost: coins only first, recipe ready for materials later (pick), or
   coins plus Ani, or coins plus materials from places?
2. Who makes copies after the first: taught villagers at the Pandayan (pick),
   taught villagers at the craft stone with no new place, or the player's
   hand only?
3. Minigames: one different minigame per tool (pick), or one timing game
   with three skins?
4. Turning: allow spare and bribe, with utang na loob (pick), or only finish
   and let go?
5. Raid time: sunrise, warned one day before by the Bantayan (pick), or
   night raids like Kingdom Two Crowns?
6. Teaching: the player teaches every lesson (pick for now), or can a taught
   villager teach the same tool to a new villager later?
7. Growth cost: each new worker costs one lesson per tool he must know (pick),
   or should a villager learn more from one lesson as he gains practice?
