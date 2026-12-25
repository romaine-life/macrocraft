# How the code is laid out

- `sim/`: the battle, with no Godot in it. `World.cs` (step, weapons, movement), `Brain.cs` (orders, then package rules), `Package.cs` (rule pieces and their wording), `Packages.cs` (packages that ship), `MoreRules.cs` (pieces about places, friends, habits and squads, and rules that are kept up for a while), `IdeaPackages.cs` (one package for each of those ideas), `Scenario.cs` and `Campaign.cs` (fights), `Recording.cs` (frames for live view and replay), `Tuning.cs` (every number, and the slider list).
- `game/`: Godot front end, all built in code. `BattleScreen.cs` (input and clock), `BattleView.cs` (3D), `Hud.cs`, `Ui.cs` (theme), `Models.cs` (miniatures, built with `Sculpt.cs`), `Terrain.cs` (ground, ruins, table), `FogView.cs` (draws what `sim/Vision.cs` says is unseen), `Effects.cs` (all flashes and debris), `Synth.cs` and `Sfx.cs` (making and playing sounds), `Profile.cs` (save), `AutoPlay.cs` (scripted play).
- The four units with abilities, in both places: `sim/Kinds.cs` (which kinds are soldiers, which are buildings), `sim/Abilities.cs` (their numbers and what they do), `sim/AbilityPackages.cs` (their packages, both sides), `sim/AbilityDrills.cs` (their lab drills), `sim/BotAbilities.cs` (how the simulated player uses and dodges them), `game/AbilityModels.cs`, `game/AbilityView.cs` (effects and sounds), `game/AbilityInput.cs` (the ability key).
- The fight itself, piece by piece: `BattleInput.cs` (mouse and keys), `Overlay.cs` (what is drawn flat over the table: health, orders, labels, distances, pointers to squads in trouble), `Console.cs` (the bottom of the screen, all on one `Grid`), `TipPanel.cs`, `RulePanel.cs`, `ReplayBar.cs`, `EndPanel.cs` (the result) and `KeysSheet.cs`. The parts that need no Godot are in `sim/` with tests: `ControlGroups.cs` (squad numbers, next kind, tap or hold), `SquadWatch.cs` (is a squad being hit or losing), `KeyMap.cs` (who has which key, and clashes), `Words.cs` (short labels), `Rewind.cs` (playing on from a replay) and `Story.cs` (what decided a fight).
- Between tries: `sim/LastTry.cs` (which package each squad goes in with, read from the recording of the last try), `sim/Waves.cs` (which wave this is, and what the player may know about the next), `game/BriefPanel.cs` (the briefing, or on a retry only the advice), `game/PausePanel.cs` (the menu on Escape). `Profile` keeps the last try, the advice and the waves seen for every fight.
- `tests/`: `dotnet test`. `tools/balance`: simulated players and package search. `tools/playtest.sh`: plays the real game from a script.

- Fights about more than killing: `sim/Objectives.cs` (the rules and the one line on screen), `game/GoalMarks.cs` (marks on the ground and the small map), `sim/BotGoals.cs` (how the simulated player handles them). The fights after the campaign are in `sim/Challenges.cs` and `game/ChallengesScreen.cs`; `dotnet run -c Release --project tools/balance -- challenges` proves them again in seconds.
- Endless: `sim/Endless.cs` (the run that is saved, who may join, the ten kinds of round) and `game/EndlessScreen.cs`. `dotnet run -c Release --project tools/balance -- endless` plays whole runs with nobody steering and says how many rounds each starting army and package beats; `endless trace` shows one run round by round.

**Giving a fight a goal.** Set fields on the `Scenario`; the goal line, the marks, the end card and the simulated player follow by themselves.

| The fight is about | Set |
|---|---|
| Holding a ring, which may move | `Spots` (one place, or several it visits in turn every `SpotEvery` seconds), `SpotSize`, `HoldFor` seconds in all, `TimeLimit`. It counts while `SpotShare` (half) of the units still alive stand in it |
| Walking somebody home | on the squad: `March` (the route) and `Porter = true`; on the fight: `BringHome = 1`. `One` and `Many` name them |
| Catching whoever runs | on enemy squads: `March`; on the fight: `LetPast`, `One`, `Many` |
| Keeping a gate shut | `Gate`, `GateSize`, `LetPast`, and `SurviveFor` for how long. Enemies who reach it are through |
| Burning one thing in time | on an enemy squad: `Target = true`; on the fight: `TimeLimit`, `One` |
| Keeping one thing standing | on the squad: `Protect = true`; on the fight: `SurviveFor` |

`play.sh` starts the game.
- `shaders/`: `mini` (every solid thing), `ground`, `wood`, `fx` (every flat effect, one shape per number).
- What makes the battle fast: `sim/Ways.cs` (ways round walls, shared by all fights on the same ground) and `sim/Positions.cs` (where everyone stands, measured eight at a time, and what a unit measured kept while units decide).
- `tools/samefight`: proves that a change meant to be faster changed nothing else. `tools/samefight/check.sh` plays about 3,000 fights with the old and the new `sim/` and compares everything at every tick, bit for bit. `dotnet run -c Release --project tools/samefight -- time` measures the work people wait for.
- `tools/sfxcheck`: measures each sound and each piece of music (key, chords, whether the tune stands out, loudness, how loops join); `dotnet run --project tools/sfxcheck [folder]` also writes them as .wav files. `-- mix FILE.wav` measures a recording of the whole game, made with the `hear FILE` and `hear` steps of `tools/playtest.sh`.
- Rival: `sim/RivalEyes.cs` (what a spectator could see of a recording), `sim/RivalMind.cs` (copying the player, trying ideas, checking and explaining them), `sim/RivalWords.cs` (the difference between two packages as a sentence), `sim/Rival.cs` (the cast, the match, the rounds), `sim/SideWork.cs` (many small fights on half the PC's threads, at low priority), `game/RivalScreen.cs` (all screens). `dotnet run -c Release --project tools/balance -- rival show` plays whole matches and prints every thought.

**Nobody moves while units decide.** `World.Step` lets every unit decide first (`Brain.cs`) and moves them afterwards, and `Gaps`, `Around`, `CrowdAt` and `SideOf` in `sim/Positions.cs` count on that: between `Deciding(true)` and `Deciding(false)` they measure once and remember. A rule that moved, hurt or added a unit while it decides would make them wrong; do that in a later part of the step. Outside that time they measure afresh, so they can be used anywhere.

**Opening something over a fight.** Call `Main.I.Hold()` when it opens and what that returns when it closes. That stops the clock, the camera, every key and every click behind it, and `BattleScreen` lets go of held keys by itself. `Modal` cards hold the fight without it. Anything that opens over a fight has to do one or the other.

**Fog and who sees what.** `Frame.Seen` says which units the player's side sees; `Vision` says which ground. `BattleView.OnlySeen = true` makes a replay show only what the player's side could see at the time. `BattleView.ShowsAll` tells overlays and picking whether hidden units are on screen. `BattleView.Fog.Map` is a picture of the whole map to draw over a minimap: `DrawTextureRect(view.Fog.Map, rect, false, Colors.Black)`.

**Music.** `Score.cs` writes the pieces note by note at start-up, on a thread of its own; `Music.cs` plays them. It looks at `Main.I.Current` for where the player is and hears about the fight from `BattleView.Play`. `Sfx.Play("win")` and `Sfx.Play("lose")` play the end phrases, or the short sounds when music is off.

**Pictures of units.** `Ui.Portrait(kind, team, size)` is a framed picture to add to any screen; 32 pixels is still readable. `UnitPicture.Of(kind, team)` is the bare texture, for `DrawTextureRect`. Each is made on first use and shared by all screens; it is blank for two or three frames, then fills in by itself. `Ui.Army(kinds and counts, team, size)` is a whole army as a row of them.

**Tables.** `Scenario.Table` picks how the table under a fight is painted and lit: `Meadow` (the default), `Snow`, `Desert` or `Dusk`. It never changes the fight. Each look is one record in `game/TableLook.cs`; `BattleView.Look` is the one in use.

**Marks on the ground.** Anything a player should read off the table (a ring to hold, a route, a clock, a range) goes through `BattleView`, which paints it flat, under the units: `MarkRing(at, radius, colour, fill, width, dashed)`, `MarkClock(at, radius, share, colour, width)` for the part of a ring that is used up, and `MarkPath(from, to, colour, width)`. Ask again every frame; nothing has to be made or thrown away, and any number costs one draw call. Marks show through fog.
