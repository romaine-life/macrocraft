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
| **Keg** | 45 | Where will it go off? It blows up on touch, when shot, or on its fuse (F), and hurts both sides. | Crowds of brawlers or runners, rifles standing still | Rifles that shoot it early and keep apart, one shieldbearer out in front |
| **Harpooner** | 90 | Is the line clear, and will they still be there? Throws a hook (F, at the mouse) that drags the first enemy it hits. | Lobbers, rifles that back away in a straight line | Stepping aside, shieldbearers in front |
| **Medic** | 75 | Who gets helped? The beam is weak at first and grows the longer it stays on one friend. | Slow, steady damage on tough units: brawlers against a shield line | Going for the medics first, shells, many shots on one unit |
| **Jammer** | 100 | Which of you can fight without packages? Its field (F) switches off every package inside it, on both sides. | Any army that relies on its packages, above all rifles that back away | Brawlers and others that fight well enough without a package, staying out of the circle, your own hands |

## The four with abilities

- **F** uses the ability of the units selected, aimed at the mouse. One press throws one hook, from whoever is nearest the mouse and ready.
- **A throw can be called off** with any other order while the harpooner is still aiming. A package told to step out of a hook's path will already have jumped. This is the cheapest way to make an enemy package waste its time.
- **A jammer's own package keeps working.** Everything else in the circle falls back to what it does by itself: shoot whatever is close. Brawlers and shieldbearers hardly notice. Rifles that kite notice a lot.
- **A medic that is chased runs behind its squad**, so the chaser is hit on the way. Running straight away instead let one brawler lead two medics around until time ran out.
- **Medics follow the friend under the mouse** when you press F, until told otherwise. Left alone, they turn to whoever is nearest and hurt, which keeps the beam weak.
- **Kegs hurt their own side**, so shooting one in the middle of its friends is worth more than shooting it on its way to you. The rule "2 or more enemies are within 2 of my target" finds that moment.

## Enemy packages for them

`Packages.ShortFuse` (kegs at the nearest thing: feed it a shieldbearer), `Fisher` (throws straight at the weakest: keep walking sideways), `FieldMedic` (always turns to whoever is worst off: spread your damage to keep its beam weak), `Smother` (field up as soon as two of you are near), `MedicsFirst` (brawlers or runners that go past everyone to reach your medics: put somebody in the way). `Packages.Usual(kind, enemy)` gives a sensible package for any kind.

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
| 4 shieldbearers and 1 jammer, Blackout | 10 rifles, Kite | 93% |
| 5 shieldbearers, no jammer | 10 rifles, Kite | 0% |
| 6 brawlers and 1 jammer, Blackout | 7 brawlers, Encircle | 3% |

Medics are measured by how many enemies the same money can beat at least half the time: 3 shieldbearers, 5 rifles and 2 medics beat 22 brawlers with Patch up and 13 with Field medic. Spending the medics' 150 on 3 more rifles beats 16. Four shieldbearers and 2 medics always beat 6 brawlers that go for the medics, and nearly always lose to 9.
