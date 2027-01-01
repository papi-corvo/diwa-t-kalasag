# Kingdom Two Crowns Study: Rain, Water, Reviews, Twists

Date: 2026-12-31

Source video: <https://youtu.be/SY2EcUHr4X8> ("Kingdom Two Crowns (2018) - PC Longplay | Full Game Walkthrough | No Commentary", Longplay Nexus, 8:23:31).

This study measured frames from the video and from our game, and read the Steam reviews of Kingdom Two Crowns (app 701160). No code changed.

## 1. Rain in the video

The video is *Kingdom Two Crowns* (2018). Rain falls only in spring. The first shower in the longplay runs from about 10:40 to 12:15 (about 1.5 min, sampled every 5-10 s). At the same screen size (854x480):

- **Streaks in the air:** short, thin (1-2 px), and almost straight down (about 0-4 deg lean). Length: median 9-11 px, 90% are 16-18 px or less, longest about 20-23 px.
- **Streaks over the river:** none. The rain layer does not draw over the water. The river shows only short white horizontal dashes.
- **Rain marks at the bottom of the screen:** the dashes get longer and brighter toward the bottom. Near the far bank they are about 2-5 px long. Near the bottom edge they are about 8-20 px long and 2 px thick. They show the same perspective as the water.
- **Air and sky:** pale grey fog. Far trees turn into grey silhouettes. The sun is not visible. The scene turns misty grey, not darker.

**Our rain now** (`Shaders/rain.gdshader`, 1920x1080): three layers, 9/12/18 px long, 3 px wide, 22% lean (about 12 deg). Streaks draw over the whole screen, including the river. On the river the water shader draws oval ring outlines (one dot, two rings), not dashes. The sky stays blue with white clouds and the sun.

**Gaps:** our streaks are 2-3x shorter by screen height and lean too much. Our streaks are too many and too bright. We draw rings instead of long dashes on the water. Our sky does not turn grey in rain.

## 2. Water reflection

What I measured (frame-to-frame match between the water and the mirrored land above it; 1.0 = perfect copy):

| | Kingdom Two Crowns | Our game |
|---|---|---|
| Waterline from top of screen | 61% (water is 39% of the screen) | 69% (water is 31%) |
| Mirror squash | about 1.2-1.25 | 1.0 |
| Reflection at start of water | 0.22-0.26 | 0.71 |
| Reflection at middle | 0.14-0.20 | 0.18 |
| Reflection gone after | about 100-125 px below the bank (55-65% of the water) | about 100 px (about 66% of the water) |
| Bottom water colour | (0.23, 0.27, 0.31), lighter, with bright white dashes | (0.17, 0.25, 0.33), darker and bluer, dim dashes |

So our mirror is not weaker near the bank. It is stronger there. The "lost reflection" feeling comes from four other things:

1. **Less water on screen:** 31% vs 39%. Our brown bank strip (ground line y 64 to waterline y 89.5) takes 25 world px, and the river is only 114 world px deep.
2. **Fast fade:** with `reflectivity 0.55`, `deep_fade 0.6`, `fade_depth 90`, the mirror drops to 0.55 at the bank, 0.34 at half depth, and stops at 0.22 from world depth 90 onward. K2C keeps reading detail to the bottom quarter.
3. **Dim glints:** ours mix `edge_color` at 0.35. K2C's dashes are near white.
4. **Dark body:** `deep_color` (0.08, 0.13, 0.17) is darker and bluer than K2C's bottom water.

Tune (applied 2026-12-31): `reflectivity` 0.55 -> 0.68, `fade_depth` 90 -> 115, `reflection_stretch` 1.0 -> 1.15, `glint_amount` 0.35 -> 0.55 mixed to `foam_color`, `deep_color` (0.08, 0.13, 0.17) -> (0.14, 0.19, 0.23), river polygon deepened 35 world px (depth 114 -> 149), and the camera moved down 38 world px so the waterline sits at 61% of the screen (water = 39%, like K2C). Changed in `Shaders/ilog_water.gdshader`, `Scene/world.tscn` and `Scene/test_player.tscn` (Camera2D position -26 -> 12.36). Before/after: `docs/reflection_before_after.png`.

## 3. Steam reviews: what to borrow

Base game: about 89% positive from about 43k reviews. Frequencies below are estimates from review-text aggregators, not official data.

**Asked for and never added (good gaps to fill):**
- **In-game almanac / ledger.** "Nothing is explained" is 36% of negative reviews. A book that fills with a short note on each thing you meet was proposed by reviewers and never shipped.
- **Undo / demolish / recall orders.** Players still ask in 2025-2026. Devs said no.
- **Clear roster and counts on the HUD** (who does what, how many archers, etc.).
- **Key rebinding.** Still missing.
- **Less riding:** grind and edge-to-edge rides are 37% of negatives.
- **Unit AI that you can trust.** It is the top strongly-negative theme. If our workers obey clear orders, say it in the store page.
- **Co-op fairness** (equal mounts/tools for both players) and more than two players.

**What players love (keep):** art, atmosphere and audio (about 23%), the simple core loop (about 68%), and two-player co-op (about 18%).

**View on the strategy:** yes, it is a good plan. Pick only 3 gaps that fit the setting and show them on the store page. Picks: the "Aklat" ledger that fills as you play, recall/undo of orders, and a clear roster HUD. They are cheap next to new systems and they answer the loudest complaints.

## 4. Twist list (to avoid a copycat label)

1. **Our own conflict:** colonial Philippines. The enemy is the Guardia Civil, the tribute collector, and tulisan bandits, not monsters called Greed. No folklore creatures, per the project rules.
2. **Two seasons plus typhoon:** Tag-Araw (dry) and Tag-Ulan (rain, the one to tune), plus Bagyo events that you must prepare for and repair after. K2C has four European seasons and snow. Rain makes crops grow faster, so it is a gift and a risk.
3. **Make the purse and table the signature hook.** Dragging coins into the box, throw strength, "Too much", the abaca pouch, the coin bounce into the river: K2C has nothing like this. Put it in the trailer and the first screenshot.
4. **Bayanihan:** when several villagers work on one build, it goes faster. A local idea that replaces "hire one worker".
5. **Tribute with a deadline:** a monthly payment to the colonial authority. Pay, hide, or refuse. This can replace the night-wave pressure or sit beside it.
6. **Look:** bahay kubo, bakod, banca, banig-style UI panels, Filipino role names. Do not copy K2C's HUD layout or sun/moon art.

## 5. Next steps

Pick one and start: the rain tune, the reflection tune, the ledger, or recall/undo.
