# Macrocraft

A real-time strategy game for PC that asks for more hands than you have. You write *packages*, short lists of rules that your squads fight by while you look somewhere else. No package is right for long, so you swap them by hotkey in the middle of a fight.

## Start it

You need the .NET build of [Godot 4.7](https://godotengine.org/), on the path as `godot`, and the .NET 10 SDK. This builds the game and starts it:

```sh
./play.sh
```

## The first ten minutes

1. **Press Enter on the main menu.** The first fight starts with nothing but your hands: right-click to move, A and a click to attack. You will probably lose, and that is how it is meant to begin.
2. **Go again with a package.** After the loss the game gives you Kite, and its key lights up. Press it, then attack. Your rifles now step back between shots by themselves.
3. **Let one squad run without you.** The second fight works the same way. In the third you have two squads and can only watch one, so give a package to the one that can do without you. 1 and 2 pick a squad, and pressing the number twice looks at it.
4. **Go to the Lab.** It opens with the fifth fight. If you can't wait, click it anyway and say so. In the first drill, one number in a rule is wrong. Drag it and watch the hundred squares: each one is a run of the fight. Or press "Show it by hand", and the game writes down what you do as a package.
5. **When you lose, read the card, change one thing and go again.** The enemy will not change, so what you learned stays true.

## Keys that matter

| Key | What it does |
|---|---|
| Right-click | Move, or attack the enemy you click |
| A, then click | Attack, the way the package says |
| 1 to 9 | Pick a squad. Twice to look at it. Ctrl and a number makes one |
| F2 | Pick the whole army |
| Q W E R | Your packages: Q gives ground, W stands, E goes round them, R is what the fight lends you. Tap to switch, hold to borrow |
| T | No package: only your own orders |
| F | Use a unit's ability, at the mouse |
| Space | Look where you are being hit |
| P, F11, Escape | Pause, start over, menu |
| Ctrl and F5 to F8, then F5 to F8 | Save a view, and come back to it |
| F4, F9, F1 | Your packages, the field guide, all the keys |

With a base, click a building and use Z X C V B to make things. Y, U and I start a build plan, and J stops it. Nearly every key can be changed under Settings, and one button there sets them as in StarCraft 2.

## What is in it

The main menu starts with the campaign alone, and the other ways to play open as you go. Any of them can be opened early.

- **Campaign**: twelve fights in three parts. First packages are handed to you, then you write the rules, then the enemy plays tricks on you.
- **Lab**: drills that teach one idea each, and any fight or matchup, a hundred runs at a time.
- **Rival**: a match against somebody with the same army who studies how you fight and changes to beat you.
- **Endless**: one army, round after round. The dead stay dead.
- **Harder fights**: for after the campaign. Each is about something different.
- **Skirmish**: whole games with bases, against three levels of enemy.
- **Your own fights**: draw one on a table and play it with one key. The game says whether it is too easy or too hard, and you can send it to somebody as one line of text. In the lab, and at the end of the harder fights.

The field guide (F9) has a page for every unit and says who beats whom. Every number in the game is a slider under F10.

So far only simulated players and AI agents have played it. How hard it is for a person, and how it sounds, is still a guess.

## Checking a change

The battle is plain C# in `sim/`, with no Godot in it. The game around it is in `game/`.

```sh
tools/quicktest.sh                                                      # before every push: everything that takes seconds
dotnet test tests                                                       # everything, which takes many minutes
tools/playtest.sh "fight overrun; key Space; until; shot /tmp/end.png"  # plays the real game from a script, on an invisible display
dotnet run -c Release --project tools/balance -- campaign 20 overrun    # how often simulated players win a fight
```

[docs/design.md](docs/design.md) says what the game is and what is still open, [docs/architecture.md](docs/architecture.md) what is where in the code, [docs/decisions.md](docs/decisions.md) why things are the way they are (its first page has the twenty decisions to know first), and [docs/glossary.md](docs/glossary.md) what the words mean. [docs/units.md](docs/units.md) and [docs/rival.md](docs/rival.md) go into detail.
