# Neon Shift: Arena Clash — Signature Features

## The hook: "Your view is their paint"
Colour is light. Blocks are Red / Green / Blue and **mix additively** when they overlap in a projection
(R+G = Yellow, R+B = Magenta, G+B = Cyan, all three = White).
When you Lens Shift, your board's 2D light-map is **painted onto your opponent's bottom layer** —
recolouring their blocks. Help yourself, sabotage them, in one swipe.  *(Core: `Projector`, `Simulation.PaintFromOpponent`)*

## Clears
| Clear | Rule | Reward | Sent to opponent |
|---|---|---|---|
| Chroma Burst | full row, one colour | +3 s, 100 pts | Static block |
| Prism Burst | full row that mixes to White | +5 s | Static + Forced Shift |
| Combo (≤2 s apart) | 2+ clears | multiplier | Fog |
Static (grey) junk can only be cleared by a White row → comebacks are always possible.

## Beat Sync
The arena pulses to the music (120 BPM). Clears landing **on the beat** (±100 ms) score ×2.
Every block, grid line and HUD element breathes with the beat → the whole screen feels alive.

## Heat → Overdrive
Clears fill a Heat bar. At 100, trigger **Overdrive** (6 s): ×2 score, music drops into the chorus,
the arena flips to inverted neon colours, trails on every block.

## Prism blocks
Rare wildcards that become whatever colour they're projected against — the "aha" piece for puzzles.

## Visual identity (catchy + readable)
- Synthwave palette: deep indigo background, hot magenta / electric cyan / acid yellow blocks.
- Colour-blind safe: each primary also has a **shape glyph** (▲ Red, ● Green, ■ Blue); mixes combine glyphs.
- Bloom + chromatic-aberration pulse on clears; screen-wide colour wave rolls across when you send a Paint.
- Lens Shift = the camera spins with a light-streak whoosh; opponent sees a 200 ms rainbow telegraph.
- Juice: hit-stop 2 frames on Prism Burst, confetti voxels shatter in the cleared colours, haptics on mobile.

## Social & retention
- **Colour-splash emotes** (`PacketType.Emote`): splat paint on the opponent's preview panel.
- Equip a **Signature Colour**: your Static junk arrives tinted with your colour so rivals know who hit them.
- Daily "Chroma Challenge": one seeded puzzle, global leaderboard, shareable 6-second replay GIF.
- Seasons with themed palettes (Sunset Season, Arctic Season) — cosmetic only, never pay-to-win.

## Campaign twist
World map is a **colour wheel**: each sector teaches one mix (Yellow world, Cyan world…), the centre is the White boss —
a giant cube you must solve from all 5 Lens angles.
