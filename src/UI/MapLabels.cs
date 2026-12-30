using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Names on the web map: streets along their course, neighborhoods in spaced capitals, places with a round icon. Everything is
/// drawn by one control. What may show is chosen a few times a second, most important first, and whatever is on screen already
/// goes before a newcomer of the same rank; between two choices the names only move with the ground, so nothing flickers.
/// </summary>
public sealed partial class MapLabels : Control
{
    enum What : byte { Hood, Shield, Street, Place, Stop }

    /// <summary>One name at one place. Max is the scale in metres per interface unit above which it is left out.</summary>
    sealed class Tag
    {
        public What What; public string Text; public int Key, Rank, Pic; public Vector3 P; public float High, Min, Max, Size; public Color Ink; public Chain Way; public float S; public bool Rails;
        // what is on screen
        public bool On, Was, Flip; public ulong Since; public float A; public sbyte Side; /* 3: only the symbol, there was no room for the name */ /// <summary>Lines that call at this stop besides the first, and whether they are streetcars.</summary>
        public List<Color> More; public bool Tram;
        // finished text, made the first time it is needed
        public TextLine One, Two; public float Wide, Tall, Up, Pace;
    }
    /// <summary>A street from end to end, as points on the ground with the distance from its beginning.</summary>
    sealed class Chain { public Vector3[] P; public float[] C; public float Length => C[^1]; }

    /// <summary>The camera as plain numbers, so placing thousands of names costs nothing.</summary>
    struct Eye
    {
        public Vector3 O, R, U, F; public float K, W, H;
        public static Eye From(Camera3D c, Vector2 size) { var b = c.GlobalBasis; return new Eye { O = c.GlobalPosition, R = b.X, U = b.Y, F = -b.Z, W = size.X, H = size.Y, K = size.Y / 2 / MathF.Tan(Mathf.DegToRad(c.Fov) / 2) }; }
        public readonly bool See(Vector3 p, out Vector2 s, out float mpu) { var d = p - O; float z = d.Dot(F); if (z < 1) { s = default; mpu = 1e9f; return false; } float k = K / z; s = new Vector2(W / 2 + d.Dot(R) * k, H / 2 - d.Dot(U) * k); mpu = 1 / k; return true; }
    }

    static readonly Color Halo = new(1, 1, 1, 0.92f), Grey = new(0.36f, 0.38f, 0.41f), Hoods = new(0.38f, 0.40f, 0.45f);
    Game _g; MapLabels _of; List<Tag> _tags = new(); readonly List<Tag> _shown = new(); readonly List<(float score, Tag t)> _ask = new(); readonly List<Rect2> _boxes = new(); readonly Dictionary<(int, int), List<int>> _grid = new(); readonly List<Vector2> _path = new(), _back = new(); readonly Dictionary<string, List<Vector2>> _same = new();
    Font _font, _bold, _caps; Transform3D _cam; float _wait, _rise = 1, _far; byte[] _high; ulong _now; static int HN => W.Tiles * 512; bool _moved = true, _asked = true; (int, int, int, int) _made = (-1, -1, -1, -1); double _again; Vector2 _size; public bool Stops; public float Rise { set { if (value != _rise) { _rise = value; _moved = _asked = true; } } }

    public MapLabels() { }
    public MapLabels(Game g) { _g = g; MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.LinearWithMipmaps; _font = new FontVariation { BaseFont = Theme_.Font, VariationEmbolden = 0.15f }; _bold = Theme_.Bold; _caps = new FontVariation { BaseFont = Theme_.Bold, SpacingGlyph = 3, SpacingSpace = 4 }; }
    /// <summary>A second drawing of the same names, for a picture of the map.</summary>
    public MapLabels Copy() => new(_g) { _of = this, _rise = _rise, Stops = Stops };
    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    /// <summary>Something was built, renamed or closed: gather the names again.</summary>
    public void Stale() => _made = (-1, -1, -1, -1);
    public void Clear() { _tags.Clear(); _shown.Clear(); Stale(); QueueRedraw(); }

    // ------------------------------------------------------------ frame

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame MapLabels");
        if (_of != null || !Visible || _g.City == null || _g.Busy) return; float dt = Math.Min((float)delta, 0.05f); var cam = _g.Rig.Cam;
        if ((_again -= delta) <= 0) { _again = 1.5; var c = _g.City; var now = Now(c); if (now != _made) { _made = now; Gather(); _asked = true; } }
        if (cam.GlobalTransform != _cam || Size != _size) { _cam = cam.GlobalTransform; _size = Size; _moved = _asked = true; }
        if ((_wait -= dt) <= 0 && _asked) { _wait = 0.11f; _asked = false; Choose(Eye.From(cam, Size)); float far = _g.Rig.Shown; if (far > _far * 1.35f || far < _far * 0.6f) foreach (var t in _shown) if (!t.On) t.A = 0; /* a fast zoom would pile old names on new ones */ _far = far; }
        for (int i = _shown.Count - 1; i >= 0; i--) { var t = _shown[i]; float to = t.On ? 1 : 0; if (t.A == to) { if (!t.On) { _shown.RemoveAt(i); _asked = true; } continue; } t.A = Mathf.MoveToward(t.A, to, dt * (t.On ? 6 : 11)); _moved = true; }
        if (_moved) { _moved = false; QueueRedraw(); }
    }
    static (int, int, int, int) Now(City c) { int l = HashCode.Combine(c.Stops.Count, c.RailVersion, c.LinesDrawn); foreach (var x in c.Lines) l = l * 9 + x.Paint; return (c.RoadsVersion, c.Buildings.Count, c.Hoods.Count(h => h.Name != null), l); }
    /// <summary>Everything in its final place at once, for pictures and right after the map opens.</summary>
    public void Settle() { if (_g.City == null) return; if (_made.Item1 < 0) { var c = _g.City; _made = Now(c); Gather(); } foreach (var t in _tags) { t.On = false; t.A = 0; t.Since = 0; } _shown.Clear(); Choose(Eye.From(_g.Rig.Cam, Size)); foreach (var t in _shown) t.A = 1; QueueRedraw(); }

    // ------------------------------------------------------------ choosing

    /// <summary>For tests: names that changed their mind within a second, and milliseconds spent choosing and drawing.</summary>
    internal static int Flickers; internal static double Spent;
    void Choose(in Eye e)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); _now = Time.GetTicksMsec(); foreach (var t in _tags) t.Was = t.On; Pick(e); foreach (var t in _tags) if (t.On != t.Was) { if (_now - t.Since < 1000) Flickers++; t.Since = _now; } Spent += sw.Elapsed.TotalMilliseconds;
    }
    void Pick(in Eye e)
    {
        _ask.Clear(); _boxes.Clear(); _grid.Clear(); _same.Clear(); foreach (var t in _tags)
        {
            if (!e.See(t.P, out var s, out float mpu) || mpu > t.Max * (t.On ? 1.1f : 1) || mpu < t.Min * (t.On ? 0.9f : 1) || s.X < -40 || s.Y < -40 || s.X > e.W + 40 || s.Y > e.H + 40) { if (t.On && (s.X < 0 || s.Y < 0 || s.X > e.W || s.Y > e.H)) t.Was = false; t.On = false; continue; }
            if (t.What == What.Stop && !Stops && mpu > 0.35f) { t.On = false; continue; }
            // Near the middle of the view goes first among equals.
            // A name that has just come stays for a while, and one that has just gone does not come straight back.
            ulong age = _now - t.Since; if (!t.On && age < 1050 && t.Since > 0) continue; bool young = t.On && age < 1200; float off = new Vector2((s.X - e.W / 2) / e.W, (s.Y - e.H / 2) / e.H).LengthSquared(); int rank = t.What == What.Stop && Stops ? 0 : t.Rank; /* who looks at the lines wants the stops first */ _ask.Add((young ? rank * 0.1f - 50 : rank * 10 + off * 4 - (t.On ? 16 : 0), t));
        }
        _ask.Sort((a, b) => a.score.CompareTo(b.score)); int small = 0; foreach (var (_, t) in _ask)
        {
            bool was = t.On; t.On = false; if (t.Rank >= 8 && small > 26) continue; if (!was && t.A > 0) continue; // still fading out: next time, perhaps on its other side
            if (!Fits(t, e, was)) continue; t.On = true; if (t.Rank >= 8) small++; if (t.A == 0 && !_shown.Contains(t)) _shown.Add(t);
        }
    }

    bool Fits(Tag t, in Eye e, bool was)
    {
        Shape(t); e.See(t.P, out var s, out _); bool young = was && _now - t.Since < 1200; float ease = was ? 5 : 0; /* what is on screen may come a little closer to its neighbours than a newcomer */ if (_same.TryGetValue(t.Text, out var twins)) { float room = t.What == What.Street ? 230 : 520; foreach (var q in twins) if (q.DistanceSquaredTo(s) < room * room) return false; }
        int from = _boxes.Count; bool ok;
        switch (t.What)
        {
            case What.Street:
                if ((e.O.Y - t.P.Y) / e.O.DistanceTo(t.P) < 0.14f || !Lay(t, e, true, was ? 0.88f : 1) || !young && Behind(t, e, was)) return false;
                float r = t.Size * 0.62f + (was ? -1 : 2), run = 0; Box(new Rect2(_path[0] - new Vector2(r, r), new Vector2(2 * r, 2 * r))); for (int i = 1; i < _path.Count; i++) { float l = _path[i].DistanceTo(_path[i - 1]); for (float d = r * 1.3f - run; d < l; d += r * 1.3f) { var q = _path[i - 1].Lerp(_path[i], d / l); Box(new Rect2(q - new Vector2(r, r), new Vector2(2 * r, 2 * r))); } run = (run + l) % (r * 1.3f); }
                ok = Free(from); break;
            case What.Hood: Box(new Rect2(s - new Vector2(t.Wide / 2, t.Tall / 2), new Vector2(t.Wide, t.Tall)).GrowIndividual(12 - ease, 8 - ease, 12 - ease, 8 - ease)); ok = Free(from); break;
            case What.Shield: Box(new Rect2(s - new Vector2(t.Wide / 2 + 10, 14), new Vector2(t.Wide + 20, 28)).Grow(-ease)); ok = Free(from); break;
            default:
                if (!e.See(Top(t), out s, out float near) || !young && !(t.What == What.Stop && Stops) && Covered(e.O, Top(t) + Vector3.Up * (was ? 12 : 2), 14)) return false; ok = false; float pad = (t.Rank >= 8 ? 9 : 5) - ease * 1.2f, ic = Out(t, Disc(t, near)) + 1; bool named = was && t.Side < 3;
                for (int k = 0; k < 3 && !ok; k++)
                {
                    int side = named ? t.Side : k; if (k > 0) { if (named) break; _boxes.RemoveRange(from, _boxes.Count - from); }
                    Box(new Rect2(s - new Vector2(ic, ic), new Vector2(2 * ic, 2 * ic)).Grow(3 - ease)); var b = side == 2 ? new Rect2(s.X - t.Wide / 2, s.Y + ic, t.Wide, t.Tall) : new Rect2(side == 0 ? s.X + ic + 1 : s.X - ic - 1 - t.Wide, s.Y - t.Tall / 2, t.Wide, t.Tall); Box(b.Grow(pad)); ok = Free(from); if (ok) t.Side = (sbyte)side;
                }
                if (!ok && t.What == What.Stop && Stops) { _boxes.RemoveRange(from, _boxes.Count - from); Box(new Rect2(s - new Vector2(ic, ic), new Vector2(2 * ic, 2 * ic)).Grow(1 - ease)); if (ok = Free(from)) t.Side = 3; }
                break;
        }
        if (!ok) { _boxes.RemoveRange(from, _boxes.Count - from); return false; }
        for (int i = from; i < _boxes.Count; i++) { var b = _boxes[i]; for (int y = (int)MathF.Floor(b.Position.Y / 64); y <= (int)MathF.Floor(b.End.Y / 64); y++) for (int x = (int)MathF.Floor(b.Position.X / 64); x <= (int)MathF.Floor(b.End.X / 64); x++) { if (!_grid.TryGetValue((x, y), out var l)) _grid[(x, y)] = l = new(); l.Add(i); } }
        if (!_same.TryGetValue(t.Text, out twins)) _same[t.Text] = twins = new(); twins.Add(s); return true;
    }
    void Box(Rect2 r) => _boxes.Add(r);
    /// <summary>Whether buildings stand between the camera and most of a street name.</summary>
    bool Behind(Tag t, in Eye e, bool was)
    {
        if (_rise < 0.3f) return false; e.See(t.P, out _, out float mpu); float half = t.Wide * mpu * 0.22f; int n = 0; for (int i = -2; i <= 2; i++) if (Covered(e.O, At(t.Way, Math.Clamp(t.S + i * half, 0, t.Way.Length)), 6)) n++; return n > (was ? 3 : 1);
    }
    /// <summary>Follows the line of sight over the roofs of the city, on the 8 m raster that Heights filled.</summary>
    bool Covered(Vector3 eye, Vector3 p, float skip)
    {
        if (_rise < 0.3f || _high == null) return false; var d = eye - p; float flat = new Vector2(d.X, d.Z).Length(); if (flat < 1) return false; d /= flat; for (float s = skip; s < Math.Min(flat, 900); s += 7) { var q = p + d * s; if (q.Y > 700) return false; int x = (int)(q.X / 8), z = (int)(q.Z / 8); if (x < 0 || z < 0 || x >= HN || z >= HN) return false; float h = _high[z * HN + x] * 1.5f * _rise; if (h > 0 && q.Y < Math.Max(_g.City.Hf.Sample(q.X, q.Z), 0) + h) return true; } return false;
    }
    static float Tall(Building b) => BuildingFactory.Shape(b.Shape)?.Height ?? BuildingFactory.HeightFor(b.Look, b.Spec.Stage);
    void Heights(City c)
    {
        if (_high?.Length != HN * HN) _high = new byte[HN * HN]; Array.Clear(_high); foreach (var b in c.Buildings.Values) { byte h = (byte)Math.Min(255, Tall(b) * 0.92f / 1.5f); var mid = b.Center; for (int z = Math.Max(0, (int)(b.Box.Position.Y / 8)); z <= Math.Min(HN - 1, (int)(b.Box.End.Y / 8)); z++) for (int x = Math.Max(0, (int)(b.Box.Position.X / 8)); x <= Math.Min(HN - 1, (int)(b.Box.End.X / 8)); x++) { var q = new Vector2(x + 0.5f, z + 0.5f) * 8; if (Poly.Contains(b.Ground, mid + (q - mid) * 1.18f)) _high[z * HN + x] = h; } }
    }
    bool Free(int from)
    {
        for (int i = from; i < _boxes.Count; i++) { var b = _boxes[i]; for (int y = (int)MathF.Floor(b.Position.Y / 64); y <= (int)MathF.Floor(b.End.Y / 64); y++) for (int x = (int)MathF.Floor(b.Position.X / 64); x <= (int)MathF.Floor(b.End.X / 64); x++) if (_grid.TryGetValue((x, y), out var l)) foreach (int k in l) if (_boxes[k].Intersects(b)) return false; }
        return true;
    }
    Vector3 Top(Tag t) => t.P + Vector3.Up * (t.High * _rise);
    /// <summary>Half the size of a symbol. A stop is a small ring from far away, and its symbol gets larger the closer one comes: mpu is metres per interface unit.</summary>
    float Disc(Tag t, float mpu) => t.What != What.Stop ? t.Rank < 5 ? 12.5f : 10.5f : Math.Min(Stops ? 17 : 11, Mathf.Lerp(6, 17, Math.Clamp(MathF.Log2(1.3f / mpu) / 2.5f, 0, 1))); const float Ring = 8.5f; /* the dots of further lines stick out */ static float Out(Tag t, float r) => t.More != null && r >= Ring ? r * 1.38f : r;

    /// <summary>Finds the piece of the street that is as long on screen as the name, with the point it belongs to in the middle. Leaves it in _path, in reading direction.</summary>
    bool Lay(Tag t, in Eye e, bool strict, float tight = 0.88f)
    {
        float half = (t.Wide / 2 + 3) * tight; _path.Clear(); _back.Clear(); if (!Walk(t, e, half, 1, _path) || !Walk(t, e, half, -1, _back)) return false;
        _back.Reverse(); _back.RemoveAt(_back.Count - 1); _path.InsertRange(0, _back); var d = _path[^1] - _path[0]; if (d.Length() < half * 1.5f) return false;
        if (MathF.Abs(d.X) > 0.07f * d.Length()) t.Flip = d.X < 0; if (t.Flip) _path.Reverse();
        if (!strict) return true; for (int i = 2; i < _path.Count; i++) { var a = _path[i - 1] - _path[i - 2]; var b = _path[i] - _path[i - 1]; if (a.Length() > 1 && b.Length() > 1 && a.Normalized().Dot(b.Normalized()) < 0.86f * tight) return false; } return true; // too sharp a corner to read around
    }
    bool Walk(Tag t, in Eye e, float want, int dir, List<Vector2> to)
    {
        var w = t.Way; int i = Array.BinarySearch(w.C, t.S); if (i < 0) i = ~i; i = dir > 0 ? i : i - 1; if (!e.See(t.P, out var last, out _)) return false; to.Add(last); float have = 0; if (i >= 0 && i < w.C.Length && w.C[i] == t.S) i += dir;
        for (; i >= 0 && i < w.P.Length; i += dir) { if (!e.See(w.P[i], out var s, out _)) return false; float l = s.DistanceTo(last); if (have + l >= want) { to.Add(last.Lerp(s, (want - have) / Math.Max(l, 0.001f))); return true; } if (l > 0.5f) { to.Add(s); have += l; last = s; } }
        return false;
    }

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        if (_g?.City == null || _g.Rig?.Cam == null) return; var src = _of ?? this; var e = Eye.From(_g.Rig.Cam, Size); var rid = GetCanvasItem();
        // Pictures, then all halos, then all letters: names never overlap, and the graphics chip gets three batches in place of hundreds.
        for (int pass = 0; pass < 3; pass++) foreach (var t in src._shown)
        {
            if (t.A <= 0.01f || !e.See(t.What is What.Place or What.Stop ? Top(t) : t.P, out var s, out float mpu)) continue; Color ink = (t.What == What.Stop ? Grey : t.Ink) with { A = t.A }, halo = Halo with { A = Halo.A * t.A * t.A };
            if (t.What == What.Street) { if (pass > 0) Along(t, e, rid, pass == 1, ink, halo); continue; } DrawSetTransform(Vector2.Zero);
            if (t.What == What.Hood) { Line(rid, t.One, s - new Vector2(t.Wide / 2, t.Tall / 2), pass, ink with { A = t.A * 0.9f }, halo, 6); continue; }
            if (t.What == What.Shield) { if (pass == 0) DrawTextureRectRegion(MapIcons.Sheet, new Rect2(s - new Vector2(t.Wide / 2 + 7, 9), new Vector2(t.Wide + 14, 18)), MapIcons.Plate, new Color(1, 1, 1, t.A)); else if (pass == 2) t.One.Draw(rid, s - new Vector2(t.Wide / 2, t.Tall / 2 + 0.5f), ink); continue; }
            float r = src.Disc(t, mpu); if (pass == 0)
            {
                if (t.What == What.Stop && r < Ring) { DrawCircle(s, r, new Color(1, 1, 1, t.A), true, -1, true); DrawArc(s, r - 1, 0, MathF.Tau, 20, t.Ink with { A = t.A }, 2.6f, true); }
                else if (t.What == What.Stop)
                {
                    var box = new Rect2(s - new Vector2(r, r) * 1.14f, new Vector2(r, r) * 2.28f); for (int i = 0; i < 3; i++) DrawTextureRectRegion(MapIcons.Sheet, box, MapIcons.StopCell(t.Tram, i), (i == 0 ? Colors.White : i == 1 ? t.Ink : t.Ink.Luminance > 0.55f ? new Color(0.13f, 0.14f, 0.16f) : Colors.White) with { A = t.A });
                    if (t.More != null) for (int i = 0; i < Math.Min(4, t.More.Count); i++) { var q = s + new Vector2(r * 0.98f, r * (0.86f - i * 0.72f)); DrawCircle(q, r * 0.42f, new Color(1, 1, 1, t.A), true, -1, true); DrawCircle(q, r * 0.29f, t.More[i] with { A = t.A }, true, -1, true); } // the other lines that stop here
                }
                else DrawTextureRectRegion(MapIcons.Sheet, new Rect2(s - new Vector2(r, r) * 1.14f, new Vector2(r, r) * 2.28f), MapIcons.Cell(t.Pic), new Color(1, 1, 1, t.A)); continue;
            }
            if (t.Side == 3) continue; r = Out(t, r); var at = t.Side == 2 ? new Vector2(s.X - t.Wide / 2, s.Y + r + 1) : new Vector2(t.Side == 0 ? s.X + r + 3 : s.X - r - 3 - t.Wide, s.Y - t.Tall / 2);
            for (int i = 0; i < 2; i++) { var l = i == 0 ? t.One : t.Two; if (l == null) continue; float w = l.GetSize().X; Line(rid, l, at + new Vector2(t.Side == 0 ? 0 : t.Side == 1 ? t.Wide - w : (t.Wide - w) / 2, i * t.Pace), pass, ink, halo, src.Stops ? 9 : 5); }
        }
        DrawSetTransform(Vector2.Zero);
    }
    static void Line(Rid rid, TextLine l, Vector2 at, int pass, Color ink, Color halo, int width) { if (pass == 1) l.DrawOutline(rid, at, width, halo); else if (pass == 2) l.Draw(rid, at, ink); }

    void Along(Tag t, in Eye e, Rid rid, bool halos, Color ink, Color halo)
    {
        if (!Lay(t, e, false, 1) && !Lay(t, e, false)) return; var a = _path[0]; var b = _path[^1]; var d = (b - a).Normalized(); float bend = 0; foreach (var q in _path) bend = Math.Max(bend, MathF.Abs((q - a).Cross(d))); float drop = t.Size * 0.34f; int wide = t.Rails ? 12 : 5;
        if (bend < 2.2f) { DrawSetTransform((a + b) / 2, d.Angle()); Line(rid, t.One, new Vector2(-t.Wide / 2, drop - t.Up), halos ? 1 : 2, ink, halo, wide); return; }
        // Around a bend every letter stands on its own piece of the street, and leans the way the stretch under it runs.
        int size = (int)t.Size; float at = 3; foreach (char ch in t.Text)
        {
            float w = _font.GetCharSize(ch, size).X, mid = at + w / 2; at += w; if (ch == ' ') continue; var p = On(mid); var u = On(mid + w * 0.9f + 2) - On(mid - w * 0.9f - 2); DrawSetTransform(p, u.Angle());
            if (halos) _font.DrawCharOutline(rid, new Vector2(-w / 2, drop), ch, size, wide, halo); else _font.DrawChar(rid, new Vector2(-w / 2, drop), ch, size, ink);
        }
    }
    Vector2 On(float at) { if (at <= 0) return _path[0]; for (int i = 1; i < _path.Count; i++) { float l = _path[i].DistanceTo(_path[i - 1]); if (at <= l) return _path[i - 1].Lerp(_path[i], at / Math.Max(l, 0.001f)); at -= l; } return _path[^1] + (_path[^1] - _path[^2]).Normalized() * at; } // a street that ends a little early goes on straight

    void Shape(Tag t)
    {
        if (t.One != null) return; var f = t.What == What.Hood ? _caps : t.What == What.Shield || t.Rank < 3 ? _bold : _font; int size = (int)t.Size; TextLine L(string s) { var l = new TextLine(); l.AddString(s, f, size); return l; }
        string a = t.Text, b = null; if (t.What is What.Place or What.Stop && a.Length > 17) { int best = -1; for (int i = 0; i < a.Length; i++) if (a[i] == ' ' && (best < 0 || Math.Abs(i - a.Length / 2) < Math.Abs(best - a.Length / 2))) best = i; if (best > 0) { b = a[(best + 1)..]; a = a[..best]; } }
        t.One = L(a); var z = t.One.GetSize(); t.Wide = z.X; t.Tall = z.Y; t.Up = t.One.GetLineAscent(); t.Pace = MathF.Round(t.Size * 1.12f); if (b != null) { t.Two = L(b); t.Wide = Math.Max(t.Wide, t.Two.GetSize().X); t.Tall = t.Pace + z.Y; }
    }

    // ------------------------------------------------------------ gathering

    void Gather()
    {
        var c = _g.City; var old = new Dictionary<int, Tag>(); foreach (var t in _tags) old.TryAdd(t.Key, t); _tags = new(); Heights(c); Streets(c); Neighborhoods(c); Places(c); Halts(c);
        // Whatever was on screen stays on screen.
        _shown.Clear(); foreach (var t in _tags) if (old.TryGetValue(t.Key, out var o) && o.A > 0) { t.On = o.On; t.A = o.A; t.Side = o.Side; t.Flip = o.Flip; if (o.Text == t.Text) (t.One, t.Two, t.Wide, t.Tall, t.Up, t.Pace) = (o.One, o.Two, o.Wide, o.Tall, o.Up, o.Pace); else Shape(t); _shown.Add(t); }
    }

    /// <summary>Stops in the street. Where several lines stop at the same place they share one symbol.</summary>
    void Halts(City c)
    {
        var all = new List<Tag>(); foreach (var s in c.Stops)
        {
            if (s.B != null) continue; bool tram = s.Kind == TransitKind.Streetcar; var ink = s.Line >= 0 && s.Line < c.Lines.Count ? RailRenderer.LineColor(c.Lines[s.Line].Paint) : Grey; var p = new Vector3(s.P.X, s.Track.HeightAt(s.S) + 0.5f, s.P.Y);
            if (all.Find(t => t.Tram == tram && t.P.DistanceSquaredTo(p) < 30 * 30) is { } same) { if (ink != same.Ink && same.More?.Contains(ink) != true) (same.More ??= new()).Add(ink); continue; }
            all.Add(new Tag { What = What.Stop, Text = s.Name, P = p, Key = HashCode.Combine(5, s.Id), Rank = 4, Max = 1.6f, Size = 12, Ink = ink, Tram = tram });
        }
        _tags.AddRange(all);
    }

    void Neighborhoods(City c)
    {
        foreach (var h in c.Hoods) if (h.Name != null) { float n = h.People + h.Jobs; _tags.Add(new Tag { What = What.Hood, Text = h.Name.ToUpperInvariant(), P = new Vector3(h.Center.X, Math.Max(c.Hf.Sample(h.Center.X, h.Center.Y), 0), h.Center.Y), Key = HashCode.Combine(1, h.Id), Rank = n > 6000 ? 0 : n > 2500 ? 1 : 2, Min = 0.75f, Max = 14, Size = n > 6000 ? 15 : 13, Ink = Hoods }); }
    }

    /// <summary>Strings the pieces of every street together and puts its name on it at even distances: in the middle, then halfway between, and so on, so zooming in only ever adds names.</summary>
    void Streets(City c)
    {
        foreach (var g in c.Net.Edges.Values.Where(e => !string.IsNullOrEmpty(e.Name) && !(e.T.Fast && e.T.Fwd + e.T.Back < 2)).GroupBy(e => e.Name))
        {
            var left = new HashSet<RoadEdge>(g); var t = g.First().T; string number = t.Fast && g.Key.StartsWith("Highway ") ? g.Key[8..] : null; while (left.Count > 0)
            {
                var first = left.First(); left.Remove(first); var row = new LinkedList<(RoadEdge e, bool back)>(); row.AddFirst((first, false)); Grow(first, first.B, true); Grow(first, first.A, false);
                void Grow(RoadEdge at, RoadNode n, bool end)
                {
                    while (true)
                    {
                        var dir = n == at.B ? at.C.Dir(at.Length) : -at.C.Dir(0); RoadEdge next = null; float best = 0.3f; foreach (var e in n.Edges) if (left.Contains(e)) { float k = dir.Dot(n == e.A ? e.C.Dir(0) : -e.C.Dir(e.Length)); if (k > best) { best = k; next = e; } }
                        if (next == null) return; left.Remove(next); bool back = end ? next.B == n : next.A == n; if (end) row.AddLast((next, back)); else row.AddFirst((next, back)); n = next.Other(n); at = next;
                    }
                }
                var pts = new List<Vector3>(); foreach (var (e, back) in row) { int n = Math.Max(1, e.C.IsArc ? (int)(MathF.Abs(e.C.Sweep) / 0.13f) + 1 : e.C.Links != null ? e.C.Links.Dots : (int)(e.Length / 60)); for (int i = 0; i <= n; i++) { var p = e.Pos(e.Length * (back ? n - i : i) / n); if (pts.Count == 0 || pts[^1].DistanceSquaredTo(p) > 0.5f) pts.Add(p); } }
                if (pts.Count < 2) continue; var w = new Chain { P = pts.ToArray(), C = new float[pts.Count] }; for (int i = 1; i < pts.Count; i++) w.C[i] = w.C[i - 1] + new Vector2(pts[i].X - pts[i - 1].X, pts[i].Z - pts[i - 1].Z).Length(); if (w.Length < 30) continue;
                int rank = t.Fast ? 3 : t.Divided || t.Fwd + t.Back > 3 ? 3 : t.Rank > 1 ? 5 : 7; float far = t.Fast ? number != null ? 9 : 5 : rank == 3 ? 4.2f : rank == 5 ? 1.7f : t.IsPath ? 0.45f : 1.0f; const float step = 128; int id = row.Min(x => x.e.Id);
                for (int k = 0; ; k++)
                {
                    bool any = false; for (int sd = k == 0 ? 1 : -1; sd <= 1; sd += 2)
                    {
                        float s = w.Length / 2 + sd * k * step; if (s < 12 || s > w.Length - 12) continue; any = true; float max = k == 0 ? far : Math.Min(far, step * (1 << Math.Min(20, System.Numerics.BitOperations.TrailingZeroCount(k))) / (number != null ? 200f : 330f));
                        var tag = new Tag { What = number != null ? What.Shield : What.Street, Text = number ?? g.Key, Way = w, S = s, P = At(w, s), Key = HashCode.Combine(2, id, sd * k), Rank = number != null ? 2 : rank, Max = max, Size = rank == 3 && number == null ? 13 : 12, Ink = number != null ? new Color(0.44f, 0.31f, 0.09f) : t.IsPath ? new Color(0.24f, 0.50f, 0.27f) : Grey, Rails = t.IsPath || first.Has(RoadOpt.Tram) }; _tags.Add(tag);
                    }
                    if (!any) break;
                }
            }
        }
    }
    static Vector3 At(Chain w, float s) { int i = Array.BinarySearch(w.C, s); if (i >= 0) return w.P[i]; i = Math.Clamp(~i, 1, w.C.Length - 1); return w.P[i - 1].Lerp(w.P[i], (s - w.C[i - 1]) / Math.Max(0.001f, w.C[i] - w.C[i - 1])); }

    void Places(City c)
    {
        foreach (var b in c.Buildings.Values)
        {
            if (b.Name == null || b.State != BuildState.Active || Kind(b) is not { } k) continue;
            // Among shops of one sort the busier ones show from farther away, and a few by luck.
            float max = k.max; if (k.rank >= 8) max *= 0.55f + 0.45f * Math.Min(1, b.Count / 60f) + 0.25f * (b.Id * 0.618f % 1);
            _tags.Add(new Tag { What = What.Place, Text = b.Name, P = new Vector3(b.Center.X, b.Y, b.Center.Y), High = Tall(b) * 0.95f, Key = HashCode.Combine(3, b.Id), Rank = k.rank, Max = max, Size = k.rank < 5 ? 13 : 12, Pic = (int)k.pic, Ink = MapIcons.Ink(k.pic) });
        }
    }

    /// <summary>Which icon a building gets, how important it is and up to which scale it shows. Homes and plain workplaces have none.</summary>
    static (MapPic pic, int rank, float max)? Kind(Building b) => Special.Of(b.Look) is { } odd ? odd.Rare || b.Look == Look.UcSunBird ? null : (b.Look switch { Look.UqPalace => MapPic.Film, Look.UqDonut or Look.UqWindmill or Look.UqPagoda => MapPic.Cafe, Look.UqRocket or Look.UqShip => MapPic.Food, Look.UqMarket => MapPic.Cart, Look.UqCarousel => MapPic.Ball, Look.UqCubes or Look.UqClock => MapPic.Bag, Look.UcUnion => MapPic.Food, Look.UcTheater => MapPic.Film, Look.UcArena => MapPic.Ball, Look.UcHospital => MapPic.Health, Look.UcPortal or Look.UcConcrete or Look.UcScience => MapPic.School, Look.UcHall or Look.UcTower => MapPic.Bed, _ => odd.Homes > 0 ? MapPic.Columns : MapPic.Office }, 5, 2.4f) : b.Look switch
    {
        Look.Hospital => (MapPic.Health, 3, 5), Look.College or Look.CityCollege => (MapPic.School, 3, 5), Look.Stadium => (MapPic.Ball, 3, 6), Look.CityHall => (MapPic.Columns, 3, 6), Look.Museum => (MapPic.Columns, 3, 5), Look.TrainStation or Look.TrainTransfer => (MapPic.Train, 3, 5), Look.LargePark or Look.NatureReserve or Look.WaterfrontPark => (MapPic.Tree, 4, 4),
        Look.HighSchool or Look.CityHighSchool => (MapPic.School, 4, 2.4f), Look.SportsField => (MapPic.Ball, 6, 1.7f), Look.SubwayStation => (MapPic.Subway, 4, 2.6f), Look.TramDepot => (MapPic.Tram, 6, 1.4f), Look.BusDepot => (MapPic.Bus, 6, 1.4f), Look.DepartmentStore => (MapPic.Bag, 6, 1.6f),
        Look.ElementarySchool or Look.CitySchool => (MapPic.School, 6, 1.6f), Look.Library or Look.BranchLibrary => (MapPic.Book, 6, 1.6f), Look.Clinic or Look.HealthCenter => (MapPic.Health, 6, 1.6f), Look.PoliceStation or Look.PolicePost or Look.PoliceHQ => (MapPic.Shield, 6, 1.5f), Look.FireStation or Look.FireHouse => (MapPic.Fire, 6, 1.5f), Look.LinearPark or Look.SmallPark or Look.Playground or Look.DogPark or Look.CommunityGarden or Look.Plaza => (MapPic.Tree, 6, 1.2f), Look.SportsCourts or Look.SkatePark => (MapPic.Ball, 6, 1.1f),
        Look.CoalPlant or Look.GasPlant or Look.SolarFarm or Look.WindTurbine or Look.Incinerator => (MapPic.Power, 6, 2.2f), Look.WaterPump or Look.WaterTower => (MapPic.Water, 7, 1.2f), Look.Landfill => (MapPic.Trash, 6, 1.8f), Look.ParkingSmall => (MapPic.Parking, 8, 0.5f), Look.ParkingLot or Look.ParkingSolar or Look.ParkingGarage => (MapPic.Parking, 7, 0.9f),
        Look.Cinema => (MapPic.Film, 7, 1.2f), Look.BowlingAlley => (MapPic.Ball, 8, 0.8f), Look.Gym => (MapPic.Gym, 8, 0.7f), Look.Hotel => (MapPic.Bed, 7, 0.95f), Look.Motel => (MapPic.Bed, 8, 0.8f), Look.Grocery => (MapPic.Cart, 7, 1.1f), Look.BigBox => (MapPic.Cart, 7, 1.3f), Look.FoodHall => (MapPic.Food, 7, 1.0f), Look.StripMall => (MapPic.Bag, 8, 0.8f), Look.Flagship => (MapPic.Bag, 8, 0.9f),
        Look.Diner or Look.FastFood or Look.PatioRestaurant => (MapPic.Food, 8, 0.6f), Look.CoffeeDrive => (MapPic.Cafe, 8, 0.6f), Look.Taproom => (MapPic.Bar, 8, 0.6f), Look.Pharmacy => (MapPic.Health, 8, 0.6f), Look.MedicalPlaza => (MapPic.Health, 8, 0.8f), Look.GasStation => (MapPic.Fuel, 8, 0.6f), Look.BankBranch => (MapPic.Bank, 8, 0.6f), Look.CarDealer => (MapPic.Car, 8, 0.7f), Look.AutoRepair or Look.CarWash => (MapPic.Car, 9, 0.42f), Look.Convenience or Look.Showroom or Look.BoutiqueRow => (MapPic.Bag, 8, 0.5f),
        Look.OfficeTower => (MapPic.Office, 7, 1.1f), Look.OfficeHigh => (MapPic.Office, 8, 0.8f), Look.OfficeBlock or Look.OfficeMid or Look.OfficePark or Look.TechCampus => (MapPic.Office, 9, 0.5f), Look.Distribution or Look.OfficeWarehouse => (MapPic.Works, 9, 0.7f),
        Look.ShopSmall or Look.MixedUse or Look.MixedTall => (Brands.For(b.Look, b.Wealth, b.Spec.Seed).Kind switch { <= BrandKind.Pizza => MapPic.Food, BrandKind.Clinic or BrandKind.Pharmacy or BrandKind.Optician => MapPic.Health, BrandKind.Bar or BrandKind.Taproom => MapPic.Bar, BrandKind.Grill or BrandKind.FineDining => MapPic.Food, BrandKind.Bank => MapPic.Bank, _ => MapPic.Bag }, 9, 0.45f), _ => null
    };
}

public enum MapPic { Food, Cafe, Bar, Bag, Cart, Fuel, Bank, Car, Gym, Bed, Health, School, Book, Train, Tram, Subway, Bus, Tree, Ball, Columns, Film, Parking, Shield, Fire, Office, Works, Power, Water, Trash, Count }

/// <summary>The round icons of the map, drawn once in code into a small sheet. Shapes use the 24 unit grid and the notation of Icon.cs.</summary>
public static class MapIcons
{
    const int Cell_ = 64, Cols = 8; static ImageTexture _sheet; const uint Orange = 0xE0762A, Blue = 0x4C7FD9, Slate = 0x6F7C8C, Red = 0xD9534F, Brown = 0x8B6B4F, Navy = 0x3C66B8, Green = 0x4A9A58, Violet = 0x7A6BB5, Teal = 0x2A938C, Pink = 0xC75B8F;
    static readonly (uint col, string draw)[] All =
    {
        (Orange, "L7,3 7,21|L4,3 4,8 7,11 10,8 10,3|L16,21 16,3 19.5,6 19.5,12 16,13"), (Orange, "L5,9 5,15 8,19 13,19 16,15 16,9 5,9|L16,10.5 19.5,10.5 19.5,14 16,14|L8,3 8,6|L12.5,3 12.5,6"), (Orange, "L6,7 7,20 15,20 16,7 6,7|L16,10 20,10 19,16 15.5,16|L6,11.5 16,11.5"),
        (Blue, "L5,8.5 19,8.5 20,20.5 4,20.5 5,8.5|L8.5,11 8.5,5.5 10.5,3.5 13.5,3.5 15.5,5.5 15.5,11"), (Blue, "L2,4.5 5,4.5 8,15 18,15 20.5,7.5 6,7.5|D9,19,1.8|D17,19,1.8"), (Slate, "L5,20.5 5,4 14,4 14,20.5|L3,20.5 16,20.5|L5,10 14,10|L14,13 17.5,13 17.5,18 20.5,18 20.5,8.5 17.5,5.5"), (Slate, "L15.5,8 13,6.5 9.5,7.5 9,10 12,12 15,14 14.5,16.5 11,17.5 8.5,16|L12,3.5 12,20.5"), (Slate, "L3,16.5 3,12.5 6,11 8,7 16,7 18,11 21,12.5 21,16.5 3,16.5|D7.5,17,2.3|D16.5,17,2.3"), (Slate, "L3,9.5 3,14.5|L6.5,6.5 6.5,17.5|L17.5,6.5 17.5,17.5|L21,9.5 21,14.5|L6.5,12 17.5,12"),
        (Pink, "L2.5,5 2.5,19|L2.5,15.5 21.5,15.5 21.5,19|L21.5,15 21.5,11.5 19,9.5 10,9.5 10,15|D6.2,11.8,2"), (Red, "F9.3,4 14.7,4 14.7,9.3 20,9.3 20,14.7 14.7,14.7 14.7,20 9.3,20 9.3,14.7 4,14.7 4,9.3 9.3,9.3"), (Brown, "L2,9 12,4 22,9 12,14 2,9|L6,11 6,17 12,20 18,17 18,11|L22,9 22,15"), (Brown, "L12,6.5 12,20|L12,6.5 8,4.5 3,5 3,18 8,17.5 12,20 16,17.5 21,18 21,5 16,4.5 12,6.5"),
        (Navy, "L6,16.5 6,6 9,3 15,3 18,6 18,16.5 6,16.5|L6,10.5 18,10.5|D9.2,13.6,1.2|D14.8,13.6,1.2|L8,17 5.5,21.5|L16,17 18.5,21.5"), (Navy, "L7,18 7,8 9,6 15,6 17,8 17,18 7,18|L7,12.5 17,12.5|L12,6 12,2.5|L8,2.5 16,2.5|L9,18 7.5,21.5|L15,18 16.5,21.5"), (Navy, "L3,20.5 3,11 5,6.5 8.5,3.8 12,3 15.5,3.8 19,6.5 21,11 21,20.5|L7.8,16.8 7.8,9.6 9.3,8 14.7,8 16.2,9.6 16.2,16.8 7.8,16.8|L7.8,12.4 16.2,12.4|L8.8,17 7,20.5|L15.2,17 17,20.5"), (Navy, "L4.5,17 4.5,5 19.5,5 19.5,17 4.5,17|L4.5,11 19.5,11|D8,19,2|D16,19,2"),
        (Green, "D12,8.8,6.6|L12,21 12,12"), (Green, "C12,12,8.3|L12,3.7 12,20.3|L3.7,12 20.3,12"), (Violet, "L3.5,9 12,4 20.5,9 3.5,9|L6,12.5 6,16.5|L10,12.5 10,16.5|L14,12.5 14,16.5|L18,12.5 18,16.5|L3,20 21,20"), (Teal, "L3,6 21,6 21,18 3,18 3,6|F10,9 15.5,12 10,15"), (Blue, "L8.5,20 8.5,4 13.8,4 16.6,6 16.6,10.5 13.8,12.5 8.5,12.5"), (Navy, "L12,3 19,6 19,12 16,18 12,21 8,18 5,12 5,6 12,3|L9,12 11,14 15,9"), (Red, "L12,2.5 14,7 18,11 18,16 15,20 9,20 6,16 6,12 9,9 10,12 12,9 12,2.5"),
        (Slate, "L6,21 6,3.5 18,3.5 18,21|L4,21 20,21|L10,8 14,8|L10,12 14,12|L10,16 14,16"), (Slate, "L3,20 3,10 9,7 9,10 15,7 15,10 21,7 21,20 3,20|L8,15 16,15"), (Slate, "F13.5,2 5,13.5 11,13.5 9.5,22 19,10 13,10"), (Slate, "L12,3 6,12 6,16 9,20 15,20 18,16 18,12 12,3"), (Slate, "L5,7 19,7|L7,7 8,21 16,21 17,7|L10,7 10,4 14,4 14,7"),
    };
    public static Texture2D Sheet => _sheet ??= Paint();
    public static Rect2 Cell(int i) => new(i % Cols * Cell_, i / Cols * Cell_, Cell_, Cell_);
    /// <summary>The plate behind a highway number.</summary>
    public static Rect2 Plate => new((int)MapPic.Count % Cols * Cell_, (int)MapPic.Count / Cols * Cell_ + 14, Cell_, 36);
    /// <summary>The symbol of a stop in three layers: white plate, a shape that takes the color of the line, and the drawing. Buses have a square one, streetcars a round one.</summary>
    public static Rect2 StopCell(bool tram, int layer) => Cell((int)MapPic.Count + 1 + (tram ? 3 : 0) + layer);
    static Color Halt(bool tram, int layer, List<(char kind, Vector2[] p, float r)> draw, float u, float v)
    {
        var q = new Vector2(u, v); float X = MathF.Abs(u) - 17, Y = MathF.Abs(v) - 17, d = tram ? q.Length() - 28 : new Vector2(Math.Max(X, 0), Math.Max(Y, 0)).Length() + Math.Min(Math.Max(X, Y), 0) - 9; if (layer > 0) return new Color(1, 1, 1, Soft(layer == 1 ? d + 3 : Away(draw, tram ? q * 0.86f : q)));
        float on = Soft(d), shade = 0.25f * Math.Clamp(1 - d / 3.6f, 0, 1), all = on + shade * (1 - on); return all <= 0 ? new Color(1, 1, 1, 0) : new Color(on / all, on / all, on / all, all);
    }
    static Color Of(uint c) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
    /// <summary>The colour of the text beside an icon: the same, a shade deeper.</summary>
    public static Color Ink(MapPic p) => Of(All[(int)p].col).Darkened(0.22f);

    static ImageTexture Paint()
    {
        int rows = (All.Length + 6 + Cols) / Cols, w = Cols * Cell_, h = rows * Cell_; var px = new byte[w * h * 4]; var icons = All.Select(a => Read(a.draw)).ToArray(); var bus = Read("F6.4,2.6 17.6,2.6 19,4.2 19,7 5,7 5,4.2|F5,6 7,6 7,14 5,14|F17,6 19,6 19,14 17,14|F5,12.6 19,12.6 19,14.4 5,14.4|F5,13 7,13 7,19 5,19|F10,13 14,13 14,19 10,19|F17,13 19,13 19,19 17,19|F5,16.8 19,16.8 19,19 5,19|F6,18 9,18 9,21.6 6,21.6|F15,18 18,18 18,21.6 15,21.6");
        System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { int i = y / Cell_ * Cols + x / Cell_; float u = x % Cell_ + 0.5f - 32, v = y % Cell_ + 0.5f - 32; int halt = i - All.Length - 1; if (halt > 5) continue; Color c = halt >= 0 ? Halt(halt > 2, halt % 3, halt > 2 ? icons[(int)MapPic.Tram] : bus, u, v) : i < All.Length ? Round(icons[i], All[i].col, u, v) : Board(u, v); int k = (y * w + x) * 4; px[k] = (byte)(c.R * 255); px[k + 1] = (byte)(c.G * 255); px[k + 2] = (byte)(c.B * 255); px[k + 3] = (byte)(c.A * 255); } });
        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px); img.GenerateMipmaps(); return ImageTexture.CreateFromImage(img);
    }
    static float Soft(float d) => Math.Clamp(0.5f - d, 0, 1);
    /// <summary>White ring, coloured disc, white drawing, and a breath of shadow around it all.</summary>
    static Color Round(List<(char kind, Vector2[] p, float r)> draw, uint col, float u, float v)
    {
        var q = new Vector2(u, v); float r = q.Length(), d = Away(draw, q);
        var c = Colors.White.Lerp(Of(col), Soft(r - 25.5f)).Lerp(Colors.White, Soft(d)); float on = Soft(r - 28), shade = 0.22f * Math.Clamp(1 - (r - 28) / 3.6f, 0, 1); float all = on + shade * (1 - on); return all <= 0 ? new Color(1, 1, 1, 0) : new Color(c.R * on / all, c.G * on / all, c.B * on / all, all);
    }
    /// <summary>How far a point lies from the lines of a drawing; less than nothing on them.</summary>
    static float Away(List<(char kind, Vector2[] p, float r)> draw, Vector2 q)
    {
        float u = q.X, v = q.Y, d = 1e9f; foreach (var (kind, p, rad) in draw)
        {
            if (kind == 'D') d = Math.Min(d, q.DistanceTo(p[0]) - rad); else if (kind == 'C') d = Math.Min(d, MathF.Abs(q.DistanceTo(p[0]) - rad) - 2.1f);
            else { float e = 1e9f; bool inside = false; int n = p.Length; for (int i = 0, j = n - 1; i < n; j = i++) { if (kind == 'L' && i == 0) continue; var a = p[j]; var b = p[i]; var ab = b - a; e = Math.Min(e, (q - a - ab * Math.Clamp((q - a).Dot(ab) / Math.Max(ab.LengthSquared(), 1e-4f), 0, 1)).Length()); if (a.Y > v != b.Y > v && u < (b.X - a.X) * (v - a.Y) / (b.Y - a.Y) + a.X) inside = !inside; } d = Math.Min(d, kind == 'F' ? (inside ? -e : e) : e - 2.1f); }
        }
        return d;
    }
    static Color Board(float u, float v) { float X = MathF.Abs(u) - 22, Y = MathF.Abs(v) - 8, d = new Vector2(Math.Max(X, 0), Math.Max(Y, 0)).Length() + Math.Min(Math.Max(X, Y), 0) - 8; var c = Of(0xC98F35).Lerp(new Color(1, 0.98f, 0.92f), Soft(d + 3)); return new Color(c.R, c.G, c.B, Soft(d)); }
    static List<(char, Vector2[], float)> Read(string s)
    {
        const float k = 1.42f; static float F(string x) => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture); var l = new List<(char, Vector2[], float)>();
        foreach (string part in s.Split('|')) { var a = part[1..]; if (part[0] is 'C' or 'D') { var q = a.Split(','); l.Add((part[0], new[] { new Vector2(F(q[0]) - 12, F(q[1]) - 12) * k }, F(q[2]) * k)); } else l.Add((part[0], a.Split(' ').Select(x => { var q = x.Split(','); return new Vector2(F(q[0]) - 12, F(q[1]) - 12) * k; }).ToArray(), 0)); } return l;
    }
}