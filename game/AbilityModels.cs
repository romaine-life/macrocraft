using Godot; using Macrocraft.Sim;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

// Miniatures for the keg, harpooner, medic and jammer. Same rules as the rest: face +X, one body, one moving part.
public static partial class Models
{
    /// <summary>The colour of a jamming field and of the medic's lamp, shared with their effects.</summary>
    public static readonly Color Violet = new("b98cff"), Healing = new("7dffa8");

    /// <returns>Where the moving part is attached.</returns>
    static Vector3 Special(UnitKind k, Sculpt b, Sculpt a, bool us, P T, P Deep, P Trim, P Metal)
    {
        P lamp = new(Healing, .3f, 0, .75f, .2f), hum = new(Violet, .3f, 0, .7f, .2f), ember = new(C("ffb03a"), .4f, 0, .9f, .3f), red = new(C("74271a"), .6f, .1f, 0, .3f), robe = new(C("b9b19d"), .9f, 0, 0, .15f);
        switch (k)
        {
            // A fat barrel that rolls between two shafts. The barrel is the part that moves.
            case UnitKind.Keg:
                foreach (int s in new[] { 1, -1 }) b.Bar(new(-.52f, .62f, s * .37f), new(.12f, .42f, s * .37f), .035f, .035f, Wood, 6).Cyl(.07f, .07f, .06f, new(.02f, .44f, s * .39f), Metal, new(90, 0, 0), 10);
                b.Bar(new(-.5f, .62f, -.38f), new(-.5f, .62f, .38f), .035f, .035f, Leather, 6).Bar(new(-.5f, .6f, 0), new(-.56f, 1.06f, 0), .022f, .018f, Wood, 6).Box(new(.03f, .2f, .3f), new(-.57f, .96f, .15f), T, new(0, 8, 0), .008f);
                a.Spin([new(0, -.34f), new(.27f, -.34f), new(.37f, -.12f), new(.38f, 0), new(.37f, .12f), new(.27f, .34f), new(0, .34f)], default, red, new(90, 0, 0), 14);
                foreach (float z in new[] { -.25f, .25f }) a.Cyl(.335f, .335f, .06f, new(0, 0, z), Iron, new(90, 0, 0), 14);
                a.Cyl(.392f, .392f, .13f, default, Hazard, new(90, 0, 0), 14).Bar(new(0, .36f, 0), new(.05f, .56f, 0), .03f, .022f, Rope, 6).Ball(new(.13f, .13f, .13f), new(.06f, .6f, 0), ember);
                for (int i = 0; i < 5; i++) { float an = i * MathF.Tau / 5 + .5f; a.Box(new(.05f, .11f, .135f), new(MathF.Cos(an) * .375f, MathF.Sin(an) * .375f, 0), Black, new(0, 0, an * 57.3f + 90), .005f); }
                return new(.02f, .5f, 0);

            // Wide hat, coil of rope on the back, and a barbed harpoon longer than he is tall.
            case UnitKind.Harpooner:
                b.Bar(new(.12f, .12f, .17f), new(0, .5f, .1f), .1f, .12f, Leather).Bar(new(-.12f, .12f, -.17f), new(0, .5f, -.1f), .1f, .12f, Leather).Box(new(.24f, .1f, .16f), new(.14f, .17f, .17f), Black).Box(new(.24f, .1f, .16f), new(-.1f, .17f, -.17f), Black);
                b.Spin([new(.3f, 0), new(.24f, .3f), new(.27f, .52f), new(.12f, .62f)], new(-.01f, .42f, 0), Deep, default, 12).Box(new(.26f, .13f, .24f), new(0, .97f, .22f), T, new(26, 0, 0), .04f, .8f).Box(new(.26f, .13f, .24f), new(0, .97f, -.22f), T, new(-26, 0, 0), .04f, .8f).Cyl(.27f, .28f, .08f, new(0, .62f, 0), Leather, default, 12);
                foreach (float x in new[] { -.3f, -.38f }) b.Spin([new(.12f, 0), new(.24f, .03f), new(.24f, .07f), new(.12f, .1f)], new(x + .05f, .78f, 0), Rope, new(0, 0, 90), 14);
                b.Ball(new(.25f, .26f, .24f), new(.05f, 1.12f, 0), Skin).Box(new(.14f, .12f, .2f), new(.14f, 1.04f, 0), Straw, default, .03f);
                if (us) b.Spin([new(.33f, 0), new(.34f, .025f), new(.17f, .06f), new(.14f, .2f), new(0, .22f)], new(.02f, 1.17f, 0), Leather, new(0, 0, -5), 16, false, 2).Cyl(.165f, .215f, .09f, new(.02f, 1.24f, 0), T, new(0, 0, -5), 14); else b.Spin([new(.16f, 0), new(.17f, .1f), new(0, .16f)], new(.03f, 1.15f, 0), Metal, default, 12).Bar(new(.02f, 1.24f, .1f), new(-.06f, 1.42f, .24f), .045f, .005f, Canvas, 7).Bar(new(.02f, 1.24f, -.1f), new(-.06f, 1.42f, -.24f), .045f, .005f, Canvas, 7);
                a.Bar(new(-.6f, 0, 0), new(.74f, 0, 0), .035f, .035f, PaleWood, 8).Bar(new(.7f, 0, 0), new(1.12f, 0, 0), .09f, .004f, Steel, 6).Ball(new(.12f, .12f, .12f), new(-.6f, 0, 0), Brass);
                foreach (int s in new[] { 1, -1 }) a.Bar(new(.84f, 0, s * .03f), new(.62f, 0, s * .2f), .035f, .004f, Steel, 5); a.Bar(new(-.2f, -.2f, -.08f), new(.0f, 0, 0), .07f, .06f, Trim, 8).Bar(new(-.02f, -.24f, -.3f), new(.26f, 0, 0), .07f, .06f, Trim, 8);
                return new(.02f, .95f, .3f);

            // A pale robe, a big pack of bandages and a lamp on a crook. The only green light on the table.
            case UnitKind.Medic:
                b.Spin([new(.3f, 0), new(.24f, .22f), new(.17f, .5f), new(.13f, .62f)], new(0, .13f, 0), robe, default, 12).Cyl(.2f, .215f, .08f, new(0, .5f, 0), T, default, 12);
                b.Box(new(.24f, .4f, .4f), new(-.24f, .66f, 0), Leather, default, .05f).Cyl(.08f, .08f, .44f, new(-.25f, .93f, 0), Canvas, new(90, 0, 0), 10).Cyl(.06f, .06f, .4f, new(-.35f, .82f, 0), T, new(90, 0, 0), 10);
                b.Ball(new(.21f, .23f, .21f), new(.04f, .9f, 0), Skin).Spin([new(.17f, 0), new(.18f, .1f), new(.12f, .24f), new(0, us ? .3f : .42f)], new(-.01f, .85f, 0), T, new(0, 0, 10), 12);
                a.Bar(new(0, -.5f, 0), new(0, .74f, 0), .028f, .024f, Wood, 6).Bar(new(0, .74f, 0), new(.18f, .86f, 0), .024f, .02f, Wood, 6).Bar(new(.18f, .86f, 0), new(.26f, .72f, 0), .02f, .015f, Wood, 6).Ball(new(.2f, .22f, .2f), new(.27f, .6f, 0), lamp, default, 10).Cyl(.05f, .1f, .06f, new(.27f, .72f, 0), Brass, default, 8).Bar(new(-.2f, -.02f, -.16f), new(0, .06f, 0), .055f, .05f, robe, 8);
                return new(.18f, .66f, .2f);

            // A crooked mast of brass horns on a tripod. Taller than anything else in the army.
            default:
                for (int i = 0; i < 3; i++) { float an = i * MathF.Tau / 3 + MathF.PI; b.Bar(new(MathF.Cos(an) * .4f, .13f, MathF.Sin(an) * .4f), new(0, .62f, 0), .04f, .05f, Wood, 6); }
                b.Box(new(.34f, .3f, .34f), new(0, .66f, 0), Metal, default, .05f).Box(new(.36f, .1f, .36f), new(0, .7f, 0), T, default, .03f).Box(new(.37f, .07f, .37f), new(0, .54f, 0), Iron).Ball(new(.12f, .12f, .12f), new(.18f, .67f, .08f), hum, default, 8).Ball(new(.12f, .12f, .12f), new(.18f, .67f, -.08f), hum, default, 8).Box(new(.36f, .06f, .36f), new(0, .8f, 0), Trim);
                a.Bar(new(0, 0, 0), new(0, .62f, 0), .045f, .035f, Metal, 8);
                for (int i = 0; i < 3; i++)
                {
                    float an = i * MathF.Tau / 3; var o = new Vector3(MathF.Cos(an), .28f, MathF.Sin(an)).Normalized(); float h = .3f + i * .08f; var m = new Vector3(0, h, 0);
                    a.Bar(m, m + o * .16f, .03f, .045f, Brass, 8).Bar(m + o * .15f, m + o * .42f, .045f, .2f, Brass, 12).Bar(m + o * .4f, m + o * .425f, .17f, .17f, hum, 12);
                }
                a.Ball(new(.17f, .17f, .17f), new(0, .7f, 0), hum, default, 10); return new(0, .84f, 0);
        }
    }
}
