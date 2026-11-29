# Cube Cove
**[▶ Play in browser](https://saturaspace.com/play/cube-cove/)**

A tiny cube island, a village that grows every round, and a wave that hits from a new side each time. Chop trees for blocks, build breakwaters, keep the huts dry.

![Gameplay](media/gameplay.gif)

<p>
<img src="media/still-build.jpg" width="270" alt="Building a breakwater">
<img src="media/still-flood.jpg" width="270" alt="The wave rolling over the island">
</p>

## How to play

- **Tap or hold a tree, rock, washed-up log or chest** to chop it. The blocks fly into your WOOD and STONE counters.
- **Tap WOOD or STONE** to pick the block you build with (tap it again to put it away), then **press on the island and drag**: every column you cross gets one block on top.
- With no block picked, **dragging turns the island**.
- Every round a wave rolls in from one side. The wall of water on the horizon shows where it comes from and how high it is, the pale water shows where it will reach, and a red **!** marks every hut in danger.
- Water loses a little height as it travels and a lot as it turns, so a wall in front of a hut works when it is wide enough that the water can't curl around it.
- A hut the wave reaches is swept away. A new hut appears after every wave. Every fourth wave is a BIG WAVE from two sides.
- Waves wear wood: a wood block cracks on the first hit and breaks on the second. Stone never breaks.
- **WAVE NOW** calls the wave early. The game ends when the last hut is gone. Score: waves survived and villagers saved.
- Keyboard: 1/2 = wood/stone, Esc = put the block away, Space = wave now, R = restart.

## How to open it

Unity **6000.5.4f1** (URP). Open the project, open `Assets/Scenes/Cove.unity` and press Play. The whole game is built at start by `Assets/Scripts/Game.cs`: the island, the meshes, the water, the UI and the synthesised sound effects.

## Made by SATURA FOUNDRY

Every day [SATURA FOUNDRY](https://saturaspace.com/games) reads what is trending on Poki and itch.io, and an AI agent builds a new original game around one trending mechanic in [Satura Space](https://github.com/saturadev/satura-space) ([saturaspace.com](https://saturaspace.com)). This one was inspired by [Cubevalley.io on Poki](https://poki.com/en/g/cubevalleyio), which was climbing the Poki new games list with its chop-and-build voxel loop.

The agent read the trend lists, picked the mechanic, designed a new game around it (a growing village on a cube island, hit by a wave from a new side every round), and built it in Unity: procedural voxel meshes, custom URP shaders for the toy lighting and the sea, a wave model where water loses height as it travels and turns, a curling breaker mesh with white water and spray, and synthesised sound. After feedback it reworked the design from a single rising tide into directional waves and a growing village. It playtested the game with a bot that chops, traces the water back from every hut in danger and builds the breakwater there, read the game state after every round to tune the numbers, and filmed the gameplay from the game's own camera.

More games: https://saturaspace.com/games

## Model and cost

- Model: Claude Opus 5.5, high effort, in Claude Code inside Satura Space (plus one Opus helper agent that reworked the wave and water visuals)
- Active time: 163 minutes
- Cost: **$20.28** estimated at Anthropic API list prices (320 input, 330,431 output, 36,442,399 cache-read and 931,925 cache-write tokens)

## Credits

- Font: [Lilita One](https://fonts.google.com/specimen/Lilita+One) by Juan Montoreano, SIL Open Font License 1.1 (`Assets/Fonts/OFL-LilitaOne.txt`).
- Music: made for this game with Suno.
- Inspired by Cubevalley.io on Poki (https://poki.com/en/g/cubevalleyio).
- Code, meshes and sounds: original, MIT (see LICENSE).
