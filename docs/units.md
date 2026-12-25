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
| **Medic** | 75 | Who gets helped? The beam is weak at first and grows the longer it stays on one friend. Told by hand (F), it can warm up on somebody who is not hurt yet. | Slow, steady damage on tough units: brawlers against a shield line | Going for the medics first, shells, many shots on one unit |
| **Jammer** | 100 | Can you fight without your packages? Its wide field (F) switches off every package inside it, on both sides. It falls to a few shots. | Any army that relies on its packages, above all rifles that back away | One click on it. Brawlers and others that fight well enough without a package |

## The four with abilities

- **F** uses the ability of the units selected, aimed at the mouse. One press throws one hook or sends one keg, from whoever is nearest the mouse and ready.
- **A sent keg** goes off at the first enemy it touches, or where you pointed. If nobody is near when it gets there, it waits until somebody is, so kegs can guard a gap. Point at an enemy and it goes after them; point at the keg itself and it goes off at once. Any other order calls it back.
- **You send it, its package lands it.** Within 6 of where you pointed the keg's package takes over, if it has one: whom to pick in the crowd, how far apart, when to light the fuse. How many, when and where stay yours. Keep the rest of the kegs on Hold (H) or Manual, or they will all go by themselves.
- **A throw can be called off** with any other order while the harpooner is still aiming. A package told to step out of a hook's path will already have jumped. This is the cheapest way to make an enemy package waste its time.
- **A jammer's own package keeps working.** Everything else in the circle falls back to what it does by itself: shoot whatever is close. Brawlers and shieldbearers hardly notice. Rifles that kite notice a lot.
- **A medic that is chased runs behind its squad**, so the chaser is hit on the way. Running straight away instead let one brawler lead two medics around until time ran out.
- **Medics follow the friend nearest the mouse** when you press F, until told otherwise, and warm their beam on that friend even before anybody is hurt. A package only ever helps somebody who is already hurt, so it always starts cold. That head start is what a person adds: you can see who the enemy is about to hit.
- **When your squad is jammed**, its card and the rule panel say so in violet. Click the jammer: jammed units still obey orders, and it has only 55 health.
- **Kegs hurt their own side**, so shooting one in the middle of its friends is worth more than shooting it on its way to you. The rule "2 or more enemies are within 2 of my target" finds that moment.

## Enemy packages for them

`Packages.ShortFuse` (kegs at the nearest thing: feed it a shieldbearer), `Fisher` (throws straight at the weakest: keep walking sideways), `FieldMedic` (always turns to whoever is worst off: spread your damage to keep its beam weak), `Smother` (field up as soon as two of you are near, then stays about 5 behind the others: click it), `MedicsFirst` (brawlers or runners that go past everyone to reach your medics: put somebody in the way). `Packages.Usual(kind, enemy)` gives a sensible package for any kind.

## Hands against packages

Each of the four should reward a person who looks, and still be worth having for a player who is busy elsewhere. "By hand" is a short script that looks four times a second, reacts a quarter of a second late and aims a little off, so it is steadier than a person but not faster. `tests/HandTests.cs` holds the rows marked with a star.

| Fight | Ability never used | Its package | By hand |
|---|---|---|---|
| 4 harpooners v 4 lobbers * | 4% | 66% | 100% |
| 4 harpooners v 3 lobbers and 2 decoys * | 50% | 4% | 100% |
| 4 harpooners v 7 rifles, Kite | 0% | 70% | 100% |
| 4 harpooners v 6 rifles, Loose order (steps aside; see "Better together") | 0% | 0% | 0% |
| 6 brawlers and 2 medics v 8 brawlers * | 33% | 45% | 83% |
| 4 shieldbearers and 2 medics v 10 brawlers * | 33% | 87% | 87% |
| 9 kegs and 6 rifles v three waves of 8 runners * | 0% | 4% (spends them all on the first wave) | 95% (F every 0.8 s while three or more are close, the rest on Hold), 70 to 75% in other rhythms; 29% on Manual |
| 9 kegs and 6 rifles v three waves of 5 brawlers | 0% | 20% | 29 to 50% the same way; 37% on Manual |
| 10 kegs v 6 brawlers in one crowd | 0% | 54% | 100% (F twice a second, the rest on Hold) |
| 12 kegs v 8 brawlers in one crowd | 0% | 79% | 100% (the same) |

The enemy's jammer is the same question from the other side. 10 rifles left on Kite always beat 6 brawlers or 3 shieldbearers (24 of 24). Add one jammer with Smother and, left to it, they win 4 of 24 against the brawlers and none against the shieldbearers. With one click on the jammer once the squad is jammed they win 22 and 24. (Tests hold these too.)

The simulated player that checks the campaign, which is limited to a person's speed and aim, agrees. 40 games each, with casual, good and expert hands:

| Fight | Ability never used, jammer never clicked | Used, or clicked |
|---|---|---|
| 4 harpooners v 3 lobbers | 0 / 0 / 0% | 70 / 85 / 77% |
| 4 harpooners v 7 rifles, Kite | 0 / 0 / 0% | 52 / 97 / 100% |
| 4 shieldbearers and 2 medics v 8 brawlers | 0 / 2 / 0% | 92 / 72 / 100% |
| 10 rifles left on Kite v 6 brawlers and a jammer | 0 / 0 / 0% | 72 / 65 / 62% |
| 10 rifles left on Kite v 3 shieldbearers and a jammer | 0 / 0 / 0% | 100 / 100 / 100% |
| 10 rifles played wholly by hand v 6 brawlers and a jammer | 75 / 95 / 100% | the same: hands cannot be jammed |

## What each needs from a fight to shine

- **Harpooner**: soft, valuable targets worth pulling out (lobbers, rifles that back away), with something in front that fools the package: decoys, a shieldbearer. About 4 harpooners against 4 lobbers or 7 rifles. Against rifles that step aside, give the player a jammer as well.
- **Enemy jammer**: a player squad that lives on its package (10 rifles with Kite) against 6 brawlers or 3 shieldbearers, with the jammer 4 to 5 behind them. With 5 brawlers it is too easy, with 7 even the click is not enough. Never with runners: they are gone before the field matters.
- **Medic**: an even brawl or a tough front line, long enough for the beam to warm up, and enemies that go for the medics first. Behind rifles it adds next to nothing.
- **Keg**: enemies that come in several groups with a pause between, and a few rifles alongside to finish what is left. A gap helps: in the draft Save some, three kegs sent into the gap for each pack win 24 of 24, and all nine sent there at the start win none, because the first blast sets off the rest. Against one crowd, feeding them in two a second beats letting them all go at once.

## Better together

**A jammer makes units that step aside catchable.** Stepping out of a hook's path is a rule, and rules don't run inside the field. Against 7 rifles with Loose order (350), 4 harpooners (360) never win, by package or by hand. 3 harpooners and a jammer (370) win 70% with Hook and haul and Blackout, and 100% with the hooks thrown by hand. Two hooks thrown side by side catch more than one does (about 1 in 4 instead of 1 in 50), but that alone does not win the fight.

**Harpooners and kegs need room between them.** A brawler hauled into your own kegs sets them off in the middle of your squad.

## What was measured

Equal cost, open ground, everyone attacking with the packages named, 60 fights that start a little differently each time. Numbers as of the evening these units were added; run it again after changing any of them.

| Side A | Side B | A wins |
|---|---|---|
| 10 kegs, Roll in | 6 brawlers, Chaser | 75% |
| 10 kegs, Roll in | 11 runners, Chaser | 100% |
| 10 kegs, Roll in | 9 rifles, Kite or Loose order | 0% |
| 9 kegs, Roll in | 4 shieldbearers, Chaser | 10% |
| 4 harpooners, Hook and haul | 3 lobbers, Gunner | 91% |
| 4 harpooners, Hook and haul | 7 rifles, Kite | 88% |
| 4 harpooners, Hook and haul | 7 rifles, Loose order (steps out of the way) | 0% |
| 4 harpooners, Hook and haul | 4 shieldbearers, Chaser | 0% |
| 4 shieldbearers and 1 jammer, Blackout | 10 rifles, Kite | 100% |
| 5 shieldbearers, no jammer | 10 rifles, Kite | 0% |
| 6 brawlers and 1 jammer, Blackout | 11 rifles, Kite | 47% |
| 6 brawlers and 1 jammer, Blackout | 7 brawlers, Encircle | 5% |

Medics are measured by how many enemies the same money can beat at least half the time: 3 shieldbearers, 5 rifles and 2 medics beat 22 brawlers with Patch up and 13 with Field medic. Spending the medics' 150 on 3 more rifles beats 16. Four shieldbearers and 2 medics always beat 6 brawlers that go for the medics, and nearly always lose to 9.
