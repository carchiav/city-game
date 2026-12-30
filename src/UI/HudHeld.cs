using System;
using Godot;

namespace CityGame;

/// <summary>One sentence at the left about what holds the city back the most, with a button that goes there. It is gone when nothing does.</summary>
public partial class Hud
{
    PanelContainer _held; Label _heldText; Button _heldGo; Action _heldAct; ulong _heldNext; City _heldFor;
    void HeldFrame()
    {
        if (_leftBox == null) return; if (_held == null)
        {
            _held = new PanelContainer { CustomMinimumSize = new Vector2(330, 0), Visible = false }; _heldText = L("", 14, null, false, true); _heldText.VerticalAlignment = VerticalAlignment.Center; _heldGo = B("", () => _heldAct?.Invoke()); _heldGo.SizeFlagsVertical = SizeFlags.ShrinkCenter; Go(_heldGo); var row = Row(_heldText, _heldGo); row.AddThemeConstantOverride("separation", 10); _held.AddChild(row); _leftBox.AddChild(_held); _leftBox.MoveChild(_held, _goal.GetIndex() + 1);
        }
        bool show = _g.Playing && !C.Guided && !C.Over; if (!show) { _held.Visible = false; _heldNext = 0; return; } if (_heldFor == C && Time.GetTicksMsec() < _heldNext) return; _heldFor = C; _heldNext = Time.GetTicksMsec() + 4000;
        City.Brake b; using (City.Lapse("held back")) b = C.HeldBack(); _held.Visible = b != null; if (b == null) return; _heldText.Text = b.Text; (_heldGo.Text, _heldAct) = b.Key switch
        {
            "exit" => ("Roads", RoadsAt("Streets").Item2), "links" => ("Roads", RoadsAt("Highways").Item2), "money" or "tax" => ("Money", OpenBudget), "power" or "water" => ("Utilities", Tray("Utilities").Item2), "parks" => ("Parks", Tray("Parks").Item2),
            _ when b.At is { } e => ("Show me", () => { if (!C.Net.Edges.ContainsKey(e.Id)) return; var p = e.C.At(e.Length / 2); _g.Rig.Follow = null; _g.Life.Following = false; _g.Rig.GoTo(new Vector3(p.X, e.HeightAt(e.Length / 2), p.Y), 320); }), _ when b.H is { } h => ("Show me", () => { if (C.Hoods.Contains(h)) _g.SelectHood(h, b.Need, true); }), _ => ("Zones", Tray("Zones").Item2)
        };
    }
}
