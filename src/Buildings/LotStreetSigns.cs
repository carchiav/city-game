using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What a sign has to know about its street: metres from the middle to the kerb and to the houses, half its median, and the words of one that says what the player's city says.</summary>
readonly record struct SignRoad(float Kerb, float Half, float Median, string Words)
{
    public static SignRoad Of(RoadType t, string words) => new(t.Asphalt, t.Half, t.MedianHalf, words ?? "");
}

// Letters for signs, and the parts that the signs over streets share. x runs across the street, y is the height over its middle, both faces look along it.
sealed partial class Lot
{
    /// <summary>The street this sign spans. On a card and in tests a usual one.</summary>
    internal SignRoad Road = new(8.4f, 12, 2, "");

    // ------------------------------------------------------------ letters

    /// <summary>How letters look. Thick is the width of an upright stroke, thin of a level one, both as a share of the height; serif how far a foot sticks out; wide how wide they are drawn; gap the room between them; lean for italics.</summary>
    readonly record struct Hand(float Thick, float Thin, float Serif = 0, float Wide = 1, float Gap = 0.16f, float Lean = 0);
    static readonly Hand Roman = new(0.20f, 0.085f, 0.085f, 0.88f, 0.17f), Sans = new(0.19f, 0.17f, 0, 0.92f, 0.13f), Slim = new(0.15f, 0.135f, 0, 0.72f, 0.12f), Fine = new(0.095f, 0.09f, 0, 0.8f, 0.2f), Script = new(0.13f, 0.075f, 0, 0.95f, 0.10f, 0.28f);

    /// <summary>One stroke along the middle of a letter. How: 0 as thick as its direction says, 1 thick, 2 thin. x and y from 0 to 1 inside the letter.</summary>
    readonly record struct Pen(Vector2[] P, byte How);
    static readonly Dictionary<char, (float w, Pen[] s)> Font = MakeFont();
    static Dictionary<char, (float w, Pen[] s)> MakeFont()
    {
        static Vector2[] L(params float[] v) { var p = new Vector2[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new(v[i * 2], v[i * 2 + 1]); return p; }
        static Pen S(params float[] v) => new(L(v), 0); static Pen K(params float[] v) => new(L(v), 1); static Pen T(params float[] v) => new(L(v), 2);
        static Vector2[] A(float cx, float cy, float rx, float ry, float a0, float a1, int n) { var p = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { float a = Mathf.DegToRad(Mathf.Lerp(a0, a1, (float)i / n)); p[i] = new(cx + MathF.Cos(a) * rx, cy + MathF.Sin(a) * ry); } return p; }
        static Pen J(params Vector2[][] parts) => new(parts.SelectMany(x => x).ToArray(), 0); var up = S(0, 0, 0, 1); var o = J(A(0.5f, 0.5f, 0.5f, 0.5f, 90, 450, 20)); var low = J(A(0.5f, 0.3f, 0.5f, 0.3f, 90, 450, 14));
        return new()
        {
            ['A'] = (0.84f, new[] { T(0, 0, 0.5f, 1), K(0.5f, 1, 1, 0), S(0.19f, 0.32f, 0.81f, 0.32f) }), ['B'] = (0.66f, new[] { up, J(L(0, 1), A(0.5f, 0.765f, 0.42f, 0.235f, 90, -90, 9), L(0, 0.53f)), J(L(0, 0.53f), A(0.52f, 0.265f, 0.48f, 0.265f, 90, -90, 10), L(0, 0)) }),
            ['C'] = (0.78f, new[] { J(A(0.5f, 0.5f, 0.5f, 0.5f, 46, 314, 16)) }), ['D'] = (0.77f, new[] { up, J(L(0, 1), A(0.42f, 0.5f, 0.58f, 0.5f, 90, -90, 13), L(0, 0)) }), ['E'] = (0.58f, new[] { up, S(0, 1, 1, 1), S(0, 0.52f, 0.84f, 0.52f), S(0, 0, 1, 0) }), ['F'] = (0.56f, new[] { up, S(0, 1, 1, 1), S(0, 0.5f, 0.82f, 0.5f) }),
            ['G'] = (0.82f, new[] { J(A(0.5f, 0.5f, 0.5f, 0.5f, 46, 316, 16), L(0.97f, 0.24f, 0.97f, 0.46f)), S(0.56f, 0.46f, 0.97f, 0.46f) }), ['H'] = (0.76f, new[] { up, S(1, 0, 1, 1), S(0, 0.52f, 1, 0.52f) }), ['I'] = (0, new[] { S(0.5f, 0, 0.5f, 1) }), ['J'] = (0.52f, new[] { J(L(1, 1), A(0.5f, 0.3f, 0.5f, 0.3f, 0, -165, 9)) }),
            ['K'] = (0.74f, new[] { up, T(0.98f, 1, 0.02f, 0.38f), K(0.3f, 0.58f, 1, 0) }), ['L'] = (0.56f, new[] { up, S(0, 0, 1, 0) }), ['M'] = (0.96f, new[] { T(0, 0, 0, 1), K(0, 1, 0.5f, 0.1f), T(0.5f, 0.1f, 1, 1), K(1, 1, 1, 0) }), ['N'] = (0.78f, new[] { T(0, 0, 0, 1), K(0, 1, 1, 0), T(1, 0, 1, 1) }),
            ['O'] = (0.86f, new[] { o }), ['P'] = (0.64f, new[] { up, J(L(0, 1), A(0.5f, 0.73f, 0.5f, 0.27f, 90, -90, 10), L(0, 0.46f)) }), ['Q'] = (0.86f, new[] { o, K(0.58f, 0.28f, 1.04f, -0.06f) }), ['R'] = (0.72f, new[] { up, J(L(0, 1), A(0.46f, 0.75f, 0.46f, 0.25f, 90, -90, 10), L(0, 0.5f)), K(0.42f, 0.5f, 1, 0) }),
            ['S'] = (0.62f, new[] { J(A(0.5f, 0.755f, 0.46f, 0.245f, 38, 248, 11), A(0.5f, 0.255f, 0.5f, 0.255f, 68, -148, 11)) }), ['T'] = (0.80f, new[] { S(0.5f, 0, 0.5f, 1), S(0, 1, 1, 1) }), ['U'] = (0.76f, new[] { K(0, 1, 0, 0.34f), J(A(0.5f, 0.34f, 0.5f, 0.34f, 180, 360, 11)), T(1, 0.34f, 1, 1) }),
            ['V'] = (0.80f, new[] { K(0, 1, 0.5f, 0), T(0.5f, 0, 1, 1) }), ['W'] = (1.14f, new[] { K(0, 1, 0.26f, 0), T(0.26f, 0, 0.5f, 0.92f), K(0.5f, 0.92f, 0.74f, 0), T(0.74f, 0, 1, 1) }), ['X'] = (0.76f, new[] { K(0, 1, 1, 0), T(0, 0, 1, 1) }), ['Y'] = (0.78f, new[] { K(0, 1, 0.5f, 0.45f), T(1, 1, 0.5f, 0.45f), S(0.5f, 0.45f, 0.5f, 0) }), ['Z'] = (0.66f, new[] { S(0, 1, 1, 1), K(1, 1, 0, 0), S(0, 0, 1, 0) }),
            ['0'] = (0.62f, new[] { o }), ['1'] = (0.3f, new[] { S(0.8f, 0, 0.8f, 1), T(0.8f, 1, 0, 0.78f) }), ['2'] = (0.6f, new[] { J(A(0.5f, 0.72f, 0.5f, 0.28f, 160, -20, 9), L(0, 0)), S(0, 0, 1, 0) }), ['3'] = (0.6f, new[] { J(A(0.48f, 0.76f, 0.44f, 0.24f, 150, -90, 9), A(0.5f, 0.27f, 0.5f, 0.27f, 90, -150, 10)) }), ['4'] = (0.64f, new[] { T(0.75f, 1, 0, 0.28f), S(0, 0.28f, 1, 0.28f), S(0.75f, 0, 0.75f, 1) }),
            ['5'] = (0.6f, new[] { S(0.95f, 1, 0.12f, 1), J(L(0.12f, 1, 0.05f, 0.5f), A(0.48f, 0.32f, 0.52f, 0.32f, 125, -145, 11)) }), ['6'] = (0.62f, new[] { J(L(0.85f, 1), A(0.7f, 0.42f, 0.7f, 0.5f, 120, 175, 4)), J(A(0.5f, 0.3f, 0.5f, 0.3f, 90, 450, 14)) }), ['7'] = (0.6f, new[] { S(0, 1, 1, 1), K(1, 1, 0.3f, 0) }), ['8'] = (0.62f, new[] { J(A(0.5f, 0.76f, 0.43f, 0.24f, 90, 450, 14)), J(A(0.5f, 0.26f, 0.5f, 0.26f, 90, 450, 14)) }), ['9'] = (0.62f, new[] { J(A(0.5f, 0.7f, 0.5f, 0.3f, 90, 450, 14)), J(A(0.3f, 0.58f, 0.7f, 0.5f, -5, -60, 4), L(0.15f, 0)) }),
            ['-'] = (0.36f, new[] { S(0, 0.45f, 1, 0.45f) }), ['.'] = (0, new[] { S(0.5f, 0, 0.5f, 0.05f) }), ['\''] = (0, new[] { S(0.5f, 0.75f, 0.5f, 1) }), ['&'] = (0.8f, new[] { J(L(1, 0, 0.2f, 0.7f), A(0.42f, 0.8f, 0.24f, 0.2f, 200, -40, 8), L(0.1f, 0.4f), A(0.42f, 0.24f, 0.4f, 0.24f, 160, 350, 9), L(1, 0.42f)) }),
            // small ones, for handwriting
            ['f'] = (0.36f, new[] { J(A(0.75f, 0.8f, 0.4f, 0.2f, 60, 180, 6), L(0.35f, -0.3f)), S(0, 0.6f, 0.95f, 0.6f) }), 
            ['a'] = (0.56f, new[] { low, S(1, 0.6f, 1, 0.1f, 1.3f, 0) }), ['e'] = (0.5f, new[] { J(L(0.04f, 0.3f), A(0.5f, 0.3f, 0.5f, 0.3f, 0, 300, 13), L(1.25f, 0.12f)) }), ['h'] = (0.52f, new[] { up, J(L(0, 0.34f), A(0.5f, 0.36f, 0.5f, 0.24f, 170, 0, 7), L(1, 0.1f, 1.3f, 0)) }), ['i'] = (0.04f, new[] { S(0.5f, 0.6f, 0.5f, 0.1f), S(0.5f, 0.8f, 0.5f, 0.88f) }), ['l'] = (0.04f, new[] { S(0.5f, 1, 0.5f, 0) }), ['m'] = (0.92f, new[] { S(0, 0, 0, 0.6f), J(L(0, 0.34f), A(0.25f, 0.38f, 0.25f, 0.22f, 170, 0, 6), L(0.5f, 0)), J(L(0.5f, 0.34f), A(0.75f, 0.38f, 0.25f, 0.22f, 170, 0, 6), L(1, 0.1f, 1.2f, 0)) }),
            ['n'] = (0.52f, new[] { S(0, 0, 0, 0.6f), J(L(0, 0.34f), A(0.5f, 0.36f, 0.5f, 0.24f, 170, 0, 7), L(1, 0.1f, 1.3f, 0)) }), ['o'] = (0.54f, new[] { low }), ['p'] = (0.54f, new[] { S(0, 0.6f, 0, -0.36f), low }), ['r'] = (0.36f, new[] { S(0, 0, 0, 0.6f), J(L(0, 0.36f), A(0.6f, 0.34f, 0.6f, 0.26f, 170, 60, 5)) }), ['s'] = (0.42f, new[] { J(A(0.5f, 0.45f, 0.46f, 0.15f, 40, 248, 8), A(0.5f, 0.155f, 0.5f, 0.155f, 68, -148, 8)) }),
            ['t'] = (0.36f, new[] { S(0.4f, 0.95f, 0.4f, 0.12f, 1, 0), S(0, 0.62f, 1, 0.62f) }), ['u'] = (0.52f, new[] { J(L(0, 0.6f), A(0.5f, 0.24f, 0.5f, 0.24f, 180, 360, 7)), S(1, 0.6f, 1, 0.1f, 1.3f, 0) }), ['w'] = (0.8f, new[] { S(0, 0.6f, 0.25f, 0), S(0.25f, 0, 0.5f, 0.55f), S(0.5f, 0.55f, 0.75f, 0), S(0.75f, 0, 1, 0.6f) }),
        };
    }
    const float Blank = 0.36f;
    const int Rows = 9; static readonly System.Collections.Concurrent.ConcurrentDictionary<(char, Hand), (float w, float[] l, float[] r)> _sides = new(); /* models are made on several threads at once */
    static float BoxOf(char c, Hand f) => c == ' ' ? Blank * f.Wide : Font.TryGetValue(c, out var g) ? (c == 'T' && f.Serif > 0 ? 1.28f : 1) * g.w * f.Wide + f.Thick : 0; /* the bar of a T with feet has to be much wider than its foot, or it reads as an I */
    /// <summary>How wide a letter is, and in each of nine rows from the foot up how far its ink stays away from both sides of its box.</summary>
    static (float w, float[] l, float[] r) Sides(char c, Hand f)
    {
        if (_sides.TryGetValue((c, f), out var have)) return have; float w = BoxOf(c, f); var l = new float[Rows]; var r = new float[Rows]; Array.Fill(l, 9f); Array.Fill(r, 9f);
        if (c != ' ' && Font.TryGetValue(c, out var g)) foreach (var pen in g.s) for (int i = 0; i + 1 < pen.P.Length; i++)
        {
            Vector2 a = pen.P[i], b = pen.P[i + 1], d = b - a; float up = MathF.Abs(d.Y) / MathF.Max(0.01f, d.Length()), half = Mathf.Lerp(0.02f, (pen.How == 2 ? f.Thin : f.Thick) / 2, up); for (int k = 0; k <= 8; k++) { var p = a + d * k / 8; float x = f.Thick / 2 + p.X * (w - f.Thick), more = f.Serif > 0 && up > 0.4f && (p.Y < 0.06f || p.Y > 0.94f) && !(c is 'A' && p.Y > 0.5f || c is 'V' or 'W' && p.Y < 0.5f) ? c == 'T' && p.Y < 0.5f ? f.Serif * 0.3f : f.Serif : 0; int j = Math.Clamp((int)(p.Y * Rows), 0, Rows - 1); l[j] = MathF.Min(l[j], x - half - more); r[j] = MathF.Min(r[j], w - x - half - more); }
        }
        if (f.Serif > 0) { if (c is 'C' or 'G' or 'S') { for (int i = 5; i < 8; i++) r[i] = MathF.Min(r[i], 0.02f); if (c == 'S') l[1] = l[2] = MathF.Min(l[1], 0.02f); } else if (c is 'E' or 'F' or 'T' or 'Z') { r[7] = MathF.Min(r[7], 0.02f); if (c == 'T') l[7] = r[7]; } if (c is 'C' or 'E' or 'L' or 'Z') r[1] = MathF.Min(r[1], 0.02f); }
        if (_sides.Count > 4000) _sides.Clear(); return _sides[(c, f)] = (w, l, r);
    }
    /// <summary>From the end of one letter's box to the start of the next, so that the room between their inks looks the same for every pair.</summary>
    static float Kern(char a, char b, Hand f)
    {
        if (a == ' ' || b == ' ') return f.Gap; var p = Sides(a, f); var q = Sides(b, f); float want = f.Gap + f.Serif * 1.15f, lo = -0.3f, hi = 0.6f; for (int t = 0; t < 12; t++) { float s = (lo + hi) / 2, sum = 0, min = 9; for (int i = 0; i < Rows; i++) { float d = p.r[i] + q.l[i] + s; min = MathF.Min(min, d); sum += MathF.Min(d, want * 1.7f); } if (sum / Rows < want || min < f.Gap * 0.62f) lo = s; else hi = s; } return a == '\'' || b == '\'' ? MathF.Max(hi, f.Gap * 0.3f) : hi; /* nothing slips under an apostrophe */
    }
    static float SpanOf(string t, Hand f) { float w = 0; for (int i = 0; i < t.Length; i++) w += BoxOf(t[i], f) + (i + 1 < t.Length ? Kern(t[i], t[i + 1], f) : 0); return w; }

    /// <summary>The same letters once more, for an outline behind them or a neon tube along their middle: how wide its line is (Add: so much wider than the letter), and how far out it lies.</summary>
    readonly record struct Trace(float Width, bool Add, Mat Is, float Out);
    /// <summary>Words in the plane z, from the middle cx. h is the height of a capital, most the room there is: longer words get narrower. deep: how far the letters stand out. bend: where a spot x along the line lies when the line is an arch, and how steep it is there.</summary>
    void Words(string t, float cx, float y, float h, Hand f, Mat face, Mat side, float z, float deep, float most = 0, Func<float, (float y, float slope)> bend = null, params Trace[] more)
    {
        float w = SpanOf(t, f) * h; if (most > 0 && w > most) { f = f with { Wide = f.Wide * most / w, Gap = f.Gap * most / w, Thick = f.Thick * MathF.Max(0.6f, most / w) }; w = SpanOf(t, f) * h; if (w > most) { h *= most / w; w = most; } } float x = cx - w / 2;
        for (int ch = 0; ch < t.Length; ch++)
        {
            char c = t[ch]; float cw = BoxOf(c, f); if (c != ' ' && cw > 0)
            {
                var (up, slope) = bend?.Invoke(x + cw * h / 2) ?? (0, 0); Push(new Transform3D(new Basis(Vector3.Back, MathF.Atan(slope)), new Vector3(x + cw * h / 2, y + up, z))); foreach (var m in more) { var was = (face, deep); (face, deep) = (m.Is, m.Out); var lod = To; To &= Lod.Near; if (To != 0) foreach (var p in Font[c].s) Draw(p, cw, c, m); To = lod; (face, deep) = was; } foreach (var p in Font[c].s) Draw(p, cw, c, null); Pop();
            }
            x += (cw + (ch + 1 < t.Length ? Kern(c, t[ch + 1], f) : 0)) * h;
        }
        void Draw(Pen pen, float cw, char c, Trace? tr)
        {
            // Inside its box a letter keeps half a stroke away from the sides, so that all are equally tall; open ends go on to the edge.
            float ix = f.Thick / 2, iy = f.Thin / 2; int n = pen.P.Length; var q = new Vector2[n]; for (int i = 0; i < n; i++) { var a = pen.P[i]; q[i] = new(ix + a.X * (cw - 2 * ix), iy + a.Y * (1 - 2 * iy)); }
            bool loop = n > 3 && pen.P[0].DistanceTo(pen.P[n - 1]) < 0.001f; float more1 = tr is { Add: true } q1 ? q1.Width : 0; float Fat(Vector2 d) => tr is { Add: false } q2 ? q2.Width : Fat2(d) + more1; float Fat2(Vector2 d) { float v = MathF.Abs(d.Y); return pen.How == 1 ? f.Thick : pen.How == 2 ? f.Thick < f.Thin * 1.5f ? f.Thick : f.Thin * 1.15f : Mathf.Lerp(f.Thin, f.Thick, v * v * (3 - 2 * v)); }
            if (!loop) for (int e = 0; e < 2; e++) { int i = e == 0 ? 0 : n - 1, j = e == 0 ? 1 : n - 2; var d = (q[i] - q[j]).Normalized(); float py = pen.P[i].Y; if (MathF.Abs(d.Y) > 0.4f && (py < 0.001f && d.Y < 0 || py > 0.999f && d.Y > 0)) q[i] += d * (tr is { Add: false } ? -f.Thin * 0.25f : iy + more1 / 2) / MathF.Abs(d.Y); }
            Vector3 V(Vector2 p, float d) => new((p.X - cw / 2 + f.Lean * (p.Y - 0.4f)) * h, p.Y * h, d); Vector2 A = default, B = default;
            for (int i = 0; i < n; i++)
            {
                var d0 = i > 0 ? (q[i] - q[i - 1]).Normalized() : loop ? (q[0] - q[n - 2]).Normalized() : (q[1] - q[0]).Normalized(); var d1 = i < n - 1 ? (q[i + 1] - q[i]).Normalized() : loop ? (q[1] - q[0]).Normalized() : d0;
                var s = new Vector2(-(d0.Y + d1.Y), d0.X + d1.X); s *= Fat((d0 + d1).Normalized()) / MathF.Max(0.9f, s.LengthSquared()); var a = q[i] - s; var b = q[i] + s;
                // The foot of an upright or slanted stroke is cut level, not square to it.
                if (!loop && (i == 0 || i == n - 1) && MathF.Abs(d0.Y) > 0.4f && (pen.P[i].Y < 0.001f || pen.P[i].Y > 0.999f)) { a.X += d0.X / d0.Y * (q[i].Y - a.Y); a.Y = q[i].Y; b.X += d0.X / d0.Y * (q[i].Y - b.Y); b.Y = q[i].Y; if (f.Lean == 0 && f.Thick > 0.15f) { a.X = Math.Clamp(a.X, -more1 / 2, cw + more1 / 2); b.X = Math.Clamp(b.X, -more1 / 2, cw + more1 / 2); } }
                if (i > 0) { Quad(V(A, deep), V(a, deep), V(b, deep), V(B, deep), face); if (deep > 0.02f && tr == null) { var lod = To; To &= Lod.Near; Quad(V(A, 0), V(a, 0), V(a, deep), V(A, deep), side); Quad(V(b, 0), V(B, 0), V(B, deep), V(b, deep), side); if (!loop) { if (i == 1) Quad(V(B, 0), V(A, 0), V(A, deep), V(B, deep), side); if (i == n - 1) Quad(V(a, 0), V(b, 0), V(b, deep), V(a, deep), side); } To = lod; } } A = a; B = b;
            }
            if (f.Serif <= 0 || tr is { Add: false }) return; void Bar2(float x0, float x1, float y0, float y1) { x0 -= more1 / 2; x1 += more1 / 2; y0 -= more1 / 2; y1 += more1 / 2; Quad(V(new(x0, y0), deep), V(new(x1, y0), deep), V(new(x1, y1), deep), V(new(x0, y1), deep), face); if (deep <= 0.02f || tr != null) return; var lod = To; To &= Lod.Near; Quad(V(new(x0, y1), deep), V(new(x1, y1), deep), V(new(x1, y1), 0), V(new(x0, y1), 0), side); Quad(V(new(x0, y0), 0), V(new(x1, y0), 0), V(new(x1, y0), deep), V(new(x0, y0), deep), side); To = lod; }
            if (loop) return; for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : n - 1, j = e == 0 ? 1 : n - 2; var p = pen.P[i]; var d = (q[i] - q[j]).Normalized(); float half = (pen.How == 2 ? f.Thin * 1.15f : f.Thick) / 2 / MathF.Max(0.6f, MathF.Abs(d.Y)); bool end = p.Y < 0.001f || p.Y > 0.999f;
                if (MathF.Abs(d.Y) > 0.4f && end && !(c is 'A' or 'M' or 'N' && p.Y > 0.999f && p.X > 0.001f && p.X < 0.999f) && !(c is 'V' or 'W' or 'N' && p.Y < 0.001f && p.X > 0.001f && (c != 'N' || pen.How == 1)) && !(c == 'M' && p.Y > 0.999f && pen.How == 1 && i == 0 && p.X < 0.001f)) { float y0 = p.Y > 0.5f ? 1 - f.Thin * 0.8f : 0; float foot = c == 'T' ? f.Serif * 0.3f : f.Serif; Bar2(q[i].X - half - foot, q[i].X + half + foot, y0, y0 + f.Thin * 0.8f); }
                else if (MathF.Abs(d.X) > 0.95f && (p.X > 0.7f || c == 'T') && c is 'E' or 'F' or 'L' or 'T' or 'Z' && MathF.Abs(d.X) > 0.95f) { float tall = 0.24f, y0 = p.Y > 0.9f ? 1 - tall : p.Y < 0.1f ? 0 : p.Y - tall * 0.42f; float x1 = q[i].X + (d.X > 0 ? 0 : f.Thin); Bar2(x1 - f.Thin, x1, y0, y0 + (p.Y is > 0.1f and < 0.9f ? tall * 0.8f : tall)); }
                else if (c is 'C' or 'G' or 'S' && !(c == 'G' && p.X > 0.9f)) { float sg = p.Y > 0.5f ? 1 : -1, x0 = q[i].X - (p.X > 0.5f ? 0 : f.Thin); Bar2(x0, x0 + f.Thin, sg > 0 ? q[i].Y - 0.12f : 0.02f, sg > 0 ? 0.98f : q[i].Y + 0.12f); }
            }
        }
    }

    // ------------------------------------------------------------ parts

    void OnlyNear(Action a) { var l = To; To &= Lod.Near; if (To != 0) a(); To = l; }
    void OnlyFar(Action a) { var l = To; To &= Lod.Far; if (To != 0) a(); To = l; }
    void BothFaces(Action a) { for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); a(); Pop(); } }
    /// <summary>A board that may bend and have a wavy edge: lower and upper edge as heights over x, both faces, and the rim.</summary>
    void Ribbon(float x0, float x1, int n, Func<float, float> low, Func<float, float> high, float z0, float z1, Mat face, Mat rim)
    {
        for (int l = 0; l < 2; l++)
        {
            var was = To; To &= (Lod)(1 << l); if (To != 0) { int m = l == 0 ? n : Math.Max(1, n / 3); for (int i = 0; i < m; i++) { float a = Mathf.Lerp(x0, x1, i / (float)m), b = Mathf.Lerp(x0, x1, (i + 1) / (float)m), la = low(a), lb = low(b), ha = high(a), hb = high(b); Quad(new(a, la, z1), new(b, lb, z1), new(b, hb, z1), new(a, ha, z1), face); Quad(new(b, lb, z0), new(a, la, z0), new(a, ha, z0), new(b, hb, z0), face); Quad(new(a, ha, z1), new(b, hb, z1), new(b, hb, z0), new(a, ha, z0), rim); Quad(new(a, la, z0), new(b, lb, z0), new(b, lb, z1), new(a, la, z1), rim); } Quad(new(x1, low(x1), z1), new(x1, low(x1), z0), new(x1, high(x1), z0), new(x1, high(x1), z1), rim); Quad(new(x0, low(x0), z0), new(x0, low(x0), z1), new(x0, high(x0), z1), new(x0, high(x0), z0), rim); } To = was;
        }
    }
    /// <summary>A strip that stands out from a board along a line: frames, neon tubes, scrolls.</summary>
    void Line2(Vector2[] p, float w, float z, float deep, Mat m, bool loop = false)
    {
        int n = p.Length; Vector2 A = default, B = default; for (int k = 0; k <= (loop ? n : n - 1); k++)
        {
            int i = k % n; var d0 = k > 0 || loop ? (p[i] - p[(i + n - 1) % n]).Normalized() : (p[1] - p[0]).Normalized(); var d1 = k < n - 1 || loop ? (p[(i + 1) % n] - p[i]).Normalized() : d0; var s = new Vector2(-(d0.Y + d1.Y), d0.X + d1.X); s *= w / MathF.Max(1, s.LengthSquared()); var a = p[i] - s; var b = p[i] + s;
            if (k > 0) { Vector3 V(Vector2 q, float d) => new(q.X, q.Y, z + d); Quad(V(A, deep), V(a, deep), V(b, deep), V(B, deep), m); if (deep > 0.02f) { var l = To; To &= Lod.Near; Quad(V(A, 0), V(a, 0), V(a, deep), V(A, deep), m); Quad(V(b, 0), V(B, 0), V(B, deep), V(b, deep), m); To = l; } } A = a; B = b;
        }
    }
    static Vector2[] Ring2(float cx, float cy, float rx, float ry, int n, float a0 = 0, float sweep = 360) { bool full = sweep >= 360; var p = new Vector2[full ? n : n + 1]; for (int i = 0; i < p.Length; i++) { float a = Mathf.DegToRad(a0 + sweep * i / n); p[i] = new(cx + MathF.Cos(a) * rx, cy + MathF.Sin(a) * ry); } return p; }
    /// <summary>A scroll: a spiral of so many turns around c, that starts r away in the direction a0. turn: 1 against the clock, -1 with it.</summary>
    static Vector2[] Curl(float cx, float cy, float r, float a0, float turns, float turn, int n = 18) { var p = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { float t = i / (float)n, a = Mathf.DegToRad(a0 + 360 * turns * t * turn), q = r * (1 - 0.82f * t); p[i] = new(cx + MathF.Cos(a) * q, cy + MathF.Sin(a) * q); } return p; }
    /// <summary>A smooth line through these points: three pieces between two of them.</summary>
    static Vector2[] Flow(params float[] v) { int n = v.Length / 2; Vector2 P(int i) { i = Math.Clamp(i, 0, n - 1); return new(v[i * 2], v[i * 2 + 1]); } var o = new List<Vector2> { P(0) }; for (int i = 0; i + 1 < n; i++) for (int k = 1; k <= 3; k++) o.Add(P(i).CubicInterpolate(P(i + 1), P(i - 1), P(i + 2), k / 3f)); return o.ToArray(); }
    /// <summary>A flat plate with any convex outline between z0 and z1, seen from both sides.</summary>
    void Plate2(Vector2[] p, float z0, float z1, Mat face, Mat rim) { int n = p.Length; var a = new Vector3[n]; var b = new Vector3[n]; for (int i = 0; i < n; i++) { a[i] = new(p[i].X, p[i].Y, z1); b[n - 1 - i] = new(p[i].X, p[i].Y, z0); } Poly(a, face); Poly(b, face); OnlyNear(() => { for (int i = 0; i < n; i++) { var u = p[i]; var v = p[(i + 1) % n]; Quad(new(u.X, u.Y, z0), new(v.X, v.Y, z0), new(v.X, v.Y, z1), new(u.X, u.Y, z1), rim); } }); }
    /// <summary>An arched truss of thin bars from -x to x: four chords and the zigzag between them. low and high are the heights of the chords.</summary>
    void Truss(float x, Func<float, float> low, Func<float, float> high, float deep, int bays, float bar, Mat m, bool cross = false)
    {
        for (int l = 0; l < 2; l++)
        {
            var was = To; To &= (Lod)(1 << l); if (To == 0) { To = was; continue; } int n = l == 0 ? bays : Math.Max(4, bays / 3); float w = l == 0 ? bar : bar * 1.7f, thin = w * 0.72f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(-x, x, i / (float)n), b = Mathf.Lerp(-x, x, (i + 1) / (float)n), mid = (a + b) / 2;
                for (int s = -1; s <= 1; s += 2) { float z = s * deep / 2; Vector3 la = new(a, low(a), z), lb = new(b, low(b), z), ha = new(a, high(a), z), hb = new(b, high(b), z); Bar(la, lb, w, w, m); Bar(ha, hb, w, w, m); if (cross) { Bar(la, hb, thin, thin, m); if (l == 0) Bar(ha, lb, thin, thin, m); } else { var top = new Vector3(mid, high(mid), z); Bar(la, top, thin, thin, m); Bar(top, lb, thin, thin, m); } if (l == 0) Bar(la, ha, thin, thin, m); }
                if (l == 0) { Bar(new(a, low(a), -deep / 2), new(a, low(a), deep / 2), thin, thin, m); Bar(new(a, high(a), -deep / 2), new(a, high(a), deep / 2), thin, thin, m); Bar(new(a, high(a), -deep / 2), new(b, high(b), deep / 2), thin, thin, m); }
            }
            To = was;
        }
    }
    void Globe(float x, float y, float r, Mat m, float z = 0) { Dome(x, y, z, r, 1, 12, 8, m, -1.35f); }
    /// <summary>Where the posts stand: on the sidewalk, close to the kerb, clear of parked cars and of people walking.</summary>
    float PostX => Math.Min(Road.Kerb + 0.75f, Road.Half - 0.9f);

    void OverStreet()
    {
        Rigid(0, 0); switch (S.Look)
        {
            case Look.SgEncinitas: SgEncinitas(); break; case Look.SgCarlsbad: SgCarlsbad(); break; case Look.SgNorthPark: SgNorthPark(); break; case Look.SgNormalHeights: SgNormalHeights(); break; case Look.SgHillcrest: SgHillcrest(); break; case Look.SgKensington: SgKensington(); break; case Look.SgUniversity: SgUniversity(); break; case Look.SgGaslamp: SgGaslamp(); break; case Look.SgLittleItaly: SgLittleItaly(); break; case Look.SgBoulevard: SgBoulevard(); break;
            case Look.SgBarrio: SgBarrio(); break; case Look.SgOldTown: SgOldTown(); break; case Look.SgConvoy: SgConvoy(); break; case Look.SgEscondido: SgEscondido(); break; case Look.SgThirdAvenue: SgThirdAvenue(); break; case Look.SgElCajon: SgElCajon(); break; case Look.SgLaMesa: SgLaMesa(); break; case Look.SgVista: SgVista(); break; case Look.SgPointLoma: SgPointLoma(); break; default: SgOwn(); break;
        }
    }
}
