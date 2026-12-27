using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What a tool draws over the city, written down so that another player's screen can draw the same: guides, rings and labels, all by their places in the world.</summary>
public sealed class Sketch
{
    readonly Wire _w; int _n; public Sketch() { _w = new Wire(); } const int Most = 3000; public byte[] Bytes => _w.Bytes;
    bool Start(byte what) { if (++_n > Most) return false; _w.W.Write(what); return true; }
    void P(Vector3 v) => _w.X(ref v); void C(Color c) => _w.W.Write(c.ToRgba32());
    public void Line(Vector3 a, Vector3 b, Color c, float w, bool dashed) { if (!Start(0)) return; P(a); P(b); C(c); _w.W.Write(w); _w.W.Write(dashed); }
    public void Poly(IReadOnlyList<Vector3> l, Color c, float w, bool fill) { int n = Math.Min(l.Count, 2000); if (n < 2 || !Start((byte)(fill ? 2 : 1))) return; _w.W.Write((ushort)n); for (int i = 0; i < n; i++) P(l[i]); C(c); _w.W.Write(w); }
    public void Dot(Vector3 at, float r, Color c, Color rim, float w) { if (!Start(3)) return; P(at); _w.W.Write(r); C(c); C(rim); _w.W.Write(w); }
    public void Label(Vector3 at, string t, Color c, Vector2 off, int size, bool tag) { if (!Start((byte)(tag ? 5 : 4))) return; P(at); _w.W.Write(t); C(c); _w.X(ref off); _w.W.Write((byte)size); }
    static bool Warm(Color c) => c.R > 0.9f && c.G < 0.87f && c.B < 0.75f;
    /// <summary>What a tool tells the one who holds it stays with them: complaints ("There is a road here already") and what to click next. Others see sizes, counts and prices.</summary>
    public static bool ForOthers(string t, Color c) => !Warm(c) && t.Any(char.IsDigit) && !t.StartsWith("No") && !new[] { "click", "let go to", "hold and" }.Any(w => t.Contains(w, StringComparison.OrdinalIgnoreCase));
    /// <summary>The red of something that cannot be built, in the ordinary blue of a preview.</summary>
    public static Color Calm(Color c) => c.R > 0.9f && c.G < 0.65f && c.B < 0.5f ? new Color(0.30f, 0.68f, 1f, c.A) : c;
    /// <summary>Draws one again. Stops at anything odd.</summary>
    public static void Draw(byte[] b, Overlay o, bool calm = false)
    {
        var f = new Wire(b); Vector3 V() { var v = Vector3.Zero; f.X(ref v); return v; } Color K() { var c = new Color(f.R.ReadUInt32()); return calm ? Calm(c) : c; } float N() { float x = 0; f.X(ref x); return Math.Clamp(x, 0, 60); }
        for (int n = 0; f.More && n < Most; n++) switch (f.R.ReadByte())
            {
                case 0: { var a = V(); var q = V(); var c = K(); float w = N(); o.Line3(a, q, c, w, f.R.ReadBoolean()); break; }
                case 1: { var l = new List<Vector3>(); for (int k = f.R.ReadUInt16(); k > 0; k--) l.Add(V()); var c = K(); o.Poly3(l, c, N()); break; } case 2: { var l = new List<Vector3>(); for (int k = f.R.ReadUInt16(); k > 0; k--) l.Add(V()); var c = K(); N(); o.Fill3(l, c); break; }
                case 3: { var a = V(); float r = N(); var c = K(); var rim = K(); o.Dot(a, r, c, rim, N()); break; }
                case 4: case 5: { var a = V(); string t = Session.Clean(f.R.ReadString(), 200); var c = new Color(f.R.ReadUInt32()); var off = Vector2.Zero; f.X(ref off); int size = Math.Clamp((int)f.R.ReadByte(), 9, 24); if (ForOthers(t, c)) o.Label(a, t, c, off, size); break; }
                default: return;
            }
    }
}