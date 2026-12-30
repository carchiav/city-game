using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>A tool the player can hold. World positions are (x, z) on the ground.</summary>
public interface ITool
{
    string Hint { get; }
    void Enter(); void Exit();
    void Hover(Vector2 p, bool overUi);
    void Click(Vector2 p, bool pressed);
    bool Key(Key k) => false;
    /// <summary>Right click or Escape. Returns true when there was something to cancel.</summary>
    bool Cancel();
    /// <summary>Ctrl+Z reaches the tool in hand first. Returns true when it dealt with it; otherwise the last thing done to the city is undone.</summary>
    bool TakeBack() => false;
    void DrawOverlay(Overlay o);
    void Process(float dt) { }
    void RightDrag(Vector2 p, bool pressed) { }
}

/// <summary>Crisp 2D drawing of guides, rings and labels on top of the 3D view.</summary>
public partial class Overlay : Control
{
    public static float MetresPerPixel = 0.3f;
    public Camera3D Cam; public Action<Overlay> Paint;
    Font _font; /// <summary>Notes everything a tool draws, for the other players.</summary>
    public Sketch Rec;

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); _font = Theme_.Font; }
    public override void _Process(double delta) => QueueRedraw();
    readonly List<Rect2> _tags = new(); /// <summary>How many labels with a box and how many quiet names the last picture has.</summary>
    public int Boxes { get; private set; } public int Names { get; private set; }
    /// <summary>A label that gives way: it is left out when it would lie on one that was drawn before it.</summary>
    public bool Tag(Vector3 at, string text, Color c, int size = 13)
    {
        if (string.IsNullOrEmpty(text)) return false; Rec?.Label(at, text, c, Vector2.Zero, size, true); if (!Project(at, out var s)) return false; var sz = _font.GetStringSize(text, HorizontalAlignment.Left, -1, size); var box = new Rect2(s - new Vector2(sz.X / 2 + 8, sz.Y * 0.5f + 5), sz + new Vector2(16, 8)); foreach (var r in _tags) if (r.Intersects(box)) return false; _tags.Add(box.Grow(2)); Boxes++; var rec = Rec; Rec = null; Label(at, text, c, Vector2.Zero, size); Rec = rec; return true;
    }
    /// <summary>A label that steps aside: when it would lie on an earlier one it goes right below it, so that both can be read.</summary>
    public void Apart(Vector3 at, string text, Color c, Vector2 offset, int size = 13)
    {
        if (string.IsNullOrEmpty(text) || !Project(at, out var s)) return; s += offset; var box = BoxOf(s, text, offset, size); for (int i = 0; i < 12; i++) { int hit = _tags.FindIndex(r => r.Intersects(box)); if (hit < 0) break; box.Position = new Vector2(box.Position.X, _tags[hit].End.Y + 1); } _tags.Add(box.Grow(2)); Boxes++; Write(box, text, c, size);
    }
    Rect2 BoxOf(Vector2 s, string text, Vector2 offset, int size) { var sz = _font.GetStringSize(text, HorizontalAlignment.Left, -1, size); return new Rect2(s - new Vector2(offset == Vector2.Zero ? sz.X / 2 + 8 : 8, sz.Y * 0.5f + 5), sz + new Vector2(16, 8)); }
    void Write(Rect2 box, string text, Color c, int size) { DrawStyleBox(Theme_.LabelBox, box); DrawString(_font, new Vector2(box.Position.X + 8, box.Position.Y + 4 + _font.GetAscent(size)), text, HorizontalAlignment.Left, -1, size, c); }
    /// <summary>The boxes of all labels that make room for each other, as last drawn, for tests.</summary>
    public IReadOnlyList<Rect2> Taken => _tags;
    /// <summary>A quiet name without a box, for maps whose colors matter more: it hides nothing but its own letters, and is left out when another one is nearer than this many pixels, or when it is not wholly on the screen (false, so it does not use up a place).</summary>
    public bool Faint(Vector3 at, string text, Color c, int size, float apart)
    {
        if (string.IsNullOrEmpty(text) || !Project(at, out var s)) return false; var sz = _font.GetStringSize(text, HorizontalAlignment.Left, -1, size); var box = new Rect2(s - sz * 0.5f, sz); if (!new Rect2(Vector2.Zero, Size).Encloses(box)) return false; var wide = box.GrowIndividual(apart, apart * 0.6f, apart, apart * 0.6f); foreach (var r in _tags) if (r.Intersects(wide)) return false; _tags.Add(box); Names++;
        var p = new Vector2(box.Position.X, box.Position.Y + _font.GetAscent(size)); DrawStringOutline(_font, p, text, HorizontalAlignment.Left, -1, size, 4, new Color(0.08f, 0.10f, 0.11f, c.A * 0.45f)); DrawString(_font, p, text, HorizontalAlignment.Left, -1, size, c); return true;
    }
    public override void _Draw() { using var _lapse = City.Lapse("draw over the city"); _tags.Clear(); Boxes = Names = 0; if (Cam != null) Paint?.Invoke(this); }

    bool Project(Vector3 p, out Vector2 s) { if (Cam.IsPositionBehind(p)) { s = default; return false; } s = Cam.UnprojectPosition(p); return s.X > -4000 && s.X < 8000 && s.Y > -4000 && s.Y < 8000; }

    public void Line3(Vector3 a, Vector3 b, Color c, float w, bool dashed = false)
    {
        Rec?.Line(a, b, c, w, dashed); // Cut the line at the camera plane so long guides stay visible.
        var f = -Cam.GlobalBasis.Z; var o = Cam.GlobalPosition; float da = (a - o).Dot(f), db = (b - o).Dot(f); const float near = 1f;
        if (da < near && db < near) return; if (da < near) a = a.Lerp(b, (near - da) / (db - da)); else if (db < near) b = b.Lerp(a, (near - db) / (da - db));
        if (!Project(a, out var p) || !Project(b, out var q)) return;
        if (dashed) DrawDashedLine(p, q, c, w, 9, true, true); else DrawLine(p, q, c, w, true);
    }

    public void Poly3(List<Vector3> pts, Color c, float w)
    {
        Rec?.Poly(pts, c, w, false); var run = new List<Vector2>();
        foreach (var p in pts) { if (Project(p, out var s)) run.Add(s); else { if (run.Count > 1) DrawPolyline(run.ToArray(), c, w, true); run.Clear(); } }
        if (run.Count > 1) DrawPolyline(run.ToArray(), c, w, true);
    }

    public void Fill3(IReadOnlyList<Vector3> pts, Color c)
    {
        Rec?.Poly(pts, c, 0, true); var a = new Vector2[pts.Count]; for (int i = 0; i < a.Length; i++) if (!Project(pts[i], out a[i])) return;
        float area = 0; for (int i = 0; i < a.Length; i++) area += a[i].Cross(a[(i + 1) % a.Length]); if (MathF.Abs(area) < 2) return;
        DrawColoredPolygon(a, c);
    }

    public void Ring(Vector3 c, float r, Color col, float w)
    {
        var l = new List<Vector3>(); for (int i = 0; i <= 40; i++) l.Add(c + new Vector3(MathF.Cos(i * MathF.Tau / 40), 0, MathF.Sin(i * MathF.Tau / 40)) * r); Poly3(l, col, w);
    }

    /// <summary>A round handle to click, always the same size on screen.</summary>
    public void Dot(Vector3 at, float r, Color c, Color rim, float w) { Rec?.Dot(at, r, c, rim, w); if (!Project(at, out var s)) return; DrawCircle(s, r + w, rim, true, -1, true); DrawCircle(s, r, c, true, -1, true); }

    /// <summary>So far down that lines below it would end up under the hint and the tray.</summary>
    public bool Low(Vector3 at) => Project(at, out var s) && s.Y > Size.Y - 330;
    public void Label(Vector3 at, string text, Color c, Vector2 offset, int size = 15)
    {
        if (string.IsNullOrEmpty(text)) return; Rec?.Label(at, text, c, offset, size, false); if (!Project(at, out var s)) return; s += offset;
        var sz = _font.GetStringSize(text, HorizontalAlignment.Left, -1, size); var box = new Rect2(s - new Vector2(offset == Vector2.Zero ? sz.X / 2 + 8 : 8, sz.Y * 0.5f + 5), sz + new Vector2(16, 8));
        if (offset.X > 0 && box.Position.X < Size.X - 24 && box.End.X > Size.X - 4) box.Position = new Vector2(Math.Max(4, Size.X - 4 - box.Size.X), box.Position.Y); /* at the right edge what a tool says stays readable */
        DrawStyleBox(Theme_.LabelBox, box); DrawString(_font, new Vector2(box.Position.X + 8, box.Position.Y + 4 + _font.GetAscent(size)), text, HorizontalAlignment.Left, -1, size, c);
    }
}
