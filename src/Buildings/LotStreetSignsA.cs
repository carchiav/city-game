using System;
using System.Linq;
using Godot;

namespace CityGame;

// The signs over streets of San Diego County, one by one, drawn after the real ones. Everything that hangs over a lane hangs at 6 m or higher: trucks are 4.1 m tall, the wire of a streetcar is at 5.6 m.
sealed partial class Lot
{
    /// <summary>Letters that shine at night, bright enough to read and not so bright that they run into each other. Thin tubes and lamps are Glow.</summary>
    static Mat Shine(uint c, float k = 0.62f) => Pt(c).Lit(k);
    static readonly Mat Neon = Shine(0xFFF6E4), NeonCool = Shine(0xF2F6FF), NeonPink = Glow(0xFF5A78), NeonRed = Glow(0xFF4030);
    static Mat Pt(uint c) => M(Tex.Plain, c);

    // Over Coast Highway 101 at D Street. Two pale posts with white globes, a dark steel arch, a green box with white letters.
    void SgEncinitas()
    {
        float x = PostX, half = MathF.Min(3.45f, x - 1.1f); var pale = M(Tex.Concrete, 0xE2DCCD); var green = Pt(0x123C2B); var gold = Pt(0xD0A84A); var iron = Pt(0x3A332E); var white = Pt(0xEDEBE2);
        for (int s = -1; s <= 1; s += 2)
        {
            Push(s * x, 0, 0); BoxC(0, -0.4f, 0, 1.24f, 0.95f, 1.24f, pale); BoxC(0, 0.55f, 0, 1.06f, 0.16f, 1.06f, pale); BoxC(0, 0.71f, 0, 0.9f, 2.35f, 0.9f, pale); BoxC(0, 3.06f, 0, 1.08f, 0.16f, 1.08f, pale); BoxC(0, 3.22f, 0, 0.94f, 0.12f, 0.94f, pale);
            OnlyNear(() => { for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); Box(-0.31f, 0.98f, 0.44f, 0.31f, 2.84f, 0.475f, gold, Side.Open); Box(-0.26f, 1.03f, 0.46f, 0.26f, 2.79f, 0.49f, green, Side.Open); Pop(); } });
            LatheC(0, 0, 16, 8, pale, (3.34f, 0.42f), (3.46f, 0.42f), (3.54f, 0.34f), (8.35f, 0.275f), (8.42f, 0.36f), (8.52f, 0.36f), (8.58f, 0.29f), (8.86f, 0.29f), (8.94f, 0.42f), (9.06f, 0.42f), (9.12f, 0.2f), (9.2f, 0.2f)); OnlyNear(() => Cyl(0, 0, 9.05f, 9.07f, 0.42f, 0.42f, 16, pale)); Globe(0, 9.56f, 0.4f, Glow(0xFFF0D2)); Pop();
        }
        float Low(float q) => 5.95f + 1.7f * (1 - q * q / (x * x)); float High(float q) => Low(q) + 0.8f; Truss(x - 0.33f, Low, High, 0.62f, Math.Max(10, (int)(x * 2 / 0.95f)), 0.1f, iron);
        // The box of the sign: two faces 0.8 m apart, posts with flames at its corners, scrolls above and below.
        float y0 = 6.42f, y1 = 7.98f; Box(-half, y0, -0.36f, half, y1, 0.36f, green, Side.All); BothFaces(() =>
        {
            Box(-half - 0.03f, y0 - 0.02f, 0.36f, half + 0.03f, y1 + 0.02f, 0.4f, green, Side.All & ~Side.Back); Line2(new Vector2[] { new(-half + 0.13f, y0 + 0.12f), new(half - 0.13f, y0 + 0.12f), new(half - 0.13f, y1 - 0.12f), new(-half + 0.13f, y1 - 0.12f) }, 0.04f, 0.4f, 0.025f, gold, true);
            Words("ENCINITAS", 0, y0 + 0.31f, 0.95f, Roman with { Wide = 0.78f, Gap = 0.15f }, Neon, white, 0.4f, 0.09f, half * 2 - 0.6f);
            OnlyNear(() => { for (int s = -1; s <= 1; s += 2) { Line2(Curl(s * 0.3f, y1 + 0.24f, 0.2f, 90, 1.2f, -s), 0.06f, 0.34f, 0.06f, white); Line2(Curl(s * 1.02f, y1 + 0.17f, 0.13f, 90, 1.1f, -s), 0.05f, 0.34f, 0.06f, white); foreach (var (from, to) in new[] { (0.44f, 0.27f), (0.35f, 0.2f), (0.26f, 0.13f) }) Line2(new Vector2[] { new(s * 0.1f, y1 + from), new(s * 0.55f, y1 + from - 0.01f), new(s * 0.95f, y1 + to), new(s * 1.35f, y1 + to * 0.35f), new(s * 1.6f, y1 + 0.04f) }, 0.055f, 0.34f, 0.06f, white); } Plate2(new Vector2[] { new(-0.12f, y1 + 0.02f), new(0.12f, y1 + 0.02f), new(0.17f, y1 + 0.38f), new(0, y1 + 0.58f), new(-0.17f, y1 + 0.38f) }, 0.34f, 0.42f, white, white); for (int s = -1; s <= 1; s += 2) { Line2(Curl(s * (half - 0.38f), y0 - 0.19f, 0.2f, 90, 1.2f, s), 0.045f, 0.33f, 0.05f, white); Line2(new Vector2[] { new(s * (half - 0.38f), y0 + 0.0f), new(s * (half - 0.75f), y0 - 0.06f), new(s * (half - 1.15f), y0 - 0.02f) }, 0.045f, 0.33f, 0.05f, white); } });
        });
        for (int s = -1; s <= 1; s += 2) for (int z = -1; z <= 1; z += 2) { BoxC(s * (half + 0.08f), y0 - 0.12f, z * 0.38f, 0.17f, y1 - y0 + 0.32f, 0.17f, green, Side.All); LatheC(s * (half + 0.08f), z * 0.38f, 8, 4, white, (y1 + 0.2f, 0.05f), (y1 + 0.26f, 0.12f), (y1 + 0.36f, 0.12f), (y1 + 0.62f, 0.03f), (y1 + 0.72f, 0)); }
        Top = 10;
    }

    // Over Carlsbad Boulevard at Carlsbad Village Drive. A pale truss, a long blue ribbon, lanterns on the posts.
    void SgCarlsbad()
    {
        float x = PostX, half = MathF.Min(4.75f, x - 0.75f); var steel = Pt(0x2A2D2F); var cream = Pt(0xCFC4A6); var navy = Pt(0x101F45); var edge = Pt(0xF0E6C8);
        for (int s = -1; s <= 1; s += 2)
        {
            Push(s * x, 0, 0); LatheC(0, 0, 14, 6, steel, (-0.3f, 0.34f), (0.35f, 0.34f), (0.45f, 0.24f), (1.1f, 0.22f), (1.2f, 0.26f), (1.3f, 0.17f), (7.75f, 0.13f), (7.8f, 0.2f), (7.9f, 0.2f), (7.95f, 0.1f), (8.12f, 0.1f));
            LatheC(0, 0, 8, 6, Glow(0xFFE9BE), (8.12f, 0.13f), (8.55f, 0.21f)); LatheC(0, 0, 8, 6, steel, (8.55f, 0.27f), (8.6f, 0.27f), (8.82f, 0.07f), (8.95f, 0.05f), (9.05f, 0)); OnlyNear(() => { for (int k = 0; k < 4; k++) { float a = k * MathF.PI / 2 + 0.4f; Bar(new(MathF.Sin(a) * 0.14f, 8.12f, MathF.Cos(a) * 0.14f), new(MathF.Sin(a) * 0.22f, 8.56f, MathF.Cos(a) * 0.22f), 0.03f, 0.03f, steel); } }); Pop();
        }
        float Low(float q) => 6.3f + 0.35f * (1 - q * q / (x * x)); float High(float q) => Low(q) + 1.0f; Truss(x - 0.16f, Low, High, 0.7f, Math.Max(10, (int)(x * 2 / 1.1f)), 0.12f, cream);
        // The board on each side: arched above, almost level below, its ends cut in like a flag, with a golden line of light inside its edge.
        float Under(float q) => 6.2f + 0.14f * (1 - q * q / (half * half)); float Over(float q) => 7.4f + 0.36f * (1 - q * q / (half * half));
        void Flag(float grow, float z, float deep, Mat m) { float h = half - 0.35f, lo = Under(h) - grow, hi = Over(h) + grow, mid = (lo + hi) / 2; Ribbon(-h, h, 24, q => Under(q) - grow, q => Over(q) + grow, z, z + deep, m, m); for (int s = -1; s <= 1; s += 2) foreach (var (y0, y1) in new[] { (mid, hi), (lo, mid) }) { bool up = y1 == hi; float tip = half + 0.1f + grow * 1.4f, cut = half - 0.16f + grow * 0.6f; var p = up ? new Vector2[] { new(h, y0), new(cut, y0), new(tip, y1), new(h, y1) } : new Vector2[] { new(h, y0), new(tip, y0), new(cut, y1), new(h, y1) }; if (s < 0) p = p.Select(v => new Vector2(-v.X, v.Y)).Reverse().ToArray(); Plate2(p, z, z + deep, m, m); } }
        BothFaces(() =>
        {
            Flag(0.0f, 0.42f, 0.1f, navy); Flag(-0.09f, 0.5f, 0.05f, edge); Flag(-0.135f, 0.52f, 0.06f, Glow(0xFFC863)); Flag(-0.18f, 0.55f, 0.05f, navy);
            Words("CARLSBAD", 0, 6.4f, 0.86f, Roman with { Wide = 0.92f, Gap = 0.16f, Thick = 0.22f }, Neon, edge, 0.6f, 0.07f, half * 2 - 0.95f, q => (0.2f * (1 - q * q / (half * half)), -0.4f * q / (half * half)));
        });
        Top = 9;
    }

    // In the median of University Avenue off 30th Street. One post: tiles at the foot, a grey shaft with diamonds, silver flutes, a copper bracket, and a green board with a wavy edge.
    void SgNorthPark()
    {
        var orange = Pt(0xC4602A); var dark = Pt(0x15382F); var yellow = Pt(0xD79A3A); var white = Pt(0xE6E0D0); var grey = M(Tex.Concrete, 0xA9A69E); var silver = Pt(0xA9AEAF); var green = Pt(0x1F4139); var edge = Pt(0x16302A);
        void Oct(params (float y, float r, Mat m)[] p) { for (int i = 0; i + 1 < p.Length; i++) { var q = Enumerable.Range(0, 8).Select(k => { float a = (k + 0.5f) * MathF.PI / 4; return new Vector2(MathF.Sin(a), MathF.Cos(a)); }).ToArray(); for (int k = 0; k < 8; k++) { var u = q[k]; var v = q[(k + 1) % 8]; Quad(new(u.X * p[i].r, p[i].y, u.Y * p[i].r), new(v.X * p[i].r, p[i].y, v.Y * p[i].r), new(v.X * p[i + 1].r, p[i + 1].y, v.Y * p[i + 1].r), new(u.X * p[i + 1].r, p[i + 1].y, u.Y * p[i + 1].r), p[i].m); } } }
        // Tiles at the foot in upright stripes, a band of teeth above them, then gray stone with diamonds.
        Oct((-0.3f, 0.95f, grey), (0.25f, 0.95f, grey), (0.3f, 0.76f, orange), (1.12f, 0.76f, white), (1.2f, 0.76f, dark), (1.34f, 0.76f, white), (1.4f, 0.76f, orange), (1.52f, 0.76f, dark), (1.6f, 0.76f, white), (1.66f, 0.62f, grey), (2.95f, 0.56f, orange), (3.02f, 0.63f, yellow), (3.12f, 0.63f, orange), (3.2f, 0.52f, yellow), (3.3f, 0.52f, orange), (3.36f, 0.36f, silver), (3.4f, 0.3f, silver));
        OnlyNear(() => { for (int k = 0; k < 8; k++) { Push(0, 0, 0, k * 45); for (int i = 0; i < 2; i++) { float q = -0.2f + i * 0.27f; Box(q, 0.32f, 0.70f, q + 0.13f, 1.12f, 0.712f, i == 0 ? yellow : white, Side.Open); } for (int i = 0; i < 5; i++) Box(-0.27f + i * 0.12f, 1.2f, 0.70f, -0.21f + i * 0.12f, 1.34f, 0.712f, white, Side.Open); for (int i = 0; i < 6; i++) { float y = 1.78f + i * 0.2f, q = i % 2 == 0 ? 0 : 0.14f, z = 0.575f - (y - 1.66f) * 0.043f; for (int s = -1; s <= (q == 0 ? -1 : 1); s += 2) Plate2(new Vector2[] { new(s * q, y - 0.06f), new(s * q + 0.045f, y), new(s * q, y + 0.06f), new(s * q - 0.045f, y) }, z - 0.03f, z + 0.012f, Pt(0x55534E), Pt(0x55534E)); } Pop(); } });
        LatheC(0, 0, 14, 6, silver, (3.36f, 0.30f), (5.32f, 0.25f)); LatheC(0, 0, 14, 6, orange, (5.32f, 0.25f), (5.35f, 0.36f), (5.46f, 0.36f), (5.52f, 0.26f)); OnlyNear(() => { for (int k = 0; k < 12; k++) { float a = k * MathF.Tau / 12; Bar(new(MathF.Sin(a) * 0.3f, 3.4f, MathF.Cos(a) * 0.3f), new(MathF.Sin(a) * 0.25f, 5.32f, MathF.Cos(a) * 0.25f), 0.06f, 0.06f, silver.Mul(1.12f)); } });
        // The bracket opens like the head of a palm, in folds.
        float Under(float q) { float t = MathF.Abs(q) / 2.2f; return 5.5f + 0.72f * MathF.Pow(t, 0.6f) + 0.05f * MathF.Cos(q * 9); } Ribbon(-2.2f, 2.2f, 24, Under, q => 6.5f, -0.2f, 0.2f, silver, silver.Mul(0.75f)); OnlyNear(() => BothFaces(() => { for (int i = -4; i <= 4; i++) Bar(new(i * 0.05f, 5.55f, 0.2f), new(i * 0.5f, 6.45f, 0.21f), 0.05f, 0.05f, silver.Mul(1.2f)); }));
        // Nine metres of board with a scalloped rim, higher towards its ends.
        const float half = 4.45f; const float mid = 7.02f; float Edge(float q) { float e = MathF.Abs(q) / half; return e < 0.93f ? 0 : 0.30f * MathF.Pow((e - 0.93f) / 0.07f, 2); } float Lift(float q) => 0.16f * MathF.Pow(q / half, 4); float High(float q) => mid + 0.74f + Lift(q) + 0.075f * MathF.Cos(q * 3.4f) - Edge(q); float Low(float q) => mid - 0.72f + Lift(q) * 0.6f - 0.085f * MathF.Cos(q * 2.3f) + Edge(q);
        Ribbon(-half, half, 44, Low, High, -0.2f, 0.2f, edge, edge); BothFaces(() => { Ribbon(-half + 0.07f, half - 0.07f, 44, q => Low(q) + 0.07f, q => High(q) - 0.07f, 0.2f, 0.25f, green, green); Words("NORTH PARK", 0, mid - 0.5f, 1.0f, Sans with { Wide = 0.98f, Thick = 0.23f, Thin = 0.2f }, NeonCool, Pt(0x9BA6A2), 0.25f, 0.15f, half * 2 - 0.55f, q => (Lift(q), 0.64f * q * q * q / (half * half * half * half))); });
        Top = 8.4f;
    }

    /// <summary>Two tall poles that lean away from the street, and wires from them to a sign that ends at x = half, between y0 and y1.</summary>
    void Hung(float half, float y0, float y1, float tall, Mat pole, float r, Mat? cap = null)
    {
        float x = PostX, lean = MathF.Min(0.55f, Road.Half - x - 0.25f); for (int s = -1; s <= 1; s += 2) { Vector3 foot = new(s * x, -0.3f, 0), top = new(s * (x + lean), tall, 0); LatheC(s * x, 0, 12, 5, pole, (-0.3f, r * 1.9f), (0.45f, r * 1.9f), (0.55f, r * 1.1f)); Tube(foot, foot.Lerp(top, 0.5f), r, 12, pole); Tube(foot.Lerp(top, 0.5f), top, r * 0.78f, 12, pole); if (cap is { } c) LatheC(top.X, 0, 10, 5, c, (tall - 0.05f, r * 1.5f), (tall + 0.1f, r * 1.5f), (tall + 0.75f, 0.02f)); else Dome(top.X, tall, 0, r * 1.15f, 1, 8, 4, pole, -0.6f); Vector3 At(float y) => foot.Lerp(top, (y + 0.3f) / (tall + 0.3f)); var wire = Pt(0x3C4043); Bar(At(tall - 0.35f), new(s * half * 0.55f, y1, 0), 0.035f, 0.035f, wire); Bar(At((y1 + tall) / 2), new(s * half, y1 - 0.15f, 0), 0.035f, 0.035f, wire); Bar(At(y0 + 0.1f), new(s * half, y0 + 0.15f, 0), 0.035f, 0.035f, wire); }
    }
    static Vector2[] Pill(float half, float cy, float r, int n = 9) => Ring2(half - r, cy, r, r, n, -90, 180).Concat(Ring2(-half + r, cy, r, r, n, 90, 180)).ToArray();

    // Hung on cables over Adams Avenue: a turquoise capsule in a red rim, a small red board above and one below.
    void SgNormalHeights()
    {
        float half = MathF.Min(4.3f, PostX - 0.9f); var teal = Pt(0x1F8CA0); var red = Pt(0x7A1822); var deep = Pt(0x5A1219); const float cy = 7.42f; Hung(half, 6.6f, 8.1f, 11, Pt(0x8E1F26), 0.15f);
        Plate2(Pill(half, cy, 0.78f), -0.24f, 0.24f, red, deep); foreach (var (y, w, _) in new[] { (8.13f, 2.45f, 0), (6.1f, 2.45f, 1) }) { float k = MathF.Min(1, half / 4.3f); Box(-w * k, y, -0.2f, w * k, y + 0.6f, 0.2f, red, Side.All); }
        BothFaces(() => { float k = MathF.Min(1, half / 4.3f); Plate2(Pill(half - 0.11f, cy, 0.67f), 0.2f, 0.27f, teal, teal); OnlyNear(() => Line2(Pill(half - 0.17f, cy, 0.61f), 0.022f, 0.27f, 0.03f, NeonPink, true)); Words("NORMAL HEIGHTS", 0, cy - 0.42f, 0.84f, Slim with { Thick = 0.17f, Gap = 0.17f }, Neon, Pt(0x2A3034), 0.27f, 0.07f, half * 2 - 1.0f); Words("ADAMS AVENUE", 0, 8.13f + 0.13f, 0.4f, Slim with { Gap = 0.2f, Thick = 0.17f }, Neon, white2, 0.2f, 0.04f, 4.4f * k); Words("BUSINESS DISTRICT", 0, 6.1f + 0.14f, 0.38f, Slim with { Gap = 0.18f, Thick = 0.17f }, Neon, white2, 0.2f, 0.04f, 4.5f * k); }); Top = 11.2f;
    }
    static readonly Mat white2 = Pt(0xE8E4DA);

    /// <summary>An ostrich that looks along the street towards the middle: two legs, a round body, a long neck.</summary>
    void Ostrich(float x, float y, int s)
    {
        var dark = Pt(0x2A2A2C); var pale = Pt(0xD9CDB8); var skin = Pt(0xC79A84); int f = -s; for (int k = 0; k < 2; k++) { Bar(new(x + f * (k == 0 ? 0.12f : -0.14f), y, k * 0.12f - 0.06f), new(x + 0.02f * f, y + 0.72f, k * 0.12f - 0.06f), 0.05f, 0.05f, skin); }
        LoftC(10, dark, (-0.27f, x, y + 0.92f, 0.05f, 0.05f), (-0.17f, x, y + 0.93f, 0.33f, 0.21f), (0, x, y + 0.94f, 0.43f, 0.27f), (0.17f, x, y + 0.93f, 0.33f, 0.21f), (0.27f, x, y + 0.92f, 0.05f, 0.05f)); OnlyNear(() => { Dome(x - f * 0.42f, y + 0.98f, 0, 0.17f, 0.9f, 8, 5, pale, -1.3f); });
        Bar(new(x + f * 0.34f, y + 1.02f, 0), new(x + f * 0.5f, y + 1.45f, 0), 0.08f, 0.08f, pale); Bar(new(x + f * 0.5f, y + 1.42f, 0), new(x + f * 0.46f, y + 1.82f, 0), 0.065f, 0.065f, pale); Dome(x + f * 0.5f, y + 1.87f, 0, 0.095f, 0.8f, 8, 5, pale, -1.3f); Bar(new(x + f * 0.56f, y + 1.86f, 0), new(x + f * 0.74f, y + 1.83f, 0), 0.05f, 0.04f, skin);
    }

    /// <summary>A stepped figure as on old walls of Mexico: three steps up and down again.</summary>
    void Steps2(float x, float y, float w, Mat m, float z) { for (int i = 0; i < 3; i++) Box(x - w / 2 * (1 - i * 0.33f), y + i * 0.13f, z, x + w / 2 * (1 - i * 0.33f), y + (i + 1) * 0.13f, z + 0.03f, m, Side.Open); }

    // Belongs to no real place: two posts, a slim arch, and the name of the neighborhood.
    void SgOwn()
    {
        float x = PostX; string t = Road.Words.Length > 0 ? Road.Words : "MY STREET"; var steel = Pt(0x27414B); var face = Pt(0x1E5B66); var cream = Pt(0xF0E8D2); float h = 0.8f, half = Math.Clamp(SpanOf(t, Sans) * h / 2 + 0.6f, 2.2f, x - 0.7f); float Low(float q) => 6.15f + 0.9f * (1 - q * q / (x * x)); Truss(x - 0.1f, Low, q => Low(q) + 0.6f, 0.4f, Math.Max(8, (int)(x * 2 / 1.1f)), 0.07f, steel);
        for (int s = -1; s <= 1; s += 2) { LatheC(s * x, 0, 12, 6, steel, (-0.3f, 0.36f), (0.6f, 0.36f), (0.7f, 0.2f), (7.3f, 0.15f), (7.35f, 0.25f), (7.45f, 0.25f), (7.5f, 0.1f)); Globe(s * x, 7.82f, 0.3f, Glow(0xFFEBC6)); } float y = 6.3f; Box(-half, y, -0.3f, half, y + 1.3f, 0.3f, steel, Side.All); BothFaces(() => { Box(-half + 0.06f, y + 0.06f, 0.3f, half - 0.06f, y + 1.24f, 0.33f, face, Side.Open); Line2(new Vector2[] { new(-half + 0.15f, y + 0.15f), new(half - 0.15f, y + 0.15f), new(half - 0.15f, y + 1.15f), new(-half + 0.15f, y + 1.15f) }, 0.028f, 0.33f, 0.025f, cream.Lit(0.6f), true); Words(t, 0, y + 0.27f, h, Sans, Neon, cream, 0.33f, 0.07f, half * 2 - 0.7f); }); Top = 8.2f;
    }
}
