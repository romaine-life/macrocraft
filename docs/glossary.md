# Glossary

Terms used in this repo. Add new or renamed terms here as they come up.

- **Behavior**: a reusable program attached to a unit or group that decides its actions each tick (movement, targeting, when to fire). Packaged behaviors ship with the game; custom behaviors are player-authored.
- **Cooldown**: the delay after a weapon fires before it can fire again.
- **Focus fire**: several units attacking the same target, picked by a rule.
- **Kite / kiting**: attacking an enemy while staying out of its reach, usually by retreating between shots.
- **Macro**: big-picture play: economy, production, build order, army composition.
- **Micro**: fine control of individual units in combat.
- **Stutter-step / flicker-shot**: moving between shots and stopping only for the instant the weapon is ready, so you lose as little movement as possible.
- **Package**: a unit's program, in three parts: *Attack* (what the attack command means), *Left alone* (what it does with no orders) and *Reflexes* (what may interrupt anything, even a move).
- **Rule**: one line of a package: conditions, then an action. The first rule that can act wins.
- **Aim rule / Do rule**: an aim rule picks the target and lets later rules decide what to do about it; a do rule acts.
- **Manual**: no package. The unit does only what it is told, plus shooting what comes near.
- **Standing order**: a rule for the base: what to train, at how many minerals, up to how many.
- **Recoil**: a rifle that has not moved since its last shot reloads slowly.
- **Lab**: where packages are tried out: drills, campaign fights and your own matchups, with no orders given after the start.
- **Drill**: a small lab fight that teaches one idea, with a goal, a starting package that misses it and hints.
- **Varied run**: the same fight with everyone starting slightly out of place. The lab plays 100 of them to see whether a package is dependable or lucky.
- **Aim rule / Do rule**: an aim rule picks the target; a Do rule decides what the unit does. The first Do rule that fits is followed.
- **Where it turned**: the moment after which the losing side's share of the strength on the field only fell.
- **Version** (lab): every squad's package as it stood after one change, kept with its score so the player can go back.
- **Ability**: what a keg, harpooner, medic or jammer does on the F key: light the fuse, throw a hook, stay with a friend, raise the field.
- **Hook**: a harpooner's throw. It drags the first enemy it hits back to the harpooner, dazed. **Fake throw**: aiming a hook and calling it off, to make the enemy jump.
- **Jammed**: standing in a raised jammer's field, so its package is off. It still obeys orders.
- **Fuse**: the short wait between lighting a keg and the blast.
- **Why** (lab, pauses and replays): a picked unit's rules at one moment, each condition marked true or false with the value it looked at.
- **What if** (lab): holding a run at one moment, changing a rule, and seeing the rest play out next to what really happened.
- **Unattended**: a fight played with one attack order per squad and no hands after that. Squads that stand idle are sent at the next enemy they can see, or the next place enemies start.
- **Hunt**: a search for one package that wins every fight when every unit has it, unattended.
- **Champion**: one of the strongest packages a hunt has found. They are kept in `tools/balance/Champions.cs` and start every new hunt.
- **Try every value** (lab): right-clicking a number plays the fight across its whole range and draws how well each value did.
- **Fog**: how ground your side cannot see is drawn: dim, grey and misty. **Remembered ground** was seen earlier and keeps a little colour; ground nobody has been to is darker.
- **Package text**: a package as one line, such as "Kite [M1:...]", for copying to a friend and pasting back.
- **Rival**: an opponent who fights with the same army as you, watches what your units do, and changes their packages after a round they did not win. A **match** is first to 5 **rounds**.
- **Belief**: what a rival thinks you do, worked out from what your units were seen doing. It can be wrong.
- **Copy** (rival): simple packages that behave most like what a rival saw of you. They practise against it, never against your real packages.
- **Bored**: a rival two rounds ahead who tries something weaker on purpose.
- **As you played**: in the lab, the orders you really gave in the fight you came from, repeated at the same moments.
