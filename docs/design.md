# Design

Macrocraft is a real-time strategy game for one player on a PC. It asks for more hands than you have. You write rules for your squads, and they fight by them while you look somewhere else.

This page says what the game is now. A title in quotes is an entry in [decisions.md](decisions.md), where the reasons are. [glossary.md](glossary.md) explains the words.

## The brief

What the owner wants the game to be:

- Put an unreasonable burden on the player's hands, and let them find out in the lab which rules take it off them: if a threat comes here, do x; if they have done z every time, do this.
- A package is good and never perfect, "not because they aren't trying; because the decisionmaking high level players use is hard to capture". It gets more out of a squad while its player is away.
- One package must not solve everything. There are forced bets, and things a person can do on purpose to throw a calculation off.
- The play is "very intense hotkey management, with package changing on the fly". It is not "set a package and never play an RTS again".
- "Dying is a form of learning."
- The lab is a big part of the game, and it leads people by the hand.
- StarCraft 2 is the model for how it feels.

## Pillars

1. **Attention is what you run out of, and preparation buys it back.** The first concept said that preparation replaces execution. It was tried: one good package won 10 or 11 of the 12 fights, and nothing was left to do. ("Fights ask for something no rule can see: what a squad is guarding.")
2. **Reaction still matters.** This has not changed. From the third fight on, nearly every fight holds something that a person can see and a rule cannot.
3. **Hands and packages belong together.** The first concept said that either should be enough on its own. Now neither is. Hands alone are meant to lose most fights, and the best results should come from doing both.

## Packages

A package is a list of rules in three parts:

- **Attack**: what the attack order means.
- **Left alone**: what a unit does when it has no orders. Usually the same as Attack, once an enemy is near enough.
- **Reflexes**: what may interrupt anything, even a move. Most packages have none.

A unit reads its rules from the top and follows the first one that can act. A rule is a sentence, such as "If any enemy is closer than 4.5 then back away", and its words are the controls.

Orders and packages share a squad like this:

- Moving is yours. Only a reflex may interrupt it.
- Attacking does what the package says, even walking backwards.
- One key switches a squad to another package. Holding the key only borrows it.
- A package key means the same in every fight, so that fingers can learn it: the first gives ground, the second stands, the third goes round the enemy, and the fourth is what the fight lends. ("A package key means the same thing in every fight.")
- Each squad can have its own package. Abilities, such as throwing a hook, can be left to it, but a good hand is better at them.

Enemies run the same kind of packages, so they can be read and fooled.

Packages cost nothing and may be as long as you like. Their limit is what a rule can ask about: distances, health, who aims at whom, what the enemy did the last few times, where the unit was sent.

## Why one package does not win everything

- **Ground worth holding.** One squad has a gate behind it, another has room. Backing away wins on one road and loses on the other.
- **Lures.** Somebody shows himself and backs off, to lead a squad away from its gate.
- **Clocks.** Where waiting would be safe, time is short.
- **Captains.** A captain's flag shows what he is waiting for. Under a hound his squad charges when you give ground, under a ram when you stand. You can read the flag, and a rule cannot. His horn leaves you about a second to react. ("A captain's flag is a bet no package can make for you.")
- **Bets.** Some gunners aim at you and some ahead of you. Dodging beats the first and standing still beats the second. Some remember what you did, so you can teach them something false.
- **Things that fool a rule.** A canvas decoy looks like a badly hurt gun. A jammer switches off every package near it, on both sides.

The basic units are poor until somebody steers them: a rifle that stands still between shots reloads at less than half speed.

## How a fight is judged

A simulated player with the speed, aim and reactions of a person plays each campaign fight many times. The aims:

- With hands alone, a good one wins less than 35 of 100 tries.
- With packages, it wins more than 65. From the fifth fight on it may edit them first.
- No single package, given to everybody with nobody steering, wins more than 7 of the 12 fights.

When units change, a fight can miss these until it is tuned again. Every fight also has a worked answer, kept in the tests and never shown in the game. ("Fights are tuned against a simulated player, not by feel.")

## The campaign

Twelve fights in three parts, each commanded by one of the three rivals.

1. **Packages are handed to you.** You lose by hand first. Then you get a package, press one key, and the same fight turns. Later two squads need different packages, and one squad has to switch in the middle.
2. **Now you write the rules.** First one number is wrong. Then it is about whom to aim at, about reflexes, and about unlearning what the first part taught.
3. **Enemies that play you.** Decoys, gunners who learn, three roads at once, and at the end a base that has to grow while captains come at it.

The same orders always give the same fight, so a loss can be explained. The result names a cause only after playing the fight again without it, and it never says what the better number would be. It can also say when one key press would still have won. ("The result only names a cause it has tried out.") Three losses open the next fight too, so nobody gets stuck.

## The lab

The lab is where packages are made. Each drill teaches one idea and starts with a package that is not good enough. The first three show one rule, one number and a hundred squares, and the rest of the lab comes after that. Any fight can be opened there too, and so can any two armies you choose.

A drill gives one order at the start and none after it, so the result is the package's doing. A fight you have just played opens with your own orders, and each of them can be moved to another moment or left out. After every change the lab plays a hundred starts that differ a little. You can try every value of a number, see what each rule is worth, ask a unit why it did something, or change a rule halfway through.

## Other ways to play

The main menu starts with the campaign alone. The lab and the rival open with the fifth fight, endless with the ninth, skirmish and the harder fights after the last. Any of them can be opened early. ("The main menu begins with one way to play, and the campaign opens the others.")

- **Skirmish**: a whole game with bases. A build plan does for the base what a package does for a squad: "Train a rifle whenever we have 100 minerals, until we have 12." It never moves your army. Enemies differ in plans and packages, never in rules or money.
- **Rival**: first to five rounds against somebody with the same army, who studies how you fight and rewrites their packages to beat you. See [rival.md](rival.md).
- **Harder fights**: fifteen for after the campaign, each about something different.
- **Your own fights**: drag squads, walls, gates and rings onto a table and play it. The game says whether it is too easy, too hard or about right, and what would mend it. A fight can be sent to somebody as one line of text.
- **Endless**: one army, round after round. The dead stay dead.

## Left out on purpose

- Rule pieces for rings, gates and flags. They would hand the last decision to the package. ("No rule piece may ask about a gate, or about any other goal.")
- Orders while the game is paused. You can look round and ask a unit why, but time to think is part of what you run out of. ("Pause stops the player too.")
- A scripting language.
- A build plan that attacks for you, and upgrades that everybody would buy in the same order.
- Chance in the campaign. In endless, and against the best skirmish enemy, it decides the flags, because there reading them is the point.

## Still open

- **No person has played it.** What is known about difficulty comes from simulated players, who practise a fight hundreds of times. How the game reads and looks was judged by agents, from scripted games and pictures.
- **No person has listened to it.** Loudness, pitch and clicks were measured, taste was not.
- **How much good hands add on top of good packages.** Next to nothing before gates and captains came in, and not shown for every fight since.
- **How hard running a base by hand should be.** The owner likes the idea of making it very hard. Today a build plan can do nearly all of it, and only overtime needs hands.
- **Other people.** You only play against the computer, and nobody has decided whether that stays so.
