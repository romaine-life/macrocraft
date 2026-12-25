# How the code is laid out

- `sim/`: the battle, with no Godot in it. `World.cs` (step, weapons, movement), `Brain.cs` (orders, then package rules), `Package.cs` (rule pieces and their wording), `Packages.cs` (packages that ship), `Scenario.cs` and `Campaign.cs` (fights), `Recording.cs` (frames for live view and replay), `Tuning.cs` (every number, and the slider list).
- `game/`: Godot front end, all built in code. `BattleScreen.cs` (input and clock), `BattleView.cs` (3D), `Hud.cs`, `Ui.cs` (theme), `Sfx.cs`, `Models.cs`, `Profile.cs` (save), `AutoPlay.cs` (scripted play).
- `tests/`: `dotnet test`. `tools/balance`: simulated players and package search. `tools/playtest.sh`: plays the real game from a script.

`play.sh` starts the game.
