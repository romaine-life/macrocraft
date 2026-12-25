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
        pair Rifle Brawler 100 91 100 90
        pair Rifle Lobber 90 35 100 60
        pair Rifle Runner 35 -14 50 -6
        pair Rifle Shieldbearer 100 73 100 67
        pair Rifle Decoy 0 -47 0 -48
        pair Rifle Keg 100 100 100 100
        pair Rifle Harpooner 45 -10 75 13
        pair Rifle Medic 98 81 100 88
        pair Rifle Jammer 8 -39 0 -56
        pair Brawler Lobber 85 37 100 69
        pair Brawler Runner 8 -44 0 -48
        pair Brawler Shieldbearer 82 50 75 48
        pair Brawler Decoy 0 -85 0 -84
        pair Brawler Keg 15 -14 0 -23
        pair Brawler Harpooner 10 -35 25 -30
        pair Brawler Medic 46 -12 75 9
        pair Brawler Jammer 70 44 50 34
        pair Lobber Runner 2 -92 0 -95
        pair Lobber Shieldbearer 56 1 62 0
        pair Lobber Decoy 50 18 25 -7
        pair Lobber Keg 88 27 88 25
        pair Lobber Harpooner 10 -39 25 -19
        pair Lobber Medic 15 -33 25 -29
        pair Lobber Jammer 8 -51 25 -42
        pair Runner Shieldbearer 0 -94 0 -96
        pair Runner Decoy 44 -3 25 -29
        pair Runner Keg 0 -50 0 -52
        pair Runner Harpooner 0 -84 0 -75
        pair Runner Medic 88 47 100 63
        pair Runner Jammer 14 -49 25 -47
        pair Shieldbearer Decoy 0 -71 0 -56
        pair Shieldbearer Keg 74 11 62 4
        pair Shieldbearer Harpooner 100 81 100 87
        pair Shieldbearer Medic 0 -100 0 -100
        pair Shieldbearer Jammer 75 60 75 50
        pair Decoy Keg 100 100 100 98
        pair Decoy Harpooner 100 85 100 80
        pair Decoy Medic 96 67 100 58
        pair Decoy Jammer 48 -2 62 22
        pair Keg Harpooner 98 28 100 37
        pair Keg Medic 74 6 100 13
        pair Keg Jammer 70 2 75 3
        pair Harpooner Medic 2 -52 0 -66
        pair Harpooner Jammer 75 55 75 52
        pair Medic Jammer 74 56 75 56
        flag Hound Kite 22 -32 0 -59
        flag Hound Hold_the_line 95 49 100 59
        flag Ram Kite 100 78 100 75
        flag Ram Hold_the_line 32 -20 25 -36
        """;
}
