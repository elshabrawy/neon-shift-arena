# Neon Shift: Arena

| Folder | What |
|---|---|
| `shared/NeonShift.Core` | Deterministic game rules (board, colour mixing, projection, attacks, bot). Used by Unity **and** the server. |
| `shared/NeonShift.Protocol` | Network packets. |
| `shared/NeonShift.Core.Tests` | `dotnet test` |
| `server/NeonShift.Server` | Authoritative UDP match server (LiteNetLib, port 9050). |
| `client/` | Unity 6 (6000.6.5f1, URP) game. Everything is built from code by `GameRoot`. |
| `prototype/` | Original browser prototype. |

## Workflow
1. Change rules in `shared/NeonShift.Core` → `dotnet build shared/NeonShift.Protocol -c Release` (auto-copies DLLs into `client/Assets/Plugins/NeonShift`).
2. Open `client/` in Unity Hub, scene `Assets/_Project/Scenes/Main.unity`, press Play.
3. Menu **Neon Shift → Setup Project** re-creates materials/panel/scene; **Neon Shift → Build Windows** outputs `client/Builds/Windows/NeonShift.exe`.

Languages: English + Arabic (`Assets/_Project/Scripts/Loc.cs`). Arabic uses UI Toolkit's Advanced text generator (correct shaping + RTL).
Fonts: Orbitron + Noto Sans Arabic (SIL Open Font License).

## Modes
VS AI (3 difficulties) · Online 1v1 · Campaign (6 colour-wheel worlds × 3 levels) · Daily Puzzle (date-seeded, streaks) · Tutorial (auto on first launch).

## Online play
1. Run the relay server: `dotnet run --project server/NeonShift.Server` (UDP 9050; open the port / use a VPS for internet play).
2. In the game: ONLINE 1V1 → enter the server IP → FIND MATCH. Two players are paired automatically.
Lockstep model: both clients run the same deterministic Simulation; the server only relays inputs (InputDelayTicks = 4).

## Features
- Paint previews above the rotate arrows, paint comets, PAINT COMBO bonus (≥4 cells recoloured).
- 60 s matches, SUDDEN DEATH for the last 15 s (×2 score, ×2 time drain), lose if your board fills.
- Hit-stop, rising combo notes, drop ripples, beat-synced arena, background tints to your clears.
- Special blocks: Prism (wildcard), Bomb (blasts neighbours), Ice (two clears), Mirror (copies colour below).
- Signature colour (your junk arrives in it), SPLASH emotes, best-moment replay + auto screenshot (Pictures/Neon Shift).
- Themes: Neon / Ramadan Nights. Colour-blind shapes. Arabic + English announcer (`Resources/Voice/{en,ar}`, generated with Windows voices David/Hoda — replace with studio recordings before release).
- Hint button uses `Solver` (also used by tests to prove every level is winnable).
