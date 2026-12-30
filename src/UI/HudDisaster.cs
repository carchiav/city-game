using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Disasters in the menus: how often they come, starting one by hand, and what a building or a road says about its damage.</summary>
public partial class Hud
{
    static readonly (string name, float quake, float fire)[] DoomSizes = { ("Light", 5.2f, 1.6f), ("Strong", 5.8f, 3), ("Severe", 6.6f, 4.6f) }; static int _doomSize = 1;
    static readonly string[] OftenWords = { "Off", "Rare", "Often" };
    /// <summary>Off, Rare, Often: the same three buttons in the menu and for a new city.</summary>
    static HBoxContainer OftenRow(Often now, Action<Often> set)
    {
        var row = new HBoxContainer(); var bs = new List<Button>(); for (int i = 0; i < 3; i++) { int k = i; var b = B(OftenWords[i], () => { set((Often)k); for (int q = 0; q < 3; q++) bs[q].SetPressedNoSignal(q == k); }, null, new[] { "Nothing comes by itself", "About one every seven years", "About one every two years" }[i], true); b.ButtonPressed = (int)now == i; bs.Add(b); row.AddChild(b); } return row;
    }
    public void OpenDisasters()
    {
        var v = Window("Disasters", 380); if (C.Guest) { v.AddChild(L("Only the host can change this.", 14, Theme_.Dim)); return; } v.AddChild(OftenRow(C.Often, C.SetOften)); v.AddChild(Gap()); v.AddChild(L("Start one now", 13, Theme_.Dim)); var row = new HBoxContainer(); var bs = new List<Button>(); for (int i = 0; i < 3; i++) { int k = i; var b = B(DoomSizes[i].name, () => { _doomSize = k; for (int q = 0; q < 3; q++) bs[q].SetPressedNoSignal(q == k); }, null, null, true); b.ButtonPressed = i == _doomSize; bs.Add(b); row.AddChild(b); } v.AddChild(row);
        void One(Doom kind, string name, string icon) { var b = B(name, () => { CloseWindow(); _g.SetTool(new DisasterTool(C, kind, kind == Doom.Quake ? DoomSizes[_doomSize].quake : DoomSizes[_doomSize].fire, Toast, () => _g.SetTool(null))); }, icon); b.CustomMinimumSize = new Vector2(350, 40); v.AddChild(b); } One(Doom.Quake, "Earthquake", "quake"); One(Doom.Wildfire, "Wildfire", "flame");
    }
    PanelContainer _firePanel;
    /// <summary>While a wildfire burns: the one thing the player can do about it, at the top of the screen. It goes when it is done.</summary>
    void FirePanel()
    {
        bool on = C.Trouble is { Kind: Doom.Wildfire, Letter: 0, Help: false, Stage: Disaster.Struck or Disaster.Passing } && _g.Playing && _letter == null; if (!on) { if (_firePanel != null) _firePanel.Visible = false; return; }
        if (_firePanel == null) { _firePanel = new PanelContainer(); AddChild(_firePanel); var b = B(C.Free ? "Call in more crews" : $"Call in more crews, {City.InWords(City.MoreCrews)}", () => C.SendHelp(), "flame", "Crews from other cities come to stop the wildfire"); _firePanel.AddChild(b); _firePanel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 14); _firePanel.GrowHorizontal = GrowDirection.Both; } _firePanel.Visible = true;
    }
    /// <summary>In the panel of a building: what is wrong with it. True when nothing else is worth saying.</summary>
    bool DamageInfo(Building b)
    {
        if (b.Harm <= 0) return false; string by = (Doom)b.Cause switch { Doom.Wildfire => "wildfire", Doom.Flood => "flood", _ => "earthquake" }; if (b.Harm >= 1) { _infoBox.AddChild(L($"Destroyed in the {by}.", 14, Theme_.Bad, false, true)); return true; }
        if (b.Harm >= City.HurtFrom) _infoBox.AddChild(LiveFact("Damage", () => b.Harm <= 0 ? "Repaired" : b.Harm >= City.UnsafeFrom ? "Closed for repairs" : b.Harm >= City.HurtFrom ? "Partly closed" : "Nearly repaired", () => b.Harm >= City.UnsafeFrom ? Theme_.Bad : Theme_.Warn)); return false;
    }
    void DamageInfo(RoadEdge e) { if (e.ShutFor > 0) _infoBox.AddChild(LiveFact(e.Broken ? "Broken bridge" : "Shut for repairs", () => e.ShutFor <= 0 ? "Open again" : $"{MathF.Ceiling(e.ShutFor):0} more day{(e.ShutFor > 1 ? "s" : "")}", () => Theme_.Bad, "Shut for repairs")); }
}

/// <summary>Picks the place where a disaster begins. A copy of the city is saved first.</summary>
public sealed class DisasterTool : ITool
{
    readonly City _c; readonly Doom _kind; readonly float _size; readonly Action<string, int> _toast; readonly Action _done; Vector2 _p; bool _ok; public DisasterTool(City c, Doom kind, float size, Action<string, int> toast, Action done) { _c = c; _kind = kind; _size = size; _toast = toast; _done = done; }
    public string Hint => "Click where it begins. A copy of your city is saved first"; public void Enter() { } public void Exit() { } public bool Cancel() => false; public void Hover(Vector2 p, bool overUi) { _p = p; _ok = !overUi; }
    public void Click(Vector2 p, bool pressed)
    {
        if (!pressed || !_ok) return; string before = _c.Name + (_kind == Doom.Quake ? " before the earthquake" : " before the wildfire"); if (_c.Trouble is { Stage: < Disaster.Told }) { _toast($"Wait until the {_c.Trouble.Name} is over", 2); Sfx.Play("deny"); return; } if (_kind == Doom.Wildfire && !_c.Burns(p)) { _toast("Nothing burns there. Pick dry grass or brush outside town", 2); Sfx.Play("deny"); return; }
        SaveGame.Save(_c, before); if (_c.Start(_kind, _size, p, _c.NewSeed(), true) == null) { _toast(_c.Refused ?? "Not now", 2); Sfx.Play("deny"); return; } _done();
    }
    public void DrawOverlay(Overlay o)
    {
        if (!_ok) return; Vector3 V(Vector2 q) => new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + 1, q.Y); var red = new Color(1, 0.45f, 0.35f); if (_kind == Doom.Quake) { var l = _c.Fault(); for (int i = 0; i + 1 < l.Length; i++) for (int k = 0; k < 24; k++) { var a = l[i].Lerp(l[i + 1], k / 24f); var b = l[i].Lerp(l[i + 1], (k + 0.6f) / 24f); if (W.Inside(a.X, a.Y) && W.Inside(b.X, b.Y)) o.Line3(V(a), V(b), new Color(red, 0.6f), 2); } }
        bool burns = _kind != Doom.Wildfire || _c.Burns(_p); o.Ring(V(_p), 60, burns ? red : new Color(0.7f, 0.7f, 0.7f), 2); o.Label(V(_p), _kind == Doom.Quake ? $"Magnitude {_size:0.0}" : burns ? "Wildfire" : "Nothing burns here", Colors.White, new Vector2(18, -26));
    }
}