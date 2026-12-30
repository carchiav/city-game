using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What the others have selected: their building, road, track, plot or neighborhood glows in their color, with an outline and a word on who looks at what.</summary>
public partial class Game
{
    /// <summary>What this player has selected, as it is sent to the others: 1 building, 2 road, 3 track, 4 plot, 5 neighborhood, 0 nothing. People and cars are left out: every computer draws its own.</summary>
    public (byte kind, int id, Vector2 at) Picked => SelB is { } b ? ((byte)1, b.Id, b.Center) : SelE is { } e ? ((byte)2, e.Id, default) : SelT is { } t ? ((byte)3, t.Id, default) : SelC is { } c ? ((byte)4, 0, c.C) : SelH is { } h ? ((byte)5, h.Id, h.Center) : default;
    Dictionary<Building, int> _theirB = new(); Dictionary<int, int> _theirE = new(); /* slot of the road, seat of the player */ readonly List<Vector3> _said = new(); int _tries;

    /// <summary>How strongly a road glows and for whom: 1 is this player, less is another one. The shader takes it apart again.</summary>
    internal float Glow(int slot) => slot == (SelE?.Slot ?? -1) ? 1 : _theirE.TryGetValue(slot, out int seat) ? Seat(seat) : 0;
    static float Seat(int seat) => (25 * (seat + 1) + 0.5f) / 255;

    /// <summary>Lights up what the others have selected. Costs nothing while that stays the same.</summary>
    public void ShowPicks(IReadOnlyList<Session.Player> others)
    {
        if (City == null || Blds == null || Roads == null) return; var bs = new Dictionary<Building, int>(); var es = new Dictionary<int, int>();
        foreach (var p in others) if (p.Here) { if (p.Pick.kind == 1 && City.Buildings.TryGetValue(p.Pick.id, out var b)) bs.TryAdd(b, p.Seat); else if (p.Pick.kind == 2 && City.Net.Edges.TryGetValue(p.Pick.id, out var e) && e.Slot >= 0) es.TryAdd(e.Slot, p.Seat); }
        Blds.Theirs(bs); if (es.Count == _theirE.Count && es.All(x => _theirE.TryGetValue(x.Key, out int s) && s == x.Value)) return; _theirE = es; PushGlow();
    }

    /// <summary>What a selection is called, or null when it is not there (any more).</summary>
    public string NameOf((byte kind, int id, Vector2 at) k) => k.kind switch
    {
        1 => City.Buildings.TryGetValue(k.id, out var b) ? People.PlaceName(City, b) : null, 2 => City.Net.Edges.TryGetValue(k.id, out var e) ? e.Name ?? e.T.Name : null, 3 => City.Rail.Edges.TryGetValue(k.id, out var t) ? t.Name ?? t.T.Name : null,
        4 => City.Zones.CellAt(k.at) != null ? "an empty plot" : null, 5 => City.HoodById(k.id) is { } h ? h.Name ?? "a new neighborhood" : null, _ => null
    };

    /// <summary>The outlines and labels. Two who look at the same thing share one label.</summary>
    void PaintPicks(Overlay o)
    {
        _said.Clear(); _tries = 0;
        foreach (var g in Party.Others.Where(p => p.Here && p.Pick.kind != 0).GroupBy(p => (p.Pick.kind, p.Pick.id, p.Pick.kind == 4 ? p.Pick.at : default)))
        {
            var first = g.First(); var k = first.Pick; if (NameOf(k) is not { } what) continue; var col = first.C; var at = Vector3.Zero; float Up(Vector2 v) => Math.Max(City.Hf.Sample(v.X, v.Y), 0);
            void Round(IEnumerable<Vector3> l, float w) { _line.Clear(); _line.AddRange(l); if (_line.Count < 2) return; _line.Add(_line[0]); o.Poly3(_line, new Color(0.04f, 0.05f, 0.07f, 0.45f), w + 2.5f); o.Poly3(_line, col, w); }
            void Way(RoadEdge e, float half) { int q = e.C.Links != null ? e.C.Links.Dots : Math.Clamp((int)(e.Length / (e.C.IsArc ? 8 : 40)), 2, 40); var l = new List<Vector3>(); for (int s = -1; s <= 1; s += 2) for (int i = 0; i <= q; i++) l.Add(e.Pos(e.Length * (s < 0 ? i : q - i) / q, half * s) + Vector3.Up * 0.5f); Round(l, 2.5f); at = e.Pos(e.Length / 2) + Vector3.Up * 6; }
            if (k.kind == 1) { var b = City.Buildings[k.id]; Round(b.Ground.Select(v => new Vector3(v.X, Map.On ? Up(v) : b.Y + 0.5f, v.Y)), 2.5f); at = new Vector3(b.Center.X, (Map.On ? Up(b.Center) : b.Y) + BuildingFactory.HeightFor(b.Look, b.Spec.Stage) + 4, b.Center.Y); }
            else if (k.kind == 2) { var e = City.Net.Edges[k.id]; Way(e, e.T.Half); }
            else if (k.kind == 3) { var e = City.Rail.Edges[k.id]; Way(e, Math.Max(2, e.T.Half)); }
            else if (k.kind == 4) { var c = City.Zones.CellAt(k.at); Round(c.P.Select(v => new Vector3(v.X, Up(v) + 0.6f, v.Y)), 2.5f); at = new Vector3(c.C.X, Up(c.C) + 6, c.C.Y); }
            else { var h = City.HoodById(k.id); foreach (var l in Lines(h)) Round(l, 3); at = Spot(h) + Vector3.Up * 14; }
            // Two labels close together on the screen: the later one goes above the earlier one.
            var cam = Rig.Cam; if (cam.IsPositionBehind(at)) continue; var up = cam.GlobalBasis.Y; float px = 2 * MathF.Tan(cam.Fov * MathF.PI / 360) * (at - cam.GlobalPosition).Dot(-cam.GlobalBasis.Z) / Math.Max(1, GetViewport().GetVisibleRect().Size.Y); for (int i = 0; i < _said.Count; i++) { var d = cam.UnprojectPosition(at) - cam.UnprojectPosition(_said[i]); if (MathF.Abs(d.X) < 210 && MathF.Abs(d.Y) < 25) { at += up * px * (26 + d.Y); i = -1; if (_tries++ > 20) break; } } _said.Add(at);
            o.Apart(at, $"{string.Join(", ", g.Select(p => p.Name))}: {what}", col, Vector2.Zero, 13);
        }
    }
}