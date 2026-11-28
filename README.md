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

The Raylib runtime uses a local project reference to my [Tween repository](https://github.com/johnmichaeljimenez/Tween) and the examples depend on it through the runtime. Clone Tween alongside YesodScript so the folders are arranged like this:

```text
<parent directory>/
  YesodScript/
  Tween/
    src/Tween/Tween.csproj
```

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

## Using the NuGet package

To use the engine in your own .NET project, install [YesodScript.Engine](https://www.nuget.org/packages/YesodScript.Engine):

```sh
dotnet add package YesodScript.Engine
```

The package targets .NET Standard 2.1 and .NET 8 and includes the engine's standard library scripts. For example, to load scripts and run their initialization triggers:

```csharp
using System;
using YesodScript.Engine.Core;

var vm = new VirtualMachine();
vm.OnOutput += Console.WriteLine;
vm.CompileDirectory("core");    // Included standard library
vm.CompileDirectory("scripts"); // Your .ysl files
vm.Initialize();

while (vm.IsRunning)
    vm.Tick(1f / 30f);
```

Run this with the copied `core/` folder and your `scripts/` folder in the working directory. In a game, call `Tick` from your game loop with the elapsed time instead. The engine does not provide rendering or input on its own, the Raylib runtime in this repository is one way to add them.

The Raylib runtime is a separate project and is not currently published by this repository's NuGet workflow. The included examples use project references for YesodScript rather than the NuGet package.

## Embedding

YesodScript is a C# library (`YesodScript.Engine`). The Raylib runtime (`YesodScript.Runtime.Raylib`) provides a ready-made host that handles the window, assets, input, and rendering commands.

Typical flow:

1. Create a `GameVM` (or use the helpers in `Bootstrap`)
2. Load your `.ysl` scripts into the VM
3. Call triggers when events happen (`@_INIT`, input, collisions, etc.)
4. Call the VM's tick method every frame so waiting commands and tweens advance

The Raylib example project is the clearest reference for how this is wired together. The engine targets `netstandard2.1` and `net8.0`.

## Adding commands

When a game needs behavior that is not available in scripts, you can add a command in C# by extending `Command`:

```csharp
using YesodScript.Engine.Commands;
using YesodScript.Engine.Core;

public class Greet : Command
{
    [CommandParameter]
    private string name = "world";

    public override void OnEnter()
    {
        VM.OnOutput?.Invoke($"Hello, {name}!");
    }
}
```

Scripts can then use `GREET "player"` or `GREET [[playerName]]`. The class name becomes the command name, and fields marked with `[CommandParameter]` receive arguments in order. Field initializers provide defaults for omitted arguments.

The VM discovers commands in loaded assemblies when it is created, so the assembly containing your command must already be loaded before constructing the VM. Use a public, non-abstract class with a public parameterless constructor, and choose a name that does not collide with another command.

`OnEnter` runs when the command starts. For commands that take time, override `OnTick(float deltaTime)` and return `false` while waiting and `true` when finished. See the [built-in commands](YesodScript.Engine/Commands/) for more examples.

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
