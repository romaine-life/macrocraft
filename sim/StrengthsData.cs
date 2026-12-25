namespace Macrocraft.Sim;

// Written by: dotnet run -c Release --project tools/balance -- guide
// pair A B: wins of A in a hundred and by how much, then the same for the first few fights, which GuideTests plays again.
public static partial class Strengths
{
    const string Data = """
        army Rifle 12 rifles on Kite
        army Brawler 8 brawlers on Encircle
        army Lobber 5 lobbers on Bombard
        army Runner 15 runners on Chaser
        army Shieldbearer 6 shieldbearers on Bulwark
        army Decoy 2 decoys on Bait, 10 rifles on Kite
        army Keg 13 kegs on Roll in
        army Harpooner 7 harpooners on Hook and haul
        army Medic 2 medics on Patch up, 6 brawlers on Encircle
        army Jammer 1 jammers on Blackout, 7 brawlers on Encircle
        pair Rifle Brawler 100 87 100 88
        pair Rifle Lobber 100 84 100 88
        pair Rifle Runner 15 -31 0 -42
        pair Rifle Shieldbearer 58 6 75 12
        pair Rifle Decoy 2 -44 0 -52
        pair Rifle Keg 100 99 100 98
        pair Rifle Harpooner 72 12 75 15
        pair Rifle Medic 91 74 88 75
        pair Rifle Jammer 36 -17 38 -15
        pair Brawler Lobber 72 17 75 11
        pair Brawler Runner 22 -21 50 -1
        pair Brawler Shieldbearer 95 60 100 75
        pair Brawler Decoy 0 -81 0 -89
        pair Brawler Keg 11 -14 0 -21
        pair Brawler Harpooner 10 -45 0 -57
        pair Brawler Medic 49 -1 38 -9
        pair Brawler Jammer 75 49 75 59
        pair Lobber Runner 0 -99 0 -100
        pair Lobber Shieldbearer 96 88 100 100
        pair Lobber Decoy 55 33 75 48
        pair Lobber Keg 66 16 88 30
        pair Lobber Harpooner 28 -14 25 -22
        pair Lobber Medic 55 22 75 54
        pair Lobber Jammer 42 3 75 39
        pair Runner Shieldbearer 0 -99 0 -96
        pair Runner Decoy 84 38 100 40
        pair Runner Keg 0 -49 0 -46
        pair Runner Harpooner 0 -90 0 -93
        pair Runner Medic 64 17 62 32
        pair Runner Jammer 0 -74 0 -62
        pair Shieldbearer Decoy 41 11 50 44
        pair Shieldbearer Keg 58 4 62 3
        pair Shieldbearer Harpooner 100 82 100 83
        pair Shieldbearer Medic 0 -99 0 -100
        pair Shieldbearer Jammer 72 62 75 62
        pair Decoy Keg 100 98 100 100
        pair Decoy Harpooner 100 78 100 87
        pair Decoy Medic 90 48 100 52
        pair Decoy Jammer 54 6 75 19
        pair Keg Harpooner 98 27 100 23
        pair Keg Medic 76 11 62 6
        pair Keg Jammer 60 -3 38 -4
        pair Harpooner Medic 2 -54 0 -66
        pair Harpooner Jammer 75 54 75 59
        pair Medic Jammer 72 52 62 38
        flag Hound Kite 32 -22 50 -1
        flag Hound Hold_the_line 100 59 100 52
        flag Ram Kite 100 74 100 73
        flag Ram Hold_the_line 40 -6 25 -23
        """;
}
