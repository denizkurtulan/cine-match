<h1 align="center">Cine Match</h1>

<p align="center">A film-studio match-3 puzzle game for mobile · iOS and Android · Unity 6</p>

<p align="center">
  <img src="media/home.png" width="260" alt="Home screen">
  <img src="media/level.png" width="260" alt="A level in the Western episode">
</p>
<p align="center">
  <img src="media/areas.png" width="260" alt="The Areas tab">
  <img src="media/area-complete.png" width="260" alt="The Backlot area, fully built">
  <img src="media/specials.png" width="260" alt="The final level, with spotlights, stunt pigeons and a pyro on the board">
</p>

## About

In Cine Match the player works on a film set, and every level is a shoot. Matching pieces clears the goals, and the
stars earned build the studio's areas (Backlot, Sound Stage) piece by piece. The director on the monitor follows every
move: he cheers at big combos, worries when moves run low and gives a tip when the player is stuck.

The playable 15-level demo is split into three film genres: Western, Space and Jungle. Each episode brings its own
backdrop, board shapes and a new mechanic, and the difficulty curve peaks with one Hard and one Super Hard level.

## Highlights

- Four special pieces (Spotlight, Stunt Pigeon, Pyro, Clapper) and combos between them
- Obstacles: layered cardboard, dark squares, curtains, film tape and lost props
- A director who reacts to how the level is going
- Motion driven by spring physics (mass, stiffness, damping) instead of fixed durations and easing curves: falling
  pieces, swaps, the clapper's snap
- Studio areas unlocked and built step by step with stars

## Tech

- Unity 6 (6000.6.7f1), URP 2D, Input System, C#
- A deterministic match engine independent of Unity (cascades, combos, gravity, shuffles)
- About 690 automated tests (EditMode and PlayMode)
- A level editor, a validator and a bot that tunes difficulty by playing hundreds of games
- Portrait layout that adapts to notched screens

## Project layout

| Path | What is there |
|---|---|
| `Assets/_Project/Scripts/Core` | The board model and match engine (no Unity dependencies) |
| `Assets/_Project/Scripts/Game` | Views, UI, flow, audio and the director |
| `Assets/_Project/Scripts/Motion` | The spring and ballistic motion models |
| `Assets/_Project/Scripts/Editor` | Level editor, validator, scene builder, build tools |
| `Assets/_Project/Tests` | EditMode and PlayMode tests |
| `tools/` | Scripts to run the tests and build for the iOS Simulator from the command line |

## Running it

Open the folder with Unity 6000.6.7f1 and play `Assets/_Project/Scenes/Main.unity` in a portrait Game view
(for example 1080×2340). To run the tests from a terminal (macOS, with the editor closed):

```bash
tools/run-tests.sh EditMode
```

```bash
tools/run-tests.sh PlayMode
```

## Notes

- The recorded sound effects, music and voice lines are not part of this repository. The game falls back to its
  own synthesised sounds, and the five tests that check the recorded audio are skipped.
- All art was made for this project. It does not use any existing game's characters, art or levels.

## Rights

© 2026 Deniz Kurtulan. All rights reserved. The source is published to be read; no licence is granted to reuse the
code, art or other assets.
