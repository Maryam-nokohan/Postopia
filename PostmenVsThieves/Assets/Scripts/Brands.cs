using UnityEngine;
// Every gadget in one place. The names must match the claw machine prize ids.
// FakeMare is the Mara Vision drink; the id stays because the models use it.
public enum Item { None, Chips, StickyGum, FakeMare, Phone, BubbleGum, EnergyDrink, Laptop, Shoes }
public static class Brands {
    public const string Drink = "MARE DRINK";
    static readonly string[] names = { "", "SMOKE BOMB CHIPS", "STICKY GUM", "MARA VISION", "SIGNAL JAMMER", "SHIELD GUM", "EMERGENCY BOOST", "LAPTOP", "MAGNETIC SHOES" };
    static readonly string[] hints = { "", "open for a smoke cloud", "chew, then spit a trap for postmen", "drink to see postmen through walls", "jam the postmen's signal",
        "chew and blow a protective bubble", "drink to run faster", "hold Q to un-hack", "run on walls for 40 s, one use" };
    public static string Name(Item i) => names[(int)i];
    public static string Hint(Item i) => hints[(int)i];
    public static Color Tint(Item i) => i == Item.Chips ? new Color(1, .6f, .1f) : i == Item.StickyGum ? Player.GumPink : i == Item.FakeMare ? new Color(.8f, .3f, .9f)
        : i == Item.Phone ? new Color(.9f, .25f, .25f) : i == Item.BubbleGum ? new Color(1, .4f, .75f) : i == Item.EnergyDrink ? new Color(.15f, .4f, 1)
        : i == Item.Laptop ? new Color(.2f, .85f, .9f) : i == Item.Shoes ? new Color(.7f, .7f, 1) : new Color(.6f, 1, .1f);
    public static Texture2D Logo(Item i) => i == Item.None ? Resources.Load<Texture2D>("Brands/drink") : null;
}
