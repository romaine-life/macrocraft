# Decisions

Design and technical calls, newest last, each with its reason. Overrule any of them.

1. **Godot 4.7 with C#.** The lab has to run a hundred fights quickly and the package search thousands; C# is fast enough and GDScript is not. No editor work is ever needed.
2. **The battle simulation is a separate library (`sim/`) with no Godot in it.** The game, lab, tests and package search all run the same rules.
3. **The simulation is deterministic.** Same fight, same orders, same result, so replays and "jump to where it went wrong" are exact.
4. **A package has three parts: Attack, Left alone, Reflexes.** Reflexes are the only part that can interrupt a move, and are off by default, so movement belongs to the player.
5. **Fights are fixed.** Retrying with what you learned is the point (Nelson, 2026-12-24).
6. **Enemies run the same kind of packages as the player.** Reading and fooling an enemy script is a skill.
7. **Reflexes run before everything, whatever the order.** They are the only part that can interrupt a move or a shot being aimed.
8. **An action that cannot do anything falls through to the next rule.** "Back away until 5 apart" is skipped once you are 5 apart, so short rule lists read naturally.
9. **Rifles reload slowly until they move.** That one number makes the starter unit bad when it stands still and good when it is microed.
10. **Shells hide their landing point until the last 0.4 seconds.** The defender must bet on dodging or holding, and the shooter on aiming straight or ahead. Both sides' recent habits can be used in rules.
11. **War-table look.** Units are miniatures on team-coloured bases: easy to read in a crowd, and achievable without an artist.
12. **Live view and replay draw from the same recorded frames**, so a replay cannot disagree with what happened.
13. **Runners are feeble face to face and brutal against anything fleeing, and they swing without slowing.** Without this, backing away while reloading was free and Kite was the answer to everything.
14. **Shields stop melee from the front too.** This is what makes surrounding worth the trouble.
15. **Every fight has a worked answer in the tests, not in the game.** It proves the fight can be won without giving it away.
16. **Production uses standing orders, one sentence each:** "Train a rifle whenever we have 100 minerals, until we have 12." Same idea as packages, applied to the base.
17. **New units inherit the package of the barracks that made them**, so reinforcements can fight on arrival while you look elsewhere.
18. **Each worker keeps to its own mineral patch, and workers pass through one another.** The base should cost attention through decisions, not traffic.
19. **Fights are tuned against a simulated player, not by feel.** In fights 1 to 4, a well-practised player must win under 35% by hand and over 65% with the package.
20. **"False face" can be mastered by hand.** Decoys fool rules, not eyes, so hands are meant to do well there; most players still need a package to hold both roads.
21. **The lab gives one order at the start and none after.** Whatever happens next is the package's doing, so a result says something about the package and not about the player's hands.
22. **The lab re-tests 100 varied starts after every change, on its own.** A hundred fights take well under a second, so the score can follow a slider while it is being dragged.
23. **Each drill proves itself in the tests:** its starting package must fail and its answer must pass at least 80 of 100 varied runs. Tuning changes that break a drill are caught.
24. **Editing a package that comes with the game makes a copy named "My ..."** and puts it wherever the original was in use. The originals stay as a reference and for the campaign's lessons.
25. **Rules read as sentences whose words are the controls.** One form for reading and writing, in the editor, the inspector and the lab.
26. **A fight "turned" at the last moment the losing side was still nearly as strong as it ever was.** The steepest drop, used before, was usually the final rout, too late to learn from.
27. **Each miniature is one painted mesh, and all flashes, tracers, rings and debris are two draws.** Big fights stay smooth, and a new effect costs no new objects.
28. **The ground is dark and dull; only units, orders and danger are bright.** Units must be the first thing the eye finds.
29. **Enemy shells show a filled red circle that closes in; your own show a thin blue ring.** One means move, the other only informs.
30. **The sides differ in shape and trim as well as colour** (spiked helmets, horns, dark trim for the enemy), so colour is not the only cue.
31. **The decoy copies the lobber's outline and gives itself away in its materials:** wooden wheels, a plugged barrel, a straw gunner. It fools a glance but not a look.
32. **A rifle dips while it reloads and comes up when ready.** The reload is the thing players are micromanaging, so it is on the unit instead of in a bar.
33. **Swapping a package pulses a gold ring under each unit that changed.** The hotkey is confirmed where the player is already looking.
34. **Buttons sound on the press, not the release, and visibly drop.** The thud has to land with the finger.
35. **Sounds are generated in code with no Godot in it, and `tools/sfxcheck` measures them.** Levels, clipping and clicks can be checked without ears; taste cannot.
36. **A lab "version" is the whole setup, not one package.** Changing a second squad must not quietly change what the first is compared with. Renaming is not a version, because it changes nothing in the fight.
37. **Fights on the same walls share their worked-out paths.** Paths depend only on the walls, and without sharing, 100 runs of "Three fronts" took over six seconds instead of about one. A test checks that sharing never changes a result.
38. **New units sit after the buildings in the enum, so nothing compares kinds by order.** Use `IsSoldier()` and `IsBuilding()`; a test looks for `<` and `>`.
39. **The four new units are a keg, a harpooner, a medic and a jammer.** Each asks something no other unit does: where a blast lands, whether a line is clear, whom to help, and whether you can fight without packages.
40. **A jammer switches off packages on both sides.** A field that hurt only the enemy would just be strong. This way it is worth most to whoever is better with their hands, or whose units do not need rules.
41. **A hook shows its whole path while it is being aimed, and any order calls it off.** The path gives a defender (or a rule) time to step aside, and calling it off turns that same reflex against them.
42. **The ability key acts at once, at the mouse.** No second click: the timing is the hard part, not the clicking. It is F, so "look at the selection" moved, and is now on L.
43. **A side left with only medics, jammers or decoys has lost.** They cannot win, and hunting down a fleeing medic is no fun.
44. **Units wear dark metal and leather; team colour is kept for shoulders, crests, bases and lights.** All-over team paint read as toys, and in a crowd each side became one blob of colour.
45. **Every miniature has a thin dark outline, pale when selected.** In a 60-unit melee, kinds and selection could not be told apart by colour alone. A bright green line was tried first and washed out the blue of the player's own side. A health ring on the base was tried and dropped: bodies hide it in a crowd, and the bars stay readable.
46. **"Why?" replays the fight up to that moment and asks the unit again.** Fights are exact, so nothing extra has to be recorded, and the answer comes from the same code that made the choice. A test compares every explanation with what the unit really did.
47. **"What if" changes only your packages, and only from the chosen moment on.** Everything before it is what really happened, so any difference between the two views comes from the change.
48. **Screens are dark gunmetal with hairline edges, and amber is the only accent.** Wooden keys and brown panels looked like a toy; one accent means amber always says "on" or "look here".
49. **The heavy thud is kept for swapping packages; ordinary buttons only tick.** A thud on every click wears out, and the package swap is the moment that deserves it.
50. **The simulated player practises for hundreds of attempts, then is scored on attempts it has not seen.** Fights are fixed and retrying is instant, so a first-try player would make every fight look hard. Fresh attempts stop a lucky plan from flattering it.
51. **Whatever a person can do easily, the simulated player must be able to do too, starting with a plain attack-move.** A bug once made it run from every touch, which hid that hands could win. When it scores below attack-move, suspect the player before believing the fight is hard.
52. **Balance results show the fixed fight and its varied runs side by side.** Fights are touchy enough that a poor package can win the fixed one by luck: Press once won Dodge or hold, but only 8% of its varied runs.
53. **Every hunt for one package that beats everything starts from the strongest ones ever found.** Otherwise a change that reopens an old hole could pass because that night's search missed it.
54. **Trying every value of a number plays the same starts for each value, and only names a winner when luck can't explain it.** The verdict compares values start by start and says "about equally well" for all the ones it can't tell apart. A graph that always crowned one number would teach players to trust noise.
55. **When choosing a rule piece, only those that can matter to the unit at hand are shown, with the rest behind one button.** Each new kind of unit adds pieces, and a rifle's list should not grow because medics exist. The packages screen, where no unit is known, shows them all.
56. **In a rule, what it does is set heavier than when it applies, and neither is amber.** Amber is left for the rules in use right now, so a glance at the list shows what the unit is doing.
57. **Fog of war is worked out from recorded frames by the units' own rule, and a test compares the two.** Drawing it by a rule of its own would sooner or later show something the units cannot see, or hide something they can. Remembering the first tick each patch of ground was seen also makes it right when a replay is scrubbed backwards.
58. **Whatever happens in unseen ground makes no sound, light or shaking.** Otherwise the ears would give away what the eyes may not see. A shot or shell shows only once it comes into view.
59. **A shared package is one line: its name, then a short code with a check on the end.** The name lets people see what they were sent, and the check means a cut-off or mistyped line is refused in plain words instead of giving a subtly different package. Rule pieces are stored by their place in the lists, so those lists may only grow at the end; a test holds an old line to its meaning.
60. **In a mixed selection the ability key works for one kind at a time, and kegs come last.** Tab picks another kind. With every kind acting at once, choosing the whole army and throwing a hook also blew up your own kegs.
61. **A medic's beam pays off through staying, not through being strong at once.** Warming it up to 28 instead of 22 made the package that stays with one friend clearly better than spending the money on more rifles, and left the package that keeps switching as poor as before.
62. **A chased medic runs behind its squad, not away from the enemy.** Running away let one brawler lead two medics around until time ran out. Now the squad hits the chaser, and enough attackers going for the medics first is a real answer to them.
63. **A drill can give some of your squads a package of their own.** A medic or a jammer means nothing without somebody to help, so only the squad being taught starts with the weak package.
64. **"Open in lab" plays the very fight that was just played: the same orders at the same moments.** Without a change it ends on the same tick with the same units left, and a test holds it to that. A stand-in player gave a different fight, so what it showed was not why you lost. Every package a squad used, also one it was switched to halfway, can be changed by itself.
65. **When the lab gives the orders itself, each squad attacks the enemy nearest to it, and again when it has stood about for a second.** One order for the whole army sent squads off their own road and around walls, which made fights on two or three roads last several times too long.
66. **Most later fights have a goal that no rule can see: a ring that moves, a porter to walk home, thieves to catch, a clock.** When every fight asks for a better trade, one good package answers them all; no package knows where the ring is.
67. **A ring counts while half of your living units stand in it, whoever else is there.** Counting heads against the enemy would let one parked unit hold it while the rest back away outside.
68. **A ring fight ends the moment it is won or can no longer be won, and shows the seconds you have to spare.** One number that runs only while you are outside is easier to feel than two clocks.
69. **What a later fight is about must decide it, not the number of units.** Unit numbers change; where to stand and whom to go for do not. `tools/balance -- challenges` proves every fight again in seconds.
70. **A squad sent to one point always settles.** A tight squad could ring the point so that nobody ever stood on it, and then the order never ended and its Left alone rules never began. Whoever is nearly there and comes no closer for a second and a half has arrived.
71. **Music follows how hard a fight is, not how loud.** Drums and brass come in when the player is outnumbered or losing units quickly, so a walkover stays calm and the music says something true.
72. **All music is in D minor, written by code at start-up.** The menu, the battle and the end phrases share one tune, so one can fade into another; nothing has to be stored or licensed.
73. **The game's own code is always built at full speed, like the simulation.** Music was ready after 5 seconds instead of 18 on a busy PC, and nobody steps through it in a debugger.
74. **Pictures of units are photographs of the miniatures, taken once by the game.** They can never go out of date when a model changes, and every screen shows the same picture.
75. **The battle display is laid out as in StarCraft 2:** small map bottom left, selection in the middle with squads above it, packages and orders bottom right. Players of this kind of game already know where to look.
76. **Tap a package key to switch, hold it to borrow.** Some moments want a lasting change and some want ten shots of full control, and one key can do both. Squad numbers work the same way: hold 2, press W, let go, and the old selection is back.
77. **An order brings the battle's next step forward instead of waiting for it.** The battle runs 30 steps a second, so orders used to wait up to 33 ms before anything happened. The clock pays the time back afterwards, so the fight does not run faster for it.
78. **Orders given on pause are carried out at once,** so a plan can be seen before the clock runs again.
79. **Each package key has its own colour, on the key, the squad's tab and under the units.** One look says who runs what, on screen or off. Amber, blue and orange are left out because they mean "look here", ours and theirs.
80. **P pauses and D patrols.** StarCraft has patrol on P, but stopping to think matters more here than patrolling does.
81. **A win after taking over from a replay does not count.** Otherwise the easy way past a hard fight would be to lose it once and take over near the end.
82. **The result only says what was measured in the recording.** When nothing stands out it says when the fight turned and stops there. A made-up reason teaches the wrong lesson.
83. **Any key or tile that is pressed lights up for a moment, even if nothing came of it.** A press that seems to vanish is what makes controls feel broken.
84. **Tips have one fixed place, above their panel, and a package's tip lists all its rules.** Next to the mouse they covered the keys they were describing.
85. **Reading a rule draws its distance on the ground, beside the unit's own reach.** "4.5 apart" means nothing until it can be seen.
86. **Labels over units are one or two words, shared by neighbours doing the same thing.** Whole rules piled up over the very moment the player wanted to see; the rule panel has the full sentence.
87. **The battle may leave work out to go faster, but may never come to a different answer.** Fights are exact, and solved fights, replays and the lab all rest on that. So distances are measured eight at a time only to skip whoever is certainly too far; every close call still goes through the ordinary rule, in the same order and with the same sums. `tools/samefight/check.sh` holds each such change to it, comparing everything at every tick, bit for bit. Its results are not kept in the repository, because balance changes would make them out of date the same day.
88. **Every table keeps its ground darker and duller than the units on it.** Snow is painted as snow in shade and the desert as pale sand, so flashes still show; at dusk only the light is warm, because warm ground turned the colour of the enemy.
89. **Every rule piece has a test that its sentence is true.** Seven of them did something else than they said, such as "back away until 12" stopping at 9. A player who tunes a rule in the lab has to be able to trust its words.
90. **Fairness is tested by playing each start eight ways round, with colours, sides and listing order swapped.** Comparing separate random fights hid that harpooners listed last won 61% of their duels. The player's units are listed first.
91. **A saved package this version cannot read stays in the save, and the rest load.** One rule from another version must not cost the player their work, or stop the game from starting.
92. **A drill is solved only against its own enemy.** The enemy's package can still be changed in the lab to try things out, but beating an easier one teaches nothing.
93. **Every miniature has a thin dark outline, green when selected.** In a 60-unit melee, kinds and selection could not be told apart by colour alone. A health ring on the base was tried and dropped: bodies hide it in a crowd, and the bars stay readable.
94. **Shift and a package key waits its turn like any other order.** "Fall back there, then Kite" is one thought, and having to remember the second half in the middle of a fight is work the game can do. It costs nothing to learn: Shift already means "after that".
95. **A squad flows past a waypoint instead of each unit touching it.** Six rifles used to queue up for one spot, which made planned routes useless near an enemy. The last point is still exact.
96. **Rings, routes, hook lanes and jammer fields are painted on the table, under the units, never glowing over them.** The mark says where; the units inside it are what the player has to read. Goals also show through fog, because the player was told about them.
97. **Screens that offer a fight show who is in it as pictures.** A fight is recognised by its units faster than by its title.
98. **The jammer's field is wide and the jammer is fragile.** With a small field, rifles that back away simply walked out of it, so it never mattered. At 10 across to each side they stay inside, their package stays off, and one click on the jammer (55 health) ends it. The same fight goes from mostly lost to nearly always won with that click, which is the moment to take the wheel. It holds from 50 to 60 health and from 9.5 to 10.5 of reach.
99. **A medic told by hand warms its beam before anybody is hurt; a package never does.** A person sees who the enemy is about to hit. A rule only sees who is hurt already. That gives the player something to add without making the package useless.
100. **Every ability must be better in a good hand than in its package, and better in its package than unused, and tests hold both.** Otherwise it is either busywork or a button nobody needs.
101. **The ability key acts at once, at the mouse.** No second click: the timing is the hard part, not the clicking. It is F, so "look at the selection" moved to B.
102. **Every panel stops the whole game in the same way, and opening one lets go of every held key.** The Escape menu used to set only the player's own pause, so keys and clicks still reached the fight behind it. And a key let go under a panel is never noticed, so a borrowed package stayed on for good.
103. **Going to another window opens the Paused menu.** Nobody should lose a fight while reading a message, and the click that brings them back must not be an order.
104. **A retry starts at once, with the advice beside the fight.** It stays as long as it takes to read, and comes back whenever the fight is paused. The briefing is for the first try. Showing it every time cost four key presses to get back to where the player already was, and that is what makes losing feel like a punishment.
105. **Each squad starts a retry with the package it had when it first met the enemy.** That is the choice the player went in with. A switch made halfway answered something that has not happened yet the next time. It is found by name, and otherwise by its key, so an edited copy takes the place of the original.
106. **The first package of all is still given by hand.** Nothing special is needed for it: a squad that fought on Manual starts on Manual. The key lights up until it is pressed, because that press is where a player learns what a package is.
107. **A retry repeats the advice exactly as the result card gave it, and says nothing if the card had none.** Two different pieces of advice about the same loss are worse than one.
108. **Once a fight is over, Enter goes on and the retry key goes again.** After a win Enter is the next fight, after a loss it is another try. Before, Enter after a win threw the player back into a fight they had just beaten.
109. **The balance of strength counts waves that are still coming, striped, and names only what the player may know.** At 0:11 of the fourth fight the bar was all blue with two waves to go. A wave is named if the briefing told of it or the player has met it in an earlier try. One they know nothing about counts as an average one, so the bar never says won too early and never gives a surprise away.
