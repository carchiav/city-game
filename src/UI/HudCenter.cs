using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What the zoning tray shows for a custom city center: its height, ready-made curves, and the curve itself to pull at.</summary>
public partial class Hud
{
    Control CustomCenter()
    {
        var t = _g.CenterT; bool one = t.Picked >= 0; var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 18); var left = new VBoxContainer(); left.AddThemeConstantOverride("separation", 6); row.AddChild(left);
        left.AddChild(L(one ? "The chosen custom center" : "For the next one you draw", 14, one ? Theme_.Accent : Theme_.Dim)); var curve = new CurveBox { Shape = t.Curve, Top = () => t.Top }; var high = new HBoxContainer(); high.AddThemeConstantOverride("separation", 8); left.AddChild(high);
        string tip = "Nobody builds higher than this in it. Where the curve leaves less room than a zone needs, its lowest building comes, and old towers stay. The heart is where the outline is farthest away on all sides. A center of 100 meters or more gets the modern glass towers"; var s = new HSlider { MinValue = CenterForm.TopMin, MaxValue = CenterForm.TopMax, Step = 1, Value = t.Top, CustomMinimumSize = new Vector2(200, 22), SizeFlagsVertical = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None, TooltipText = tip };
        var n = new SpinBox { MinValue = CenterForm.TopMin, MaxValue = CenterForm.TopMax, Step = 1, Value = t.Top, Suffix = "m", CustomMinimumSize = new Vector2(96, 0), TooltipText = tip }; bool busy = false; void To(double x, bool done) { if (busy) return; busy = true; s.Value = x; n.Value = x; busy = false; t.Shape(top: (float)x); curve.QueueRedraw(); if (done) t.Done(); }
        s.ValueChanged += x => To(x, false); s.DragEnded += _ => t.Done(); n.ValueChanged += x => { To(x, true); n.GetLineEdit().ReleaseFocus(); }; high.AddChild(L("Highest", 14)); high.AddChild(s); high.AddChild(n);
        var falls = new HBoxContainer(); falls.AddThemeConstantOverride("separation", 4); foreach (var (name, c, what) in CenterForm.Falls) { var b = B(name, () => { t.Shape(curve: c); t.Done(); curve.Shape = c; curve.QueueRedraw(); }, null, what); falls.AddChild(b); } left.AddChild(falls); if (one) falls.AddChild(B("Remove", t.Remove, "bulldoze", "Takes this center away. Buildings stay"));
        curve.Moved = c => t.Shape(curve: c); curve.Done = t.Done; row.AddChild(curve); return row;
    }
}

/// <summary>A small picture of a skyline from the heart of a center to its outline. The five dots go up and down with the mouse.</summary>
public partial class CurveBox : Control
{
    public float[] Shape; public Func<float> Top; public Action<float[]> Moved; public Action Done; int _dot = -1, _near = -1; const float L = 46, R = 14, U = 12, D = 22;
    public CurveBox() { CustomMinimumSize = new Vector2(330, 112); MouseFilter = MouseFilterEnum.Stop; TooltipText = "How the height falls off from the heart to the outline. Pull a dot up or down"; }
    Vector2 At(float away, float share) => new(L + (Size.X - L - R) * away, Size.Y - D - (Size.Y - U - D) * share);
    /// <summary>Where a dot stands on the screen.</summary>
    public Vector2 Dot(int i) => At(i / (float)(CenterForm.Dots - 1), Shape[i]);
    int Near(Vector2 p) { int i = (int)MathF.Round((p.X - L) / (Size.X - L - R) * (CenterForm.Dots - 1)); return i >= 0 && i < CenterForm.Dots && MathF.Abs(Dot(i).X - p.X) < 24 ? i : -1; }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { if (b.Pressed) { _dot = Near(b.Position); Pull(b.Position); } else if (_dot >= 0) { _dot = -1; Done?.Invoke(); } AcceptEvent(); }
        else if (e is InputEventMouseMotion m) { if (_dot >= 0) Pull(m.Position); else if (Near(m.Position) is var k && k != _near) { _near = k; QueueRedraw(); } }
    }
    void Pull(Vector2 p) { if (_dot < 0) return; var c = (float[])Shape.Clone(); c[_dot] = Math.Clamp((Size.Y - D - p.Y) / (Size.Y - U - D), 0.05f, 1); Shape = c; Moved?.Invoke(c); QueueRedraw(); }
    public override void _Draw()
    {
        DrawStyleBox(Theme_.Box(new Color(0, 0, 0, 0.25f), 6), new Rect2(Vector2.Zero, Size)); float top = Top(); foreach (float s in new[] { 0f, 0.5f, 1f }) { DrawLine(At(0, s), At(1, s), new Color(1, 1, 1, s == 0 ? 0.3f : 0.1f), 1); DrawString(Theme_.Font, new Vector2(4, At(0, s).Y + 4), $"{top * s:0} m", HorizontalAlignment.Left, -1, 11, Theme_.Dim); }
        for (int i = 0; i < 26; i++) { float a = (i + 0.5f) / 26, h = CenterForm.Share(Shape, a) * (0.80f + 0.20f * ((i * 7 + 3) % 5) / 4f); var q = At(i / 26f, h); DrawRect(new Rect2(q.X + 1, q.Y, (Size.X - L - R) / 26 - 2, Size.Y - D - q.Y), new Color(1f, 0.62f, 0.42f, 0.28f)); }
        var l = new Vector2[49]; for (int i = 0; i < 49; i++) l[i] = At(i / 48f, CenterForm.Share(Shape, i / 48f)); DrawPolyline(l, new Color(1f, 0.72f, 0.45f), 2.2f, true); for (int i = 0; i < CenterForm.Dots; i++) { bool on = i == _dot || i == _near; DrawCircle(Dot(i), on ? 7 : 5, on ? new Color(1f, 0.90f, 0.5f) : Colors.White, true, -1, true); if (on) DrawString(Theme_.Bold, Dot(i) + new Vector2(i > 2 ? -44 : 10, Shape[i] > 0.8f ? 18 : -8), $"{top * Shape[i]:0} m", HorizontalAlignment.Left, -1, 12, Colors.White); }
        DrawString(Theme_.Font, new Vector2(L - 6, Size.Y - 6), "Heart", HorizontalAlignment.Left, -1, 11, Theme_.Dim); DrawString(Theme_.Font, new Vector2(Size.X - R - 34, Size.Y - 6), "Outline", HorizontalAlignment.Left, -1, 11, Theme_.Dim);
    }
}