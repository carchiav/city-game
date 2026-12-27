using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The News window: the front page of the city's newspaper (what is on it: Core/Press.cs).</summary>
public sealed partial class Hud
{
    static readonly Color Paper = new(0.945f, 0.925f, 0.875f), PaperInk = new(0.10f, 0.095f, 0.085f), PaperDim = new(0.40f, 0.375f, 0.33f), PaperLine = new(0.10f, 0.095f, 0.085f, 0.55f);
    static Font _serif, _serifBold, _mast; static Shader _print;
    static Font Serif(bool bold) => bold ? _serifBold ??= new SystemFont { FontNames = new[] { "Georgia", "Cambria", "Times New Roman", "Noto Serif", "Liberation Serif", "DejaVu Serif" }, FontWeight = 700 } : _serif ??= new SystemFont { FontNames = new[] { "Georgia", "Cambria", "Times New Roman", "Noto Serif", "Liberation Serif", "DejaVu Serif" } };
    static Font Mast => _mast ??= new SystemFont { FontNames = new[] { "Old English Text MT", "Palatino Linotype", "Georgia", "Noto Serif", "Liberation Serif", "DejaVu Serif" }, FontWeight = 700 };
    static Color KindInk(int k) => k == 3 ? new Color(0.70f, 0.13f, 0.09f) : k == 2 ? new Color(0.60f, 0.36f, 0.02f) : k == 1 ? new Color(0.10f, 0.42f, 0.20f) : PaperDim;

    static Label Ink(string t, int size, Color c, Font f, bool wrap = true) { var l = L(t, size, c, false, wrap); l.AddThemeFontOverride("font", f); return l; }
    static ColorRect Rule(float h, bool upright = false) => new() { Color = PaperLine, CustomMinimumSize = upright ? new Vector2(h, 0) : new Vector2(0, h), MouseFilter = MouseFilterEnum.Ignore };
    static Button PaperButton(string t, Action a)
    {
        var b = new Button { Text = t, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, SizeFlagsHorizontal = SizeFlags.ShrinkBegin }; b.AddThemeFontSizeOverride("font_size", 13); b.AddThemeFontOverride("font", Theme_.Bold);
        foreach (var (k, c) in new[] { ("normal", new Color(0, 0, 0, 0.06f)), ("hover", new Color(0, 0, 0, 0.14f)), ("pressed", new Color(0, 0, 0, 0.22f)) }) b.AddThemeStyleboxOverride(k, Theme_.Box(c, 4, 9, 4)); foreach (string k in new[] { "font_color", "font_hover_color", "font_pressed_color" }) b.AddThemeColorOverride(k, PaperInk); b.Pressed += a; return b;
    }

    void OpenNews()
    {
        const float wide = 800, inner = wide - 56; var v = Window("", wide); ((Control)v.GetChild(0)).Free(); ((PanelContainer)_window).AddThemeStyleboxOverride("panel", Theme_.Box(Paper, 3, 28, 18)); v.AddThemeConstantOverride("separation", 8);
        var stories = C.FrontPage(); var d = C.Date;
        var close = PaperButton("Close", () => CloseWindow()); close.TooltipText = "Close (Esc)"; close.SizeFlagsVertical = SizeFlags.ShrinkCenter; v.AddChild(Row(Ink($"{d:dddd, MMMM} {d.Day}, {d.Year}", 13, PaperDim, Serif(false), false), Stretch(), close));
        var name = Ink($"The {C.Name} Herald", 42, PaperInk, Mast, false); name.HorizontalAlignment = HorizontalAlignment.Center; name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; name.CustomMinimumSize = new Vector2(inner, 0); v.AddChild(name);
        v.AddChild(Rule(3)); var fold = Rule(1); v.AddChild(fold);

        if (stories.Count == 0) { var q = Ink(C.Population < 20 ? "A town is about to begin" : $"All quiet in {C.Name}", 30, PaperInk, Serif(true)); q.HorizontalAlignment = HorizontalAlignment.Center; v.AddChild(Gap(16)); v.AddChild(q); var t = Ink(C.Population < 20 ? "The first issue comes out when people move in." : "Nothing needs your attention today. The editors went to lunch.", 16, PaperDim, Serif(false)); t.HorizontalAlignment = HorizontalAlignment.Center; v.AddChild(t); v.AddChild(Gap(16)); }
        else
        {
            var lead = stories[0]; if (Photo(lead, new Vector2(inner, 270)) is { } pic) v.AddChild(pic); Tell(v, lead, inner, true);
            var rest = stories.Skip(1).ToList(); for (int i = 0; i < rest.Count; i += 2)
            {
                v.AddChild(Rule(1)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 18); v.AddChild(row); bool pair = i + 1 < rest.Count; float w = pair ? (inner - 37) / 2 : inner;
                for (int k = i; k < Math.Min(i + 2, rest.Count); k++) { if (k > i) row.AddChild(Rule(1, true)); var col = new VBoxContainer { CustomMinimumSize = new Vector2(w, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill }; col.AddThemeConstantOverride("separation", 4); row.AddChild(col); Tell(col, rest[k], w, false); }
            }
        }

        // The city in three numbers, at the foot of the page.
        v.AddChild(Rule(1)); var foot = new HBoxContainer(); v.AddChild(foot); void N(string k, string x) { var c = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Stop }; c.AddThemeConstantOverride("separation", 0); var a = Ink(x, 19, PaperInk, Serif(true), false); var b = L(k, 12, PaperDim); a.HorizontalAlignment = b.HorizontalAlignment = HorizontalAlignment.Center; c.AddChild(a); c.AddChild(b); foot.AddChild(Meaning.TryGetValue(k, out var m) ? Explain(c, k, () => Units.Fill(m)) : c); }
        N("Residents", $"{C.Population:N0}"); N("Unemployment", $"{C.Unemployment * 100:0}%"); N("Average trip to work", $"{C.AvgCommute:0} min");
    }

    /// <summary>Kicker, headline, a sentence or two, and the way there.</summary>
    void Tell(VBoxContainer to, Story s, float w, bool lead)
    {
        var k = L(s.Desk.ToUpperInvariant(), 12, KindInk(s.Kind), true); to.AddChild(k); var h = Ink(s.Head, lead ? 31 : 19, PaperInk, Serif(true)); h.AddThemeConstantOverride("line_spacing", -2); h.CustomMinimumSize = new Vector2(w, 0); to.AddChild(h);
        var t = Ink(s.Text, lead ? 16 : 14, PaperInk, Serif(false)); t.CustomMinimumSize = new Vector2(w, 0); to.AddChild(t); if (lead && s.Help != null) { var a = Ink("What would help: " + s.Help, 14, PaperDim, Serif(false)); a.CustomMinimumSize = new Vector2(w, 0); to.AddChild(a); }
        if (s.Hood != null) to.AddChild(PaperButton("Take me there", () => { CloseWindow(); _g.Map.On = false; _g.SelectHood(s.Hood, s.Need, true); }));
        else if (s.Where is { } p) to.AddChild(PaperButton("Take me there", () => { CloseWindow(); _g.Rig.Follow = null; _g.Life.Following = false; _g.Rig.GoTo(p, Math.Min(_g.Rig.Dist, 320)); }));
        else if (s.Desk == "Money") to.AddChild(PaperButton("Open the books", () => OpenBudget())); else if (s.Desk == "Work") to.AddChild(PaperButton("People and work", () => OpenPeople()));
    }

    /// <summary>A picture of the place in the story: a second camera looks at the city for a moment, and the printer turns it gray.</summary>
    Control Photo(Story s, Vector2 size)
    {
        if (_g.Map.On || DisplayServer.GetName() == "headless") return null; Vector3 at; float far; if (s.Hood != null) { at = _g.Spot(s.Hood); far = 330; } else if (s.Where is { } p) { at = p; far = 120; } else { at = _g.Rig.ShownFocus; far = 600; }
        var view = new SubViewport { Size = new Vector2I((int)size.X * 3 / 2, (int)size.Y * 3 / 2), OwnWorld3D = false, World3D = GetViewport().FindWorld3D(), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X, HandleInputLocally = false, GuiDisableInput = true };
        var cam = new Camera3D { Fov = 38, Near = 1, Far = 9000 }; view.AddChild(cam); var c = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = size, MouseFilter = MouseFilterEnum.Ignore }; c.AddChild(view); float turn = _g.Rig.Cam.GlobalRotation.Y; cam.Position = at + new Vector3(MathF.Sin(turn), 0.55f, MathF.Cos(turn)) * far; cam.LookAtFromPosition(cam.Position, at); cam.Current = true; c.Texture = view.GetTexture();
        _print ??= new Shader { Code = "shader_type canvas_item;\nvoid fragment(){ vec3 c = texture(TEXTURE, UV).rgb; float g = dot(c, vec3(0.30, 0.59, 0.11)); g = clamp((g - 0.5) * 1.22 + 0.54, 0.0, 1.0); COLOR = vec4(mix(vec3(0.10, 0.09, 0.08), vec3(0.96, 0.94, 0.89), g), 1.0); }" }; c.Material = new ShaderMaterial { Shader = _print };
        GetTree().CreateTimer(0.6, true, false, true).Timeout += () => { if (IsInstanceValid(view)) view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled; }; return c;
    }
}
