# Pikeman walk reference (Kingdom Two Crowns)

Source: https://kingdomthegame.fandom.com/wiki/Pikeman — `File:Pikeman walk.gif`
(fetched 2026-12-30 through wsrv.nl because the wiki image host blocks direct
downloads). Art belongs to Raw Fury / Noio. Reference only — do not ship in the game.

## Facts

- Original GIF: 232 x 192 px canvas, transparent background, 17 colours.
- 6 frames, 150 ms each, 900 ms per loop, loops forever. The walk is in place:
  the sprite bounds return to the same place each loop. Inside the canvas the
  body sways 4 px left and right (x 52..95) and the pike tip dips 4 px (y 0..4).
- Sprite bounds on the canvas: x 52..95, y 0..191 (44 x 192 px). The pike fills
  the top ~100 px; the body is the bottom ~95 px (rows ~96..191).

## Files

- `pikeman_walk.gif` — original animation.
- `frames/walk_0.png` .. `walk_5.png` — each frame cropped to x 48..99, y 0..191
  (52 x 192 px), transparent, 1:1 pixels.
- `walk_strip_x3.png` — 6 cropped frames in a row, 3x nearest, with times.
- `walk_sheet_x4.png` — 3 x 2 contact sheet, 4x nearest, with times.
- `walk_slow_x3.gif` — 3x nearest loop at half speed (300 ms per frame), on a
  checkerboard so the outline is easy to see.
