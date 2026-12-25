# Units

What each one is for, the question it asks of the player, and what beats it. Numbers live in `sim/Tuning.cs` and `sim/Abilities.cs`; every one is in the F10 panel.

| Unit | Cost | The question it asks | Beats | Beaten by |
|---|---|---|---|---|
| Rifle | 50 | Can you keep moving between shots? It reloads slowly until it moves. | Brawlers, when it backs away | Runners when it backs away, lobbers when it bunches up |
| Brawler | 75 | Can you hit one target from several sides? | Anything it can surround | Rifles that keep their distance, kegs |
| Lobber | 125 | Will they dodge or hold? Aim straight or ahead. | Crowds, slow units | Anything fast that gets close, hooks |
| Runner | 40 | Who is running away? Brutal against anything that flees. | Units backing off | Units that stand and shoot, kegs |
| Shieldbearer | 100 | Which way is it facing? Its front stops shots, blows and hooks. | Rifles, harpooners, kegs | Being hit from the sides, shells |
| Decoy | 60 | Is your rule looking, or are you? Rules take it for a badly hurt lobber. | Packages that aim at the weakest or most dangerous | Eyes |
| **Keg** | 45 | Where will it go off? It blows up on touch or when shot, and hurts both sides. F sends one to the mouse, to go off there. | Crowds of brawlers or runners, rifles standing still | Rifles that shoot it early and keep apart, one shieldbearer out in front |
| **Harpooner** | 90 | Is the line clear, and will they still be there? Throws a hook (F, at the mouse) that drags the first enemy it hits. | Lobbers, rifles that back away in a straight line | Stepping aside, shieldbearers in front |
| **Medic** | 75 | Who gets helped? The beam is weak at first and grows the longer it stays on one friend. Told by hand (F), it can warm up on somebody who is not hurt yet. Its bandages run out. | Slow, steady damage on tough units: brawlers against a shield line | Going for the medics first, shells, many shots on one unit, and a long fight |
| **Jammer** | 100 | Can you fight without your packages? Its wide field (F) switches off every package inside it, on both sides. It falls to a few shots. | Any army that relies on its packages, above all rifles that back away | One click on it. Brawlers and others that fight well enough without a package |

## The four with abilities

- **F** uses the ability of the units selected, aimed at the mouse. One press throws one hook or sends one keg, from whoever is nearest the mouse and ready.
- **A sent keg** goes off at the first enemy it touches, or where you pointed. If nobody is near when it gets there, it waits until somebody is, so kegs can guard a gap. Point at an enemy and it goes after them; point at the keg itself and it goes off at once. Any other order calls it back.
- **You send it, its package lands it.** Within 6 of where you pointed the keg's package takes over, if it has one: whom to pick in the crowd, how far apart, when to light the fuse. How many, when and where stay yours. Keep the rest of the kegs on Hold (H) or Manual, or they will all go by themselves.
- **A throw can be called off** with any other order while the harpooner is still aiming. A package told to step out of a hook's path will already have jumped. This is the cheapest way to make an enemy package waste its time.
- **A jammer's own package keeps working.** Everything else in the circle falls back to what it does by itself: shoot whatever is close. Brawlers and shieldbearers hardly notice. Rifles that kite notice a lot.
- **A medic that is chased runs behind its squad**, so the chaser is hit on the way. Running straight away instead let one brawler lead two medics around until time ran out.
- **Medics follow the friend nearest the mouse** when you press F, until told otherwise, and warm their beam on that friend even before anybody is hurt. A package only ever helps somebody who is already hurt, so it always starts cold. That head start is what a person adds: you can see who the enemy is about to hit.
- **A medic's bandages run out** after 400 health, and come back at 2 a second while it isn't mending. Without that, two medics kept the last brawler up against three others until the clock ran out. The thin pale bar under its own health shows what is left.
- **When your squad is jammed**, its card and the rule panel say so in violet. Click the jammer: jammed units still obey orders, and it has only 55 health.
- **Kegs hurt their own side**, so shooting one in the middle of its friends is worth more than shooting it on its way to you. The rule "2 or more enemies are within 2 of my target" finds that moment.

## A captain of your own

A squad of yours can have a captain too: `Captain = Flag.Own` on the squad, or "Horn" in the lab's matchup page. **F blows his horn.** His men charge for 3 seconds (twice as fast, half as much damage taken, quicker blows), then they are worn out for 3, like the enemy's. The next blast is 20 seconds away, and the horn dies with him.

- **It is a bet.** Too early, and they are worn out when the fight begins. On the wrong crowd, and there is none left for the right one. A person knows who is still to come; a rule sees only who is close.
- **What rules get** is the action "blow the horn", with the usual conditions. `Packages.SoundTheCharge` blows it at the first enemy within 3. Whoever names a kind of unit in that rule gets close to a good hand. The drill "Save the horn for the rifles" is about that, and the harder fight "Save your breath" can be won either way.
- **What beats it**: shieldbearers in front of whoever you want to reach, and rifles that keep backing off as one line.

| 9 brawlers and their captain against | Never blown | Sound the charge | By hand |
|---|---|---|---|
| 6 runners, then 9 rifles 4 seconds later * | 0% | 0 to 5% | 87 to 92% |
| 9 rifles in one crowd * | 0% | 100% | the same |
| 13 rifles, Kite * | 0% | 0% | 0% |
| 2 shieldbearers in front of 9 rifles * | 0% | 0% | 0% |

## Enemy packages for them

`Packages.ShortFuse` (kegs at the nearest thing: feed it a shieldbearer), `Fisher` (throws straight at the weakest: keep walking sideways), `FieldMedic` (always turns to whoever is worst off: spread your damage to keep its beam weak), `Smother` (field up as soon as two of you are near, then keeps about 5 away from you: click it), `MedicsFirst` (brawlers or runners that go past everyone to reach your medics: put somebody in the way). `Packages.Usual(kind, enemy)` gives a sensible package for any kind.

## Hands against packages

Each of the four should reward a person who looks, and still be worth having for a player who is busy elsewhere. "By hand" is a short script that looks four times a second, reacts a quarter of a second late and aims a little off, so it is steadier than a person but not faster. `tests/HandTests.cs` holds the rows marked with a star.

| Fight | Ability never used | Its package | By hand |
|---|---|---|---|
| 4 harpooners v 4 lobbers * | 0% | 45% | 100% |
| 4 harpooners v 3 lobbers and 2 decoys * | 45% | 8% | 100% |
| 4 harpooners v 7 rifles, Kite | 0% | 58% | 79% |
| 4 harpooners v 5 rifles and 1 shieldbearer | 0% | 0% | 45% |
| 4 harpooners v 6 rifles, Loose order (steps aside; see "Better together") | 0% | 0% | 0% |
| 6 brawlers and 2 medics v 8 brawlers * | 25% | 41 to 50% | 83% |
| 4 shieldbearers and 2 medics v 10 brawlers * | 8% | 75% | 83% |
| 9 kegs and 6 rifles v three waves of 8 runners * | 0% | 0% (spends them all on the first wave) | 70% (two at a time, the rest on Hold), 58% every 0.8 s |
| 9 kegs and 6 rifles v three waves of 5 brawlers | 0% | 8% | 83% (three at a time), 66% two at a time |
| 10 kegs v 6 brawlers in one crowd | 0% | 92% | 100% (F twice a second, the rest on Hold) |
| 12 kegs v 8 brawlers in one crowd | 0% | not measured again | 95% (the same) |

The enemy's jammer is the same question from the other side. 10 rifles left on Kite always beat 6 brawlers or 3 shieldbearers (24 of 24). Add one jammer with Smother and, left to it, they win 4 of 24 against the brawlers and none against the shieldbearers. With one click on the jammer once the squad is jammed they win 22 and 24. (Tests hold these too.)

The simulated player that checks the campaign, which is limited to a person's speed and aim, agrees. 40 games each, with casual, good and expert hands:

| Fight | Ability never used, jammer never clicked | Used, or clicked |
|---|---|---|
| 4 harpooners v 3 lobbers | 15 / 2 / 0% | 62 / 60 / 30% |
| 4 harpooners v 7 rifles, Kite | 0 / 0 / 0% | 30 / 60 / 90% |
| 4 shieldbearers and 2 medics v 8 brawlers | 0 / 2 / 2% | 85 / 92 / 87% |
| 6 brawlers and 2 medics v 8 brawlers | 0 / 0 / 0% | 25 / 20 / 15% |
| 9 kegs and 6 rifles v 8 brawlers in one crowd | 97 / 100 / 100% (Roll in) | 25 / 97 / 100% (one at a time) |
| 10 rifles left on Kite v 6 brawlers and a jammer | 22 / 17 / 20% | 95 / 90 / 90% |
| 10 rifles left on Kite v 3 shieldbearers and a jammer | 0 / 0 / 0% | 100 / 97 / 100% |
| 10 rifles played wholly by hand v 6 brawlers and a jammer | 100 / 100 / 100% | the same: hands cannot be jammed |

Two of these say something about the simulated player, not about the units. Its expert is worse with hooks against lobbers than its casual hand, because it steps out of so many shells that it seldom gets to throw. And a casual hand that sends kegs one by one does worse than leaving them all to Roll in when there is only one crowd.

## Captains

One man in a squad can carry a flag. It says what he waits for, and a rule can never read it.

- **Hound: charges when you give ground.** Kite and anything else that backs off between shots. Answer it with Hold the line.
- **Ram: charges when you stand your ground.** Hold the line, or no package at all. Answer it with Kite.
- **He watches everybody within 7 of him for 1.4 seconds.** If 40% of them or more are moving away, that is giving ground; less than 25% is standing. In between he can't tell, and waits.
- **Then the horn goes up for 1.2 seconds.** Change your stance within about 0.8 seconds and he lowers it again. After that they come: twice as fast, striking harder, taking half the damage, for three seconds. Then they are worn out for three seconds, slow and weak, and that is when to hit them. The horn rests for 9 seconds.
- **He will blow for a single man.** Send one unit to do what the flag waits for, keep the rest out of his sight, and strike while they are worn out.

What each stance is worth, for 11 rifles against brawlers, 24 slightly different starts each (`Balance.dll captains`, after squads began to move like an army):

| | 6 brawlers | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|
| **Hound**, Hold the line | 100% | 100% | 96% | 63% | 4% |
| Hound, Kite | 100% | 79% | 38% | 17% | 0% |
| Hound, best package a search found | | | | | 13% |
| Hound, one bait and a strike | | | 100% | 100% | 100% |
| **Ram**, Kite | 100% | 100% | 100% | 100% | 96% |
| Ram, Hold the line | 96% | 17% | 0% | 0% | 0% |

The other kinds of enemy, the right stance first and the wrong one after it, again for 11 rifles:

| | Hound: Hold the line / Kite at 5.75 | Ram: Kite at 5.75 / Hold the line |
|---|---|---|
| 12 runners | 100% / 0% | 96% / 46% |
| 5 shieldbearers | 79% / 0% | 83% / 0% |
| 10 rifles | 100% / 0% | 100% / 100% |

Against rifles the plain Kite counts as standing, because it never leaves their range: under a ram it wins none. 10 of them are too few for the flag to decide.

At 8 brawlers the wrong stance loses 42 to 60% of the army to the first charge. Pressing the key for the other package 0.4 to 0.8 seconds after the horn goes up still wins 96 to 100% of the fights; after 1.5 seconds it wins 8 to 13%. For a fight in which reading the flag decides, take 8 brawlers for 11 rifles; for one that asks for a bait, a hound and 10.

## What each needs from a fight to shine

- **Harpooner**: soft, valuable targets worth pulling out (lobbers, rifles that back away), with something in front that fools the package: decoys, a shieldbearer. About 4 harpooners against 4 lobbers or 7 rifles. Against rifles that step aside, give the player a jammer as well.
- **Enemy jammer**: a player squad that lives on its package (10 rifles with Kite) against 6 brawlers or 3 shieldbearers, with the jammer 4 to 5 behind them. With 5 brawlers it is too easy, with 7 even the click is not enough. Never with runners: they are gone before the field matters.
- **Medic**: an even brawl or a tough front line, long enough for the beam to warm up, and enemies that go for the medics first. Behind rifles it adds next to nothing.
- **Keg**: enemies that come in several groups with a pause between, and a few rifles alongside to finish what is left. A gap helps: in the draft Save some, three kegs sent into the gap for each pack win 24 of 24, and all nine sent there at the start win none, because the first blast sets off the rest. Against one crowd, feeding them in two a second beats letting them all go at once.

## Better together

**A jammer makes units that step aside catchable.** Stepping out of a hook's path is a rule, and rules don't run inside the field. Against 7 rifles with Loose order (350), 4 harpooners (360) never win, by package or by hand. 3 harpooners and a jammer (370) win 95% with Hook and haul and Blackout, and 100% with the hooks thrown by hand. Two hooks thrown side by side catch more than one does (about 1 in 4 instead of 1 in 50), but that alone does not win the fight.

**Harpooners and kegs need room between them.** A brawler hauled into your own kegs sets them off in the middle of your squad.

## What was measured

Equal cost, open ground, everyone attacking with the packages named, 60 fights that start a little differently each time. Measured again after squads learned to move like an army. `tests/AbilityTests.cs` holds the rows marked with a star; run the others again after changing any of the units.

| Side A | Side B | A wins |
|---|---|---|
| 10 kegs, Roll in * | 6 brawlers, Chaser | 87% |
| 10 kegs, Roll in * | 11 runners, Chaser | 100% |
| 10 kegs, Roll in * | 9 rifles, Loose order | 0% |
| 9 kegs, Roll in * | 4 shieldbearers, Chaser | 10% |
| 4 harpooners, Hook and haul * | 3 lobbers, Gunner | 70% |
| 4 harpooners, Hook and haul * | 7 rifles, Kite | 78% |
| 4 harpooners, Hook and haul | 5 brawlers, Chaser | 88% |
| 4 harpooners, Hook and haul * | 7 rifles, Loose order (steps out of the way) | 0% |
| 4 harpooners, Hook and haul * | 4 shieldbearers, Chaser | 0% |
| 4 shieldbearers and 1 jammer, Blackout * | 11 rifles, Kite | 100% |
| 5 shieldbearers, no jammer * | 11 rifles, Kite | 13% |
| 4 shieldbearers and 1 jammer, Blackout | 7 brawlers, Chaser | 17% |
| 6 brawlers and 1 jammer, Blackout | 11 rifles, Kite | 5% (one rifle fewer and the jammer decides it, see above) |
| 6 brawlers and 1 jammer, Blackout | 7 brawlers, Encircle | 0% |

Medics are measured by how many enemies the same money can beat at least half the time, each time with 4 shieldbearers in front:

| 4 shieldbearers and | Brawlers, Chaser | Brawlers, Encircle | Rifles, Kite | Rifles, Press | Runners | Lobbers |
|---|---|---|---|---|---|---|
| 2 medics (150), Patch up | 11 | 7 | 12 | 9 | 24 | 3 |
| 2 brawlers (150) | 8 | 7 | 10 | 9 | 23 | 5 |
| 3 rifles (150) | 9 | 7 | 14 | 9 | 23 | 5 |

So medics are worth their money against brawlers that walk straight in, about even against most others, and a poor buy against lobbers.
