using Godot;

namespace CityGame;

/// <summary>Colours, fonts and boxes shared by the whole interface.</summary>
public static class Theme_
{
    public static readonly Color Ink = new(0.055f, 0.072f, 0.095f, 0.90f), Raised = new(0.13f, 0.16f, 0.20f, 0.95f), Line = new(1, 1, 1, 0.08f), Text = new(0.93f, 0.95f, 0.97f), Dim = new(0.66f, 0.71f, 0.76f), Accent = new(0.36f, 0.72f, 1f), Good = new(0.42f, 0.83f, 0.50f), Warn = new(1f, 0.76f, 0.30f), Bad = new(1f, 0.42f, 0.36f);
    static Font _font, _bold; static StyleBoxFlat _label; static Theme _theme;
    public static Font Font => _font ??= new SystemFont { FontNames = new[] { "Segoe UI Variable Text", "Segoe UI", "Noto Sans", "Arial", "Ubuntu", "Cantarell", "Liberation Sans", "DejaVu Sans" }, Antialiasing = TextServer.FontAntialiasing.Gray };
    public static Font Bold => _bold ??= new SystemFont { FontNames = new[] { "Segoe UI Variable Text", "Segoe UI", "Noto Sans", "Arial", "Ubuntu", "Cantarell", "Liberation Sans", "DejaVu Sans" }, FontWeight = 640, Antialiasing = TextServer.FontAntialiasing.Gray };

    public static StyleBoxFlat Box(Color c, int radius = 8, int padX = 12, int padY = 8, Color? border = null)
    {
        var b = new StyleBoxFlat { BgColor = c, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius, CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY, AntiAliasing = true };
        if (border is { } x) { b.BorderColor = x; b.SetBorderWidthAll(1); }
        return b;
    }
    public static StyleBoxFlat LabelBox => _label ??= Box(new Color(0.04f, 0.055f, 0.075f, 0.82f), 6, 8, 4);
    public static StyleBoxFlat Panel => Box(Ink, 10, 14, 12, Line);

    public static Theme Get()
    {
        if (_theme != null) return _theme;
        var t = _theme = new Theme { DefaultFont = Font, DefaultFontSize = 15 };
        t.SetStylebox("panel", "PanelContainer", Panel);
        foreach (string k in new[] { "Button", "OptionButton" })
        {
            t.SetStylebox("normal", k, Box(Raised, 7, 12, 7)); t.SetStylebox("hover", k, Box(new Color(0.20f, 0.25f, 0.31f, 0.98f), 7, 12, 7)); t.SetStylebox("pressed", k, Box(new Color(0.16f, 0.42f, 0.64f, 1), 7, 12, 7));
            t.SetStylebox("hover_pressed", k, Box(new Color(0.20f, 0.49f, 0.73f, 1), 7, 12, 7)); t.SetStylebox("disabled", k, Box(new Color(0.10f, 0.12f, 0.15f, 0.7f), 7, 12, 7)); t.SetStylebox("focus", k, new StyleBoxEmpty());
            t.SetColor("font_color", k, Text); t.SetColor("font_hover_color", k, Colors.White); t.SetColor("font_pressed_color", k, Colors.White); t.SetColor("font_disabled_color", k, new Color(1, 1, 1, 0.3f));
        }
        t.SetColor("font_color", "Label", Text);
        t.SetStylebox("panel", "TooltipPanel", Box(new Color(0.04f, 0.055f, 0.075f, 0.96f), 6, 10, 7, Line)); t.SetColor("font_color", "TooltipLabel", Text); t.SetFontSize("font_size", "TooltipLabel", 14);
        t.SetStylebox("normal", "LineEdit", Box(new Color(0.03f, 0.04f, 0.055f, 0.95f), 6, 10, 7, Line)); t.SetStylebox("focus", "LineEdit", Box(new Color(0.03f, 0.04f, 0.055f, 0.95f), 6, 10, 7, Accent));
        t.SetStylebox("slider", "HSlider", Box(new Color(1, 1, 1, 0.12f), 3, 0, 2)); t.SetStylebox("grabber_area", "HSlider", Box(Accent, 3, 0, 2)); t.SetStylebox("grabber_area_highlight", "HSlider", Box(Accent, 3, 0, 2));
        t.SetStylebox("background", "ProgressBar", Box(new Color(1, 1, 1, 0.10f), 4, 0, 0)); t.SetStylebox("fill", "ProgressBar", Box(Accent, 4, 0, 0));
        t.SetStylebox("scroll", "VScrollBar", Box(new Color(1, 1, 1, 0.04f), 4, 4, 0)); t.SetStylebox("grabber", "VScrollBar", Box(new Color(1, 1, 1, 0.22f), 4, 4, 0)); t.SetStylebox("grabber_highlight", "VScrollBar", Box(new Color(1, 1, 1, 0.35f), 4, 4, 0)); t.SetConstant("scrollbar_h_separation", "ScrollContainer", 10); /* air between a bar and what it scrolls, only while there is a bar */
        t.SetConstant("separation", "HBoxContainer", 8); t.SetConstant("separation", "VBoxContainer", 8);
        return t;
    }
}
