# The Rival

An opponent who watches how you fight and rewrites their packages to beat you. You read what they changed and answer it.

## The loop

1. Both sides get the same army on a mirrored field. First to 5 rounds.
2. You fight, with your hands and your packages. They only have packages: nobody clicks for them.
3. Whoever lost changes something. If you lost, their army stays exactly as it was, so the next move is yours. If they lost, they change one thing (two if they are far behind, or if it is their nature), and you are told what it is before you fight it.
4. After every third round both sides get the same reinforcements, announced one round ahead. A new kind of unit reopens questions that were settled.

If a round is still going after 90 seconds, whoever has more left takes it. Within 5% is level, and nobody scores. Breaking off a round gives it away: trying the same round again until it is won would be no match.

## What they can see

Only what a spectator could: where your units were, how they moved, what they shot, what they dodged. `RivalEyes` copies those facts out of the recording and throws the recording away, so nothing after it can reach your packages, rules or orders. A test blanks those fields and checks that nothing changes.

From that they form beliefs ("your rifles back away until about 4.5 apart between shots"), and the newest round counts for most. The beliefs are shown to you. They can be wrong, and making them wrong is a way to win.

## How they think

`RivalMind`, after a round they did not win:

1. **Copy you.** Try a few dozen simple packages in your place, and keep the one whose behaviour looks most like yours.
2. **Respect you.** If that copy loses to the army you just beat, it is too weak, so it gets extra health until it wins. That covers your hands.
3. **Try ideas.** Every idea is one readable change: a new target, a new distance, a rule added or dropped. Each is played against the copy from a few shifted starts. If none is enough they build a second change on the closest ones, and if that fails too they may throw everything out and start over in their own style.
4. **Check it.** The chosen change is played 40 more times with it and 40 without it, twice, on starts it was not chosen for. If it does not help, it is dropped.
5. **Explain it.** Each belief is switched off in turn. If the change stops paying off without a certain habit of yours, that habit is the reason given. If several qualify, the one that has to do with the change is told. If none does, they say so.

The sentence is made from the two packages, never written by hand, so every number in it is the number in the rule.

The count of fights is fixed, so the same round always leads to the same thought. It takes a second or a few, on at most half the PC's threads, below normal priority. It stops as soon as the player leaves the match or closes the game, and starts again when they come back.

## Staying near your level

- They change only after a round they did not win, and they do not pick the strongest idea. They look for one that beats the copy of you a bit more than half the time. They aim higher when you are ahead and lower when they are.
- Two rounds ahead and winning again, they get **bored**, and take up something they enjoy that makes them weaker on purpose. You are told it is a gamble. If it costs them a round they may take it back: "They've had their fun."

## The cast

- **Rusk** charges. Never backs away, holds or spreads out. Likes hunting the hurt.
- **Fen** is patient. Gives ground, holds, gathers, and never charges.
- **Quill** is a trickster. Coin flips, flanks and odd targets, and often changes two things at once.

Each has their own first packages, armies, and moves they would never make (a rule they do not like is never even tried), so the same player meets three different races.
