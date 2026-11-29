# Cube Cove
**[▶ Play in browser](https://saturaspace.com/play/cube-cove/)**

Chop trees, crack rocks, stack a sea wall on a tiny cube island, and keep the hut dry while the tide climbs higher every round.

![Gameplay](media/gameplay.gif)

<p>
<img src="media/still-build.jpg" width="270" alt="Building a wall around the hut">
<img src="media/still-flood.jpg" width="270" alt="Flooded">
</p>

## How to play

- **Tap or hold a tree, rock or washed-up log** to chop it. The blocks fly into your WOOD and STONE counters.
- **Press on the island and drag** to build: every column you cross gets one block on top.
- **Drag on the sea or sky** to turn the island.
- **WOOD / STONE** pick the block you build with. **TIDE NOW** calls the tide early.
- The pale water shows where the next tide will reach. When the timer runs out the sea rises and floods every cell it can reach. If the hut's cell floods, the game is over.
- Waves wear wood blocks at the waterline: a wood block cracks on the first hit and breaks on the second. Stone never breaks.
- Score: tides held. Keyboard: Space = tide now, 1/2 = wood/stone, R = restart.

## How to open it

Unity **6000.5.4f1** (URP). Open the project, open `Assets/Scenes/Cove.unity` and press Play. The whole game is built at start by `Assets/Scripts/Game.cs`: the island, the meshes, the water, the UI and the synthesised sound effects.

## Made by SATURA FOUNDRY

Every day [SATURA FOUNDRY](https://saturaspace.com/games) reads what is trending on Poki and itch.io, and an AI agent builds a new original game around one trending mechanic in [Satura Space](https://github.com/saturadev/satura-space) ([saturaspace.com](https://saturaspace.com)). This one was inspired by [Cubevalley.io on Poki](https://poki.com/en/g/cubevalleyio), which was climbing the Poki new games list with its chop-and-build voxel loop.

The agent read the trend lists, picked the mechanic, designed a new game around it (a sandcastle against the tide on a cube island), and built it in Unity: procedural voxel meshes, custom URP shaders for the toy lighting and the sea, a flood fill for the tide and synthesised sound. It playtested the game with a bot that chops, builds a ring wall and calls the tides, read the game state after every round to tune the numbers, and filmed the gameplay from the game's own camera.

More games: https://saturaspace.com/games

## Model and cost

- Model: Claude Opus 5.5, high effort, in Claude Code inside Satura Space
- Active time: 73 minutes
- Cost: **$9.17** estimated at Anthropic API list prices (174 input, 133,153 output, 15,758,092 cache-read and 419,795 cache-write tokens)

## Credits

- Font: [Lilita One](https://fonts.google.com/specimen/Lilita+One) by Juan Montoreano, SIL Open Font License 1.1 (`Assets/Fonts/OFL-LilitaOne.txt`).
- Music: made for this game with Suno.
- Inspired by Cubevalley.io on Poki (https://poki.com/en/g/cubevalleyio).
- Code, meshes and sounds: original, MIT (see LICENSE).
