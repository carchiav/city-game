using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Puts every building on the ground: detailed mesh up close, simple one far away, bent to the shape of its lot.</summary>
public partial class BuildingView : Node3D
{
    sealed class View { public MeshInstance3D Near, Far; public int Hash; }
    City _c; readonly HashSet<Building> _todo = new(); Building _lit; MeshInstance3D _ghost; Look _ghostLook = Look.Count;
    static float NearDist => Gfx.Preset switch { GfxPreset.Low => 160, GfxPreset.Medium => 260, GfxPreset.High => 600, _ => 1800 };

    public void Init(City c)
    {
        _c = c; c.BuildingAdded += b => _todo.Add(b); c.BuildingRemoved += Drop; c.BuildingChanged += Refresh; Gfx.Changed += Ranges; foreach (var b in c.Buildings.Values) _todo.Add(b);
    }
    public override void _ExitTree() => Gfx.Changed -= Ranges;
    /// <summary>False until the models of placed buildings are finished.</summary>
    const bool Drawn = true;
    public int Waiting => _todo.Count;

    public override void _Process(double delta)
    {
        if (_todo.Count == 0) return; int done = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); double room = _todo.Count > 300 ? 26 : 3; // milliseconds: a loaded city fills in fast, a growing one never stutters
        foreach (var b in _todo.ToArray())
        {
            if (!_c.Buildings.ContainsKey(b.Id) || b.Civic != null && !Drawn) { _todo.Remove(b); continue; } var m = BuildingFactory.Get(b.Spec); if (m == null) continue;
            Make(b, m); _todo.Remove(b); if (++done % 4 == 0 && sw.Elapsed.TotalMilliseconds > room) break;
        }
    }

    void Make(Building b, BuildingModel m)
    {
        if (b.View is View old) { old.Near?.QueueFree(); old.Far?.QueueFree(); } var v = new View(); b.View = v; var x = b.Xform(); var (wf, wb) = b.Warp(); var box = BuildingFactory.WarpBounds(b.Spec, m, wf, wb); float reach = NearDist + m.Height * 1.5f; var open = new Vector2(OpenSide(b, true), OpenSide(b, false));
        MeshInstance3D New(ArrayMesh mesh, bool near)
        {
            var i = new MeshInstance3D { Mesh = mesh, Transform = x, CustomAabb = box, MaterialOverride = null, GIMode = GeometryInstance3D.GIModeEnum.Disabled }; if (near) i.VisibilityRangeEnd = reach; else i.VisibilityRangeBegin = reach;
            i.SetInstanceShaderParameter("brand", Brands.For(b.Look, b.Wealth, b.Spec.Seed).Id); // BRANDS: the business in this building, for its signs
            i.SetInstanceShaderParameter("lot_size", new Vector2(b.Spec.WidthCells * W.Cell, b.Spec.DepthCells * W.Cell)); i.SetInstanceShaderParameter("warp_front", wf); i.SetInstanceShaderParameter("warp_back", wb); i.SetInstanceShaderParameter("open_sides", open); i.SetInstanceShaderParameter("tint_seed", (b.Id * 0.6180339f + b.Spec.Seed * 0.113f) % 1f); AddChild(i); return i;
        }
        v.Near = New(m.Near, true); if (m.Far != null) v.Far = New(m.Far, false); else v.Near.VisibilityRangeEnd = 0; v.Hash = -1; Refresh(b);
    }

    /// <summary>1 when that side of the lot runs along another street, so its wall gets windows. The first side is on the left of someone facing the lot.</summary>
    float OpenSide(Building b, bool left)
    {
        var g = b.Ground; var mid = left ? (g[0] + g[3]) * 0.5f : (g[1] + g[2]) * 0.5f; var o = mid + (mid - b.Center).Normalized() * 3; var e = _c.Net.Nearest(o, 22, out _, x => x != b.Edge && !x.T.IsPath); if (e == null) return 0; e.C.Closest(o, out float d); return d < e.T.Half + 5 ? 1 : 0;
    }

    void Refresh(Building b)
    {
        if (b.View is not View v) return; float grow = b.State == BuildState.Construction ? Math.Clamp(b.Progress, 0.02f, 0.99f) : 1, power = b.Powered && b.State != BuildState.Abandoned ? 1 : 0, decay = b.State == BuildState.Abandoned ? 1 : Math.Max(b.Burnt > 0.02f ? 0.25f + 0.7f * b.Burnt : 0, b.Wealth == 1 && !b.IsJob ? 0.12f : 0);
        int h = HashCode.Combine((int)(grow * 50), power, (int)(decay * 40), _lit == b); if (h == v.Hash) return; v.Hash = h;
        foreach (var i in new[] { v.Near, v.Far }) { if (i == null) continue; i.SetInstanceShaderParameter("construct", grow); i.SetInstanceShaderParameter("powered", power); i.SetInstanceShaderParameter("decay", decay); i.SetInstanceShaderParameter("highlight", _lit == b ? 1f : 0f); }
        if (!b.Planted && b.State != BuildState.Construction)
        {
            b.Planted = true; var m = BuildingFactory.Get(b.Spec); if (m == null) return; var x = b.Xform(); var (wf, wb) = b.Warp();
            _c.PlantYard(b); foreach (var t in m.Trees) { var q = x * BuildingFactory.WarpPoint(b.Spec, wf, wb, new Vector3(t.X, 0, t.Z)); _c.Trees.Add(_c.Local(new TreeInst { X = q.X, Z = q.Z, Height = t.Height, Rot = t.Rot, Kind = t.Kind })); }
        }
    }

    void Drop(Building b) { _todo.Remove(b); if (b.View is View v) { v.Near?.QueueFree(); v.Far?.QueueFree(); b.View = null; } if (_lit == b) _lit = null; }
    void Ranges() { foreach (var b in _c.Buildings.Values) if (b.View is View { Far: not null } v) { float r = NearDist + (BuildingFactory.Get(b.Spec)?.Height ?? 10) * 1.5f; v.Near.VisibilityRangeEnd = r; v.Far.VisibilityRangeBegin = r; } }
    public void Highlight(Building b) { if (_lit == b) return; var was = _lit; _lit = b; if (was != null) Refresh(was); if (b != null) Refresh(b); }

    BuildingSpec _anySpec; bool _any;
    /// <summary>See-through model of any asset in dev mode.</summary>
    public void GhostAny(BuildingSpec? maybe, float y, Vector2[] quad, float glow)
    {
        if (quad == null || maybe is not { } spec) { if (_ghost != null) _ghost.Visible = false; return; } if (_ghost == null) { _ghost = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transparency = 0.25f }; AddChild(_ghost); }
        if (!_any || !spec.Equals(_anySpec)) { var m = BuildingFactory.Get(spec); if (m == null) return; _anySpec = spec; _any = true; _ghostLook = Look.Count; _ghost.Mesh = m.Near; _ghost.SetInstanceShaderParameter("lot_size", new Vector2(spec.WidthCells * W.Cell, spec.DepthCells * W.Cell)); }
        var t = new Building { Spec = spec, Y = y }; t.SetGround(quad); _ghost.Transform = t.Xform(); _ghost.Visible = true; _ghost.SetInstanceShaderParameter("highlight", 0.5f); _ghost.SetInstanceShaderParameter("decay", 0f);
    }

    /// <summary>See-through model of a building the player is about to place.</summary>
    public void Ghost(CivicDef d, Vector2[] quad, float y, bool ok)
    {
        if (d == null) { if (_ghost != null) _ghost.Visible = false; return; } if (_ghost == null) { _ghost = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transparency = 0.25f }; AddChild(_ghost); }
        var (w, dp) = _c.CivicSize(d.Look); var spec = new BuildingSpec(d.Look, (byte)w, (byte)dp, 4, 2, 1); if (_ghostLook != d.Look) { _ghostLook = d.Look; _any = false; _ghost.Mesh = BuildingFactory.GetNow(spec).Near; _ghost.SetInstanceShaderParameter("lot_size", new Vector2(w * W.Cell, dp * W.Cell)); }
        var t = new Building { Spec = spec, Y = y }; t.SetGround(quad); _ghost.Transform = t.Xform(); _ghost.Visible = true; _ghost.SetInstanceShaderParameter("highlight", ok ? 0.7f : 0f); _ghost.SetInstanceShaderParameter("decay", ok ? 0f : 1f);
    }
}
