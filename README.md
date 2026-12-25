# macrocraft

An RTS where unit micro can be programmed ahead of the battle.

Most micro is just carrying out known attack patterns, like retreating while the weapon reloads, turning to fire, then retreating again. macrocraft packages those patterns so units can use their full ability without hand execution, and lets players customize or write their own patterns before battle. If you want to prepare, nothing requires execution. You still have to react to your opponent.

See [docs/design.md](docs/design.md) for the design and [docs/glossary.md](docs/glossary.md) for terms.

## Running

You need the .NET build of [Godot 4.7](https://godotengine.org/), on the path as `godot`, and the .NET 10 SDK. This builds the game and starts it:

```sh
./play.sh
```

## Checking a change

The battle itself is plain C# in `sim/`, with no Godot in it. The game around it is in `game/`. [docs/architecture.md](docs/architecture.md) says what is where.

```sh
dotnet test tests                                                       # the rules of the battle
tools/playtest.sh "fight overrun; key Space; until; shot /tmp/end.png"  # plays the real game from a script, on an invisible display
dotnet run -c Release --project tools/balance -- campaign 20 overrun    # how often simulated players win a fight
```
