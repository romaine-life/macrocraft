# The Rival

An opponent who watches how you fight and rewrites their packages to beat you. You read what they changed and answer it.

## The loop

1. Both sides get the same army on a mirrored field. First to 5 rounds.
2. You fight, with your hands and your packages. They only have packages: nobody clicks for them.
3. Whoever lost changes something. If you lost, their army stays exactly as it was, so the next move is yours. If they lost, they change one thing (two if they are far behind, or if it is their nature), and you are told what it is before you fight it.
4. After every third round both sides get the same reinforcements, announced one round ahead. A new kind of unit reopens questions that were settled.

The score sheet keeps both sides of the race: what they changed after each round, and what you changed. Your side of it is for you alone, and they never look at it.

Before any new unit takes the field, the first round included, they try a couple of dozen ways of running it, all in their own style, against the packages everybody starts with. They bring the one that makes the closest fight, so no round is handed to anybody, whatever the units are worth after the next change of numbers. What they settled on is not told: the page says the unit is new, and you find out by meeting it. The lab keeps to that too: until you have met a unit, it only has a guess there, the package everybody starts with.

If a round is still going after 90 seconds, whoever has more left takes it. Within 5% is level, and nobody scores. For the last 20 seconds the screen says who would take it as it stands. They give up earlier once hardly anything of theirs is left (less than 30% of your strength) and it cost you less than a tenth of yours in 6 seconds, so nobody has to chase the last shieldbearer round the table. A round that has started counts: giving up or leaving it hands it to them, after asking. So does closing the game, because the match is saved as the round starts, and on return the page says who took it. A take-over from the replay is practice and never counts.

The rounds to win, the rounds between new units, the time limit, when they get bored and how strong a change they look for are in the tuning panel, under Rival. A match keeps the numbers it started with.

## What they can see

Only what a spectator could: where your units were, how they moved, what they shot, what they dodged. `RivalEyes` copies those facts out of the recording and throws the recording away, so nothing after it can reach your packages, rules or orders. A test blanks those fields and checks that nothing changes.

From that they form beliefs ("your rifles back away until about 4.5 apart between shots"), and the newest round counts for most. The beliefs are shown to you.

They only say what they plainly saw. "Your rifles stand still between shots" means that yours stood still for at least 60% of the time between shots. Anything seen only now and then is left out, and so is anything the copy of you does that you were not seen doing. With several kinds of enemy in reach they also notice which kind your units go for first. What they make of it can still be wrong: they do not know what you will do next, or how much of it was your hands. Making them wrong is a way to win.

You are only said to wait for them if your army had several seconds to set out and stayed put until the two sides could see each other. Setting out a little late, as everyone does who has to look round and click first, is not waiting.

Some of what they see is your hands and not your package. If the first blow falls while your army stands well off to one side, they say so, and the copy of you goes there too before it fights. What they do not notice yet is a package swapped in the middle of a fight: they see one way of fighting per round and kind of unit, a mix of both.

They also compare the last two rounds. If your units looked the same both times, the page says so, and they are surer of you.

## Between two rounds

The page stands on the main menu's grid, with its steel frame. On the left is what they changed, what they think you do, and their packages, with the unchanged ones folded away behind a button. If they fight your way, your rules in their box come first, because that box says best what they think you do. When they had changed something for the last round, one line says how many practice rounds they had counted on and whether that came true. On the right are your squads, with the rules they start with, to be read against theirs. Along the bottom is the match so far, and what is still to come.

The picture in the middle is a rival practising: their packages in red, and you in blue the way they think you fight, with nobody steering. These are the practice rounds they counted before they settled on a change, one after another. After a round they won there was nothing to think about, so they only take another look at you, and the picture starts when that is done. While they think, the plan of the next fight stands in the frame with what they are doing under it.

## How they think

`RivalMind`, after a round they did not win:

1. **Copy you.** Try a few dozen simple packages in your place, and keep the one whose behaviour looks most like yours. A unit that steps apart between blows and one that dodges both make shells miss, so where shells missed they try the copy with and without the dodge.
2. **Respect you.** If that copy loses to the army you just beat, it is too weak, so it gets extra health until it wins. That covers your hands. If they were the ones who won, it gets less health until it loses.
3. **Try ideas.** Every idea is one readable change: a new target, a new distance, a rule added or dropped. They try up to 48 at a time: always the ones they enjoy, and of the rest whatever comes to mind. Each gets two fights against the copy, the better ones four more, and the best few twelve more. If none is enough they build a second change on the closest ones, and if that fails too they may throw everything out and start over in their own style. They only change units that have already fought, because a change to something you never met could not be read as one.
4. **Check it.** The chosen change is played 24 more times with it and without it, then 40 more times each, on starts it was not chosen for. If it does not help, it is dropped. With two changes each has to earn its place, and they stay a pair only if one alone would hardly be worth it.
5. **Explain it.** Each belief is switched off in turn. If the change stops paying off without a certain habit of yours, that habit is the reason given. It also has to make sense as a reason: going for your lobbers first can only be explained by something your lobbers do. If no habit passes both, the change is told without a reason.
   The other half of that test is shown with every change, reason or not: they play the change against you with each habit turned round, and name the one that costs it most. "If your rifles backed away between shots, it would win 12 rounds of 40, not 34." That is a measured hint at an answer, and the lab is there to try it. If no single habit costs it much, the page says that dropping one will not be enough.
6. **Fight your way.** If nothing of their own helps, they take up what they think your package is, with rules they would never pick themselves: "I've tried everything I like. Fine. Your way." Your rules stand in their box, marked as new, and the next round is your idea against your idea. If they fight that way already, or it is no better, they stop being picky and try every change there is, and say that too.
7. **Take a chance.** One round from losing the match, with nothing that helps, they take whatever came closest and did no harm in practice, and they say that they have nothing to lose. Otherwise the last round would be the one before it all over again.

The sentence is made from the two packages, never written by hand, so every number in it is the number in the rule.

When a new army already turns things their way, they leave their packages alone and say so.

How a player runs kegs, medics, harpooners and jammers does not show in who they shoot, so there rivals assume the package everybody starts with and form no beliefs. The same goes for units they have not seen you use yet.

Nothing depends on the clock, so the same round always leads to the same thought. It takes a second or a few, on at most half the PC's threads, below normal priority. It stops as soon as the player leaves the match or closes the game, and starts again when they come back.

## Staying near your level

- They change only after a round they did not win, and they do not pick the strongest idea. They look for one that beats the copy of you a bit more than half the time. They aim higher when you are ahead and lower when they are, a little higher with every round you have won, and a good deal higher for every round you fought just like the one before. New units come in for an even fight, or a bit better than even for them if you lead.
- A package that is never touched hardly ever wins a match. It may take the first rounds, but sooner or later they have seen enough of it. A test holds that for the package that wins most first rounds: in nine matches it won one. Whoever changes something after a loss meets a rival who has to start guessing again.
- Two rounds ahead, with the last two won and the same setting coming up a third time, they get **bored**, and take up something they enjoy that makes them weaker on purpose. You are told it is a gamble. If it costs them a round they may take it back: "They've had their fun."

## The cast

- **Rusk** charges. Never backs away, falls back or spreads out. Likes hunting the hurt. Rifles, then brawlers, then kegs.
- **Fen** is patient. Gives ground, holds, gathers, and never charges. Rifles behind a shieldbearer, then lobbers, then a medic.
- **Quill** is a trickster. Coin flips, flanks and odd targets, often changes two things at once, and may simply start fighting the way you were seen fighting. Lobbers, then runners, then harpooners.

Each has their own first packages, armies, and moves they would never make (a rule they do not like is not even tried until nothing else helps), so the same player meets three different races.

## Not built yet

**A second package with one moment to change over.** From the second army on, a rival would bring two packages for one kind of unit and say when they switch: "Once their brawlers are down, their rifles stop pressing and start backing off." You would prepare the answer and put it on a key, and press it when they switch. It needs:

- the second package and the moment, as part of the match and of its save file. A few moments are enough: a kind of theirs is gone, half of them are gone, or so many seconds after the first blow;
- the switch itself, given by `RivalLeader`, so that rounds, practice, the picture in the middle and the lab all play it. Today the leader only gives attack orders;
- rings in the colour of the package on their units, with a pulse and a sound at the switch. Today only your own units have them;
- one sentence for the moment, made from the data like the others, and both packages on the page;
- a search over three things, the first package, the second and the moment, which multiplies the practice fights.

**Noticing a package swapped in the middle of a fight.** They see one way of fighting per round and kind of unit, a mix of both. Looking at each unit before and after its behaviour turns would do it, and it would have to come before the second package, or the copy of you could not answer theirs.
