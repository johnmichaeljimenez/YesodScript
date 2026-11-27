# YesodScript

A lightweight interpreted scripting language for games.  
Scripts are plain text `.ysl` files that run inside a .NET host.

YesodScript is built so most game logic, menus, dialogue, map behavior, and entity updates can live in scripts instead of C#. The language is sequential and command-oriented. It is not a general-purpose language. It is meant for describing what should happen in a game.

## Design and expectations

YesodScript deliberately keeps its language simple. It avoids expression evaluators, abstract syntax trees (ASTs), and other machinery commonly found in general-purpose programming languages. Instead, scripts use explicit commands, variables, labels, and jumps.

This means some things may take more steps to write than they would in a traditional language. That trade-off is intentional: the goal is a small, readable scripting language for game behavior, not a replacement for C#.

The language and engine are actively used in the example games, so features may change as needed.

## What it currently does well

- Writing game flow, menus, dialogue, and level logic in a readable, sequential style
- Driving 2D and simple 3D rendering through the Raylib runtime
- Handling input, tweens, asset loading, save data, and list/map-style data structures
- Building complete small games (see the included examples)
- Embedding into a C# project with a clear host/runtime boundary

The language is still early. The Raylib desktop runtime is the most complete path. A web runtime and Unity package exist and are under active development.

## Getting started with the examples

The fastest way to see YesodScript is to run one of the included games.

1. Clone the repository
2. Open `YesodScript.slnx` in Visual Studio, or open the folder in VS Code with the C# extension
3. Set `YesodScript.Examples.Raylib` as the startup project
4. Build and run

There is also a VS Code extension in `yesodscript-vscode/` that provides syntax highlighting for `.ysl` files.

The example project loads scripts from its `game/` folders.

## Included games

- [Pong](YesodScript.Examples.Raylib/game/pong/) — A simple paddle game with single-player and two-player modes. Fully playable in [itch.io](https://rateater93.itch.io/pong)
- [Sokoban Heroes](YesodScript.Examples.Raylib/game/sokoban/) — A box-moving puzzle game with Hololive advent characters that have different abilities. Currently work-in-progress.
- [JRPG](YesodScript.Examples.Raylib/game/jrpg/) — A small RPG example with maps, dialogue, and combat. Currently work-in-progress.

## Making a new example game

1. Create a folder such as `YesodScript.Examples.Raylib/game/mygame/`, with `scripts/` and `assets/` folders inside.
2. Add a `game.json` file in `mygame/`:

   ```json
   {
     "id": "mygame",
     "title": "My Game",
     "virtualwidth": 640,
     "virtualheight": 360,
     "pixelart": true
   }
   ```

3. Add `scripts/main.ysl` to get started:

   ```ysl
   @_INIT
       PRINT "Hello from my game!"

   >LOOP
       WAITFRAME
       JUMP LOOP
   ```

4. From the `YesodScript.Examples.Raylib` folder, run the game in Debug mode:

   ```sh
   dotnet run --configuration Debug -- --game mygame
   ```

   Alternatively, in VS Code, change the `args` in [`.vscode/launch.json`](.vscode/launch.json) to select your game:

   ```json
   "args": ["--game", "mygame"]
   ```

   Then run the **Launch Raylib Example (External Terminal)** configuration from Run and Debug.

This opens a blank window and prints the message to the console. Add your game logic to the scripts and put images, sounds, and other resources in `assets/`. Use `LOADASSETS "assets"` in a script when you need to load them. The included games are useful references for what to try next.

## Language basics

Scripts are organized into triggers (entry points) and commands.

```ysl
@_INIT
    PRINT "Hello"
    DEFVAR score 0 int
    DEFVAR message "Press space" string

@GAME_TICK
    JUMPKEYPRESS "Space" ADD_SCORE
    JUMP END

>ADD_SCORE
    ADD score 1
    PRINT "Score is now [[score]]"

>END
    BREAK
```

Common elements:

- `@_INIT` runs when the script is loaded
- `@TRIGGER_NAME` defines a trigger that can be called from other scripts or from the host
- `DEFVAR name value type` creates a variable (`int`, `float`, `string`, `bool`)
- `DEFLIST` creates a list
- `[[varname]]` interpolates a variable's value
- Commands such as `ADD`, `SUB`, `JUMP`, `JUMPEQ`, `CALL`, `RENDER`, `EDIT`, `WAITFRAME`, etc.
- `$TRIGGER args` is shorthand for calling another trigger
- Labels (`>LABEL`) and jumps for control flow
- Comments start with `#`

Variables that start with `_` are local to the current trigger. Everything else is shared.

The included examples (especially the JRPG and Sokoban folders) show how these pieces are used for maps, dialogue, combat, menus, and entity behavior. The standard library under `stdlib/core/` contains small helpers for math and vectors.

## Embedding

YesodScript is a C# library (`YesodScript.Engine`). The Raylib runtime (`YesodScript.Runtime.Raylib`) provides a ready-made host that handles the window, assets, input, and rendering commands.

Typical flow:

1. Create a `GameVM` (or use the helpers in `Bootstrap`)
2. Load your `.ysl` scripts into the VM
3. Call triggers when events happen (`@_INIT`, input, collisions, etc.)
4. Call the VM's tick method every frame so waiting commands and tweens advance

The Raylib example project is the clearest reference for how this is wired together. The engine targets `netstandard2.1` and `net8.0`.

## Project layout

- `YesodScript.Engine` — core language and virtual machine
- `YesodScript.Runtime.Raylib` — Raylib host (desktop)
- `YesodScript.Runtime.Raylib.Web` — web host (work in progress)
- `YesodScript.Examples.Raylib` — playable examples (Pong, Sokoban, JRPG)
- `stdlib/core` — small standard library
- `yesodscript-vscode` — syntax highlighting

## License

MIT

## Contributing

The repository is actively developed. Issues and pull requests are welcome if you find something that is broken or unclear. The examples are the best place to start when exploring how the language is meant to be used.
