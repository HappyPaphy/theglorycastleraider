using System;
using UnityEngine;

/// <summary>
/// PLACEHOLDER pixel art (32x32) for the named treasure items, drawn in code until the real sprites exist.
/// Used by TreasureLootSetup only when an item's icon file doesn't exist yet. y = 0 is the bottom row.
/// </summary>
public static class TreasureItemArt
{
    private static readonly Color Ink = ShopPixelArt.Hex("#1a1210");

    public static ShopPixelArt.Canvas Draw(string id)
    {
        switch (id)
        {
            case "SilverRing": return Ring();
            case "BoneDice": return Dice();
            case "Pearl": return Pearl();
            case "SilverCandlestick": return Candlestick();
            case "GoldIngot": return Ingot();
            case "Ruby": return TreasureLootSetup.Gem(0.85f, TreasureLootSetup.Facets(ShopPixelArt.Hex("#d8283c")), true);
            case "Sapphire": return TreasureLootSetup.Gem(0.85f, TreasureLootSetup.Facets(ShopPixelArt.Hex("#3a6ee8")), true);
            case "Amethyst": return TreasureLootSetup.Gem(0.78f, TreasureLootSetup.Facets(ShopPixelArt.Hex("#9b59d0")), false);
            case "GoldenGoblet": return Goblet();
            case "PhoenixFeather": return Feather();
            case "KingsCrown": return Crown();
            case "Diamond": return TreasureLootSetup.Gem(1f, TreasureLootSetup.Facets(ShopPixelArt.Hex("#bfe9ff")), true);
            default: return TreasureLootSetup.Gem(0.8f, TreasureLootSetup.Facets(Color.gray), false);
        }
    }

    // =========================================================
    // HELPERS
    // =========================================================

    // Paints every pixel whose centre is inside the shape with the colour the function gives
    private static void Fill(ShopPixelArt.Canvas c, Func<float, float, bool> inside, Func<float, float, Color> color)
    {
        for (int y = 0; y < c.H; y++)
        for (int x = 0; x < c.W; x++)
        {
            float px = x + 0.5f, py = y + 0.5f;
            if (inside(px, py)) { c.Set(x, y, color(px, py)); }
        }
    }

    // Metal lit from the top-left: light on the left, dark on the right of [x0, x1]
    private static Color Metal(float px, float x0, float x1, Color light, Color mid, Color dark)
    {
        float t = Mathf.InverseLerp(x0, x1, px);
        return t < 0.3f ? light : t < 0.75f ? mid : dark;
    }

    private static readonly Color SilverLight = ShopPixelArt.Hex("#f2f5fa");
    private static readonly Color SilverMid = ShopPixelArt.Hex("#b9c3d0");
    private static readonly Color SilverDark = ShopPixelArt.Hex("#7d8796");
    private static readonly Color GoldLight = ShopPixelArt.Hex("#ffe58a");
    private static readonly Color GoldMid = ShopPixelArt.Hex("#f0b72a");
    private static readonly Color GoldDark = ShopPixelArt.Hex("#b07a12");

    // Socket centres in icon pixels (y up). TreasureLootSetup turns them into the items' socket positions (0-1),
    // so a gem set in the shop lands exactly on the empty socket drawn here.
    public static readonly Vector2[] RingSockets = { new Vector2(16f, 24f) };
    public static readonly Vector2[] GobletSockets = { new Vector2(12f, 20.5f), new Vector2(20f, 20.5f) };
    public static readonly Vector2[] CrownSockets = { new Vector2(7.5f, 9f), new Vector2(16f, 9f), new Vector2(24.5f, 9f) };

    // An empty gem setting: a metal rim around a dark hole, with a glint
    private static void EmptySocket(ShopPixelArt.Canvas c, Vector2 at, Color rim)
    {
        Fill(c, (x, y) => { float dx = x - at.x, dy = y - at.y; return dx * dx + dy * dy <= 7.3f; }, (x, y) => rim);
        Fill(c, (x, y) => { float dx = x - at.x, dy = y - at.y; return dx * dx + dy * dy <= 2.9f; },
             (x, y) => y > at.y ? ShopPixelArt.Hex("#3a2418") : ShopPixelArt.Hex("#1e100b"));
    }

    private static void Sparkle(ShopPixelArt.Canvas c, int x, int y)
    {
        Color s = ShopPixelArt.Hex("#fffbe0");
        c.Set(x, y, Color.white);
        c.Set(x - 1, y, s); c.Set(x + 1, y, s); c.Set(x, y - 1, s); c.Set(x, y + 1, s);
    }

    // =========================================================
    // REGULAR
    // =========================================================

    // A silver band seen at an angle, with an empty gem setting on top
    private static ShopPixelArt.Canvas Ring()
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        const float cx = 16f, cy = 12f;
        Fill(c,
            (x, y) =>
            {
                float ox = (x - cx) / 11f, oy = (y - cy) / 8f, ix = (x - cx) / 7.5f, iy = (y - cy) / 4.6f;
                return ox * ox + oy * oy <= 1f && ix * ix + iy * iy > 1f;
            },
            (x, y) => y > cy + 3f ? SilverLight : y > cy - 3f ? (x < cx ? SilverLight : SilverMid) : (x < cx ? SilverMid : SilverDark));

        // The setting on top of the band (empty: a gem can be set here at a shop)
        c.Rect(13, 19, 18, 21, SilverMid);
        c.Rect(13, 21, 14, 21, SilverLight);
        EmptySocket(c, RingSockets[0], SilverMid);

        c.Outline(Ink);
        Sparkle(c, 26, 25);
        return c;
    }

    // A bone die in three-quarter view: front face, top face and right side, with pips
    private static ShopPixelArt.Canvas Dice()
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        Color front = ShopPixelArt.Hex("#e8dcc0"), top = ShopPixelArt.Hex("#f8f1df"), side = ShopPixelArt.Hex("#c4b38c");
        Color pip = ShopPixelArt.Hex("#5a2a20");
        const int y0 = 6; // bottom of the front face

        c.Rect(6, y0, 19, y0 + 13, front);
        for (int y = y0 + 14; y <= y0 + 19; y++) { c.Rect(6 + (y - y0 - 14) + 1, y, 19 + (y - y0 - 14) + 1, y, top); }
        for (int x = 20; x <= 25; x++) { c.Rect(x, y0 + (x - 20) + 1, x, y0 + 13 + (x - 20) + 1, side); }

        // Front: three pips on the diagonal; top: one; side: two
        c.Rect(8, y0 + 2, 9, y0 + 3, pip);
        c.Rect(12, y0 + 6, 13, y0 + 7, pip);
        c.Rect(16, y0 + 10, 17, y0 + 11, pip);
        c.Rect(15, y0 + 16, 16, y0 + 17, pip);
        c.Rect(21, y0 + 4, 21, y0 + 5, pip);
        c.Rect(24, y0 + 12, 24, y0 + 13, pip);

        c.Outline(Ink);
        return c;
    }

    // A round pearl with a soft sheen
    private static ShopPixelArt.Canvas Pearl()
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        const float cx = 16f, cy = 15f, r = 9.5f;
        Color edge = ShopPixelArt.Hex("#a99fbd"), body = ShopPixelArt.Hex("#e6e0ef"), lit = ShopPixelArt.Hex("#fbf8ff");
        Color pink = ShopPixelArt.Hex("#f3d6e8"), blue = ShopPixelArt.Hex("#d3e3f5");
        Fill(c, (x, y) => { float dx = x - cx, dy = y - cy; return dx * dx + dy * dy <= r * r; },
            (x, y) =>
            {
                float dl = Vector2.Distance(new Vector2(x, y), new Vector2(cx - 3.5f, cy + 3.5f)) / (r * 1.6f);
                if (dl < 0.18f) { return lit; }
                if (dl < 0.5f) { return x > cx + 1f ? pink : body; }
                if (dl < 0.78f) { return y < cy - 2f ? blue : body; }
                return edge;
            });
        c.Rect(12, 19, 13, 20, Color.white);
        c.Set(14, 20, Color.white);
        c.Outline(Ink);
        return c;
    }

    // A silver candlestick with a lit candle
    private static ShopPixelArt.Canvas Candlestick()
    {
        var c = new ShopPixelArt.Canvas(32, 32);

        // Foot (wide, narrowing up)
        Fill(c, (x, y) => y >= 2f && y <= 6f && Mathf.Abs(x - 16f) <= 9f - (y - 2f) * 1.2f,
             (x, y) => Metal(x, 7f, 25f, SilverLight, SilverMid, SilverDark));
        // Stem with a knob
        Fill(c, (x, y) => y > 6f && y <= 15f && Mathf.Abs(x - 16f) <= (Mathf.Abs(y - 10.5f) < 1.2f ? 3.5f : 1.6f),
             (x, y) => Metal(x, 12f, 20f, SilverLight, SilverMid, SilverDark));
        // Drip tray
        Fill(c, (x, y) => y > 15f && y <= 18f && Mathf.Abs(x - 16f) <= 6.5f - (18f - y),
             (x, y) => Metal(x, 9f, 23f, SilverLight, SilverMid, SilverDark));
        // Candle, wick and flame
        Fill(c, (x, y) => y > 18f && y <= 25f && Mathf.Abs(x - 16f) <= 2.6f,
             (x, y) => x < 15f ? ShopPixelArt.Hex("#fff8e4") : x < 17.5f ? ShopPixelArt.Hex("#f0e6c8") : ShopPixelArt.Hex("#d4c7a2"));
        c.Rect(13, 24, 14, 24, ShopPixelArt.Hex("#fff8e4")); // a drip
        c.Set(13, 23, ShopPixelArt.Hex("#fff8e4"));
        c.Set(16, 26, ShopPixelArt.Hex("#3a2a20"));
        Fill(c, (x, y) => { float dy = y - 28.5f, w = 2.2f * (1f - Mathf.Abs(dy) / 2.6f); return Mathf.Abs(dy) <= 2.6f && Mathf.Abs(x - 16.5f) <= w; },
             (x, y) => y < 28f ? ShopPixelArt.Hex("#ff9a2a") : ShopPixelArt.Hex("#ffe27a"));

        c.Outline(Ink);
        return c;
    }

    // =========================================================
    // GOLD
    // =========================================================

    // A stamped gold bar: sloped front face under a lighter top
    private static ShopPixelArt.Canvas Ingot()
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        // Front face
        Fill(c, (x, y) => y >= 7f && y <= 14f && Mathf.Abs(x - 16f) <= 13f - (y - 7f) * 0.5f,
             (x, y) => Metal(x, 3f, 29f, GoldMid, GoldMid, GoldDark));
        // Top face
        Fill(c, (x, y) => y > 14f && y <= 21f && Mathf.Abs(x - 16f) <= 9.5f - (y - 14f) * 0.35f,
             (x, y) => y > 19f ? ShopPixelArt.Hex("#fff3b8") : GoldLight);
        // Stamp on the top, and a bright edge between the faces
        c.Rect(13, 16, 18, 18, GoldMid);
        c.Rect(14, 17, 17, 17, GoldDark);
        c.Rect(8, 14, 23, 14, ShopPixelArt.Hex("#fff3b8"));

        c.Outline(Ink);
        Sparkle(c, 25, 24);
        return c;
    }

    // A golden goblet with wine inside and two empty gem settings
    private static ShopPixelArt.Canvas Goblet()
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        // Bowl (rounded, wider at the top)
        Fill(c, (x, y) => y >= 15f && y <= 27f && Mathf.Abs(x - 16f) <= 3.5f + 6f * Mathf.Sqrt((y - 15f) / 12f),
             (x, y) => Metal(x, 6f, 26f, GoldLight, GoldMid, GoldDark));
        // Rim: the opening seen from slightly above, with wine inside
        Fill(c, (x, y) => { float ox = (x - 16f) / 9.5f, oy = (y - 27.5f) / 2.2f; return ox * ox + oy * oy <= 1f; },
             (x, y) => ShopPixelArt.Hex("#fff3b8"));
        Fill(c, (x, y) => { float ox = (x - 16f) / 7.6f, oy = (y - 27.6f) / 1.3f; return ox * ox + oy * oy <= 1f; },
             (x, y) => x < 14f ? ShopPixelArt.Hex("#9c1f35") : ShopPixelArt.Hex("#6a1024"));
        // Stem with a knob, and the foot
        Fill(c, (x, y) => y >= 7f && y < 15f && Mathf.Abs(x - 16f) <= (Mathf.Abs(y - 11f) < 1.2f ? 3f : 1.3f),
             (x, y) => Metal(x, 13f, 19f, GoldLight, GoldMid, GoldDark));
        Fill(c, (x, y) => y >= 3f && y < 7f && Mathf.Abs(x - 16f) <= 8f - (y - 3f) * 1.4f,
             (x, y) => Metal(x, 8f, 24f, GoldLight, GoldMid, GoldDark));
        // Two empty gem settings on the bowl
        foreach (Vector2 s in GobletSockets) { EmptySocket(c, s, GoldDark); }

        c.Outline(Ink);
        Sparkle(c, 26, 22);
        return c;
    }

    // =========================================================
    // RAINBOW
    // =========================================================

    // A long feather from bottom-left to top-right, fire colours fading to gold at the tip
    private static ShopPixelArt.Canvas Feather()
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        Vector2 a = new Vector2(5f, 3f), b = new Vector2(27f, 29f);
        Vector2 axis = b - a;
        float len = axis.magnitude;
        Vector2 dir = axis / len, normal = new Vector2(-dir.y, dir.x);
        Color[] fire =
        {
            ShopPixelArt.Hex("#c8203a"), ShopPixelArt.Hex("#ee4a2a"), ShopPixelArt.Hex("#ff8a2a"),
            ShopPixelArt.Hex("#ffc23a"), ShopPixelArt.Hex("#fff07a")
        };

        Fill(c,
            (x, y) =>
            {
                Vector2 p = new Vector2(x, y) - a;
                float t = Vector2.Dot(p, dir) / len, d = Vector2.Dot(p, normal);
                if (t < 0.18f || t > 1f) { return false; }
                float w = 6f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.18f, 1f, t)), 0.7f);
                // little notches so it reads as a feather
                if (Mathf.Abs(d) > w * 0.55f && Mathf.Repeat(t * 9f + (d > 0f ? 0.5f : 0f), 1f) < 0.16f) { return false; }
                return Mathf.Abs(d) <= w;
            },
            (x, y) =>
            {
                Vector2 p = new Vector2(x, y) - a;
                float t = Mathf.InverseLerp(0.18f, 1f, Vector2.Dot(p, dir) / len);
                float d = Vector2.Dot(p, normal);
                Color col = fire[Mathf.Clamp((int)(t * fire.Length), 0, fire.Length - 1)];
                return d < 0f ? Color.Lerp(col, Color.black, 0.15f) : col;
            });

        // Quill along the middle
        c.Line(5, 3, 27, 29, ShopPixelArt.Hex("#fff4d0"));

        c.Outline(Ink);
        Sparkle(c, 8, 24);
        Sparkle(c, 25, 9);
        return c;
    }

    // A gold crown: band with three empty gem settings, three points with pearls on the tips
    private static ShopPixelArt.Canvas Crown()
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        // Points
        foreach (float px in new[] { 7f, 16f, 25f })
        {
            float baseHalf = 4.5f, top = px == 16f ? 25f : 22f;
            float cx = px;
            Fill(c, (x, y) => y >= 13f && y <= top && Mathf.Abs(x - cx) <= baseHalf * (1f - (y - 13f) / (top - 13f)) + 0.6f,
                 (x, y) => Metal(x, cx - baseHalf, cx + baseHalf, GoldLight, GoldMid, GoldDark));
            Fill(c, (x, y) => { float dx = x - cx, dy = y - (top + 1.2f); return dx * dx + dy * dy <= 2.6f; },
                 (x, y) => x < cx ? Color.white : ShopPixelArt.Hex("#dcd6ea"));
        }
        // Band
        Fill(c, (x, y) => y >= 5f && y < 13f && x >= 4f && x <= 28f,
             (x, y) => y >= 11f ? ShopPixelArt.Hex("#fff3b8") : y < 6.5f ? GoldDark : Metal(x, 4f, 28f, GoldLight, GoldMid, GoldDark));
        // Three empty gem settings on the band (the gems were pried out)
        foreach (Vector2 s in CrownSockets) { EmptySocket(c, s, GoldDark); }

        c.Outline(Ink);
        Sparkle(c, 28, 28);
        return c;
    }
}
