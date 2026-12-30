using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What the players see of each other: the camera with its cone of view, the pointer, and whatever they are about to build, in the same blue as one's own.</summary>
public sealed partial class Session
{
    sealed class Shown { public MeshInstance3D Cone, Head, Lot; public MeshInstance3D Zone; public ImmediateMesh ConeMesh; public readonly List<Node3D> Roads = new(); public byte[] Sketch; public BuildingSpec? Spec; public readonly List<Vector3> Foot = new(); public ulong World; public float Tint = 1; public Vector3 A, B; public Quaternion Q = Quaternion.Identity, R = Quaternion.Identity; public float T, Gap = 0.07f, Wide = 500, DA = 500, DB = 500; }
    readonly Dictionary<int, Shown> _shown = new(); static StandardMaterial3D _glass, _solid; byte[] _toldGhost = Array.Empty<byte>(); /// <summary>The player may hide the others' cones, not their pointers.</summary>
    public bool Cones = true;

    /// <summary>The camera and the pointer go out ten times a second, a preview whenever it looks different.</summary>
    void Send()
    {
        if (Others.Count == 0) return; var cam = _g.Rig.Cam; var w = new Wire(); var p = cam.GlobalPosition; var q = cam.GlobalBasis.GetRotationQuaternion(); w.X(ref p); w.W.Write(q.X); w.W.Write(q.Y); w.W.Write(q.Z); w.W.Write(q.W); var size = GetViewport().GetVisibleRect().Size; w.W.Write(cam.Fov); w.W.Write(size.X / Math.Max(1, size.Y)); w.W.Write(_g.Rig.Shown); var focus = _g.Rig.ShownFocus; w.X(ref focus); var at = _g.Pointer; w.W.Write(at != null); var c = at ?? default; w.X(ref c); w.W.Write(Doing()); var k = _g.Picked; w.W.Write(k.kind); w.W.Write(k.id); w.X(ref k.at); Out(Msg.Here, w.Bytes);
        var ghost = Preview(); if (ghost.AsSpan().SequenceEqual(_toldGhost)) return; _toldGhost = ghost; Out(Msg.Ghost, ghost);
    }
    void Out(Msg m, byte[] b) { if (Hosting) { var w = new Wire(); w.W.Write((byte)0); w.W.Write(b); foreach (var p in Others) if (p.In && p.L.Waiting < 1 << 20) p.L.Send(m, w.Bytes); } else if (_host != null && _host.Waiting < 1 << 20) _host.Send(m, b); }
    /// <summary>Someone who tries out where a thing goes: whether it fits there yet is only their business.</summary>
    static bool Trying(Player p) => p.Doing is "Building a road" or "Placing a building" or "Placing a layout" or "Moving a building";
    string Doing() => _g.Tool switch { null => Watched != null ? Watches + Watched.Name : _g.Map.On ? "Looking at the web map" : "", RoadTool t => t.Mode is RoadMode.Upgrade or RoadMode.Extras or RoadMode.Junction or RoadMode.Lanes ? "Changing roads" : "Building a road", ZoneTool => "Zoning", CivicTool or AssetTool => "Placing a building", BulldozeTool => "Demolishing", LineTool => "Drawing a line", LayoutTool => "Placing a layout", LandTool => "Choosing land", TreeTool => "Planting trees", MoveTool => "Moving a building", CenterTool => "Setting a city center", _ => "" };
    void Note(Player p, Msg m, byte[] b)
    {
        if (m == Msg.Ghost) { p.Ghost = b; p.GhostNew = true; return; } var f = new Wire(b); f.X(ref p.Cam); float x = 0, y = 0, z = 0, w = 0; f.X(ref x); f.X(ref y); f.X(ref z); f.X(ref w); var q = new Quaternion(x, y, z, w); p.Look = q.LengthSquared() > 0.5f ? q.Normalized() : Quaternion.Identity; f.X(ref p.Fov); p.Fov = Math.Clamp(p.Fov, 5, 120); f.X(ref p.Aspect); p.Aspect = Math.Clamp(p.Aspect, 0.3f, 5); f.X(ref p.Dist); p.Dist = Math.Clamp(p.Dist, 1, 40000); f.X(ref p.Focus); bool on = f.R.ReadBoolean(); var at = Vector3.Zero; f.X(ref at); p.Cursor = on ? at : null; p.Doing = Clean(f.R.ReadString(), 40); byte kind = f.R.ReadByte(); int id = f.R.ReadInt32(); var spot = Vector2.Zero; f.X(ref spot); p.Pick = (kind, id, spot); if (!p.Here) { p.Here = true; p.Fresh = true; }
    }

    // ------------------------------------------------------------ previews

    byte[] Preview()
    {
        var w = new Wire(); var s = _g.Drawn?.Bytes ?? Array.Empty<byte>(); if (_g.Tool == null) s = Array.Empty<byte>(); if (s.Length > 60000) s = Array.Empty<byte>(); w.W.Write(s.Length); w.W.Write(s);
        var roads = RoadTool.Ghosts.Where(x => IsInstanceValid(x.node) && !x.node.IsQueuedForDeletion() && x.node.IsVisibleInTree()).Take(200).ToList(); w.W.Write((ushort)roads.Count); foreach (var (_, p, col) in roads) { w.W.Write((byte)p.Type.Kind); w.W.Write(col.ToRgba32()); w.W.Write((ushort)p.Pieces.Count); foreach (var k in p.Pieces) { w.W.Write(k.IsArc); var a = k.IsArc ? k.C : k.A; var b = k.IsArc ? Vector2.Zero : k.B; w.X(ref a); if (k.IsArc) { w.W.Write(k.R); w.W.Write(k.A0); w.W.Write(k.Sweep); } else w.X(ref b); } w.W.Write(p.Length); w.W.Write((ushort)p.Y.Length); for (int i = 0; i < p.Y.Length; i++) { w.W.Write(p.Y[i]); w.W.Write(p.Bridge[i]); } }
        var lot = _g.Tool == null ? null : _g.Blds.Held; w.W.Write(lot != null); if (lot is { } l) { var sp = l.spec; w.W.Write((byte)sp.Look); w.W.Write(sp.WidthCells); w.W.Write(sp.DepthCells); w.W.Write(sp.Stage); w.W.Write(sp.Wealth); w.W.Write(sp.Seed); w.W.Write(sp.Park); w.W.Write(sp.Core); w.W.Write(l.y); for (int i = 0; i < 4; i++) { var v = l.quad[i]; w.X(ref v); } w.W.Write(l.light); w.W.Write(l.bad); }
        var (cells, tint) = _g.Zones.Held; int n = cells == null ? 0 : Math.Min(cells.Count, 4000); w.W.Write((ushort)n); if (n > 0) { w.W.Write(tint.ToRgba32()); foreach (var c in cells.Take(n)) { var v = c.C; w.X(ref v); } } return w.Bytes;
    }
    void ShowGhost(Player p, Shown s)
    {
        foreach (var r in s.Roads) if (IsInstanceValid(r)) r.QueueFree(); s.Roads.Clear(); s.Sketch = null; if (s.Lot != null) s.Lot.Visible = false; s.Spec = null; s.Zone.Mesh = null; if (p.Ghost is not { Length: > 0 }) return; var f = new Wire(p.Ghost); s.Sketch = f.R.ReadBytes(f.Count(0, 1 << 17));
        RoadTool.Foreign = true; try
        {
            for (int n = f.R.ReadUInt16(); n > 0; n--)
            {
                var kind = f.R.ReadByte(); var col = new Color(f.R.ReadUInt32()); if (Trying(p)) col = Sketch.Calm(col); var pl = new RoadPlan(); int k = f.R.ReadUInt16(); for (int i = 0; i < k; i++) { bool arc = f.R.ReadBoolean(); var a = Vector2.Zero; f.X(ref a); if (arc) { float r = 0, a0 = 0, sw = 0; f.X(ref r); f.X(ref a0); f.X(ref sw); pl.Pieces.Add(Curve2.Arc(a, r, a0, sw)); } else { var b = Vector2.Zero; f.X(ref b); pl.Pieces.Add(Curve2.Line(a, b)); } }
                f.X(ref pl.Length); int m = f.R.ReadUInt16(); pl.Y = new float[m]; pl.Bridge = new bool[m]; for (int i = 0; i < m; i++) { f.X(ref pl.Y[i]); pl.Bridge[i] = f.R.ReadBoolean(); } if (kind >= RoadType.All.Length || m < 2 || pl.Pieces.Count == 0 || pl.Pieces.Sum(c => c.Length) is not (> 0.1f and < 60000)) continue; pl.Type = RoadType.Of((RoadKind)kind); if (RoadTool.GhostOf(pl, col, _g.Roads, _g.Stage) is { } g) s.Roads.Add(g);
            }
        }
        finally { RoadTool.Foreign = false; }
        if (f.R.ReadBoolean())
        {
            var r = f.R; byte look = r.ReadByte(), wc = r.ReadByte(), d = r.ReadByte(), st = r.ReadByte(), we = r.ReadByte(); int seed = r.ReadInt32(); byte pk = r.ReadByte(), co = r.ReadByte(); float y = 0; f.X(ref y); var quad = new Vector2[4]; for (int i = 0; i < 4; i++) f.X(ref quad[i]); float light = 0, bad = 0; f.X(ref light); f.X(ref bad); if (Trying(p)) bad = 0;
            if (look < (byte)Look.Count && wc is > 0 and < 100 && d is > 0 and < 100) { var spec = new BuildingSpec((Look)look, wc, d, st, we, seed, pk, co); s.Lot = _g.Blds.Stand(s.Lot, spec, y, quad, light, bad); s.Spec = spec; }
        }
        int cells = f.R.ReadUInt16(); if (cells > 0) { var col = new Color(f.R.ReadUInt32()); var l = new List<ZoneCell>(); for (int i = 0; i < cells; i++) { var v = Vector2.Zero; f.X(ref v); if (C.Zones.CellAt(v) is { } cell) l.Add(cell); } _g.Zones.Lay(s.Zone, l, col); }
    }

    // ------------------------------------------------------------ cameras

    void Forget(Player p) { if (!_shown.Remove(p.Seat, out var s)) return; foreach (var n in s.Roads.Append(s.Cone).Append(s.Head).Append(s.Lot).Append(s.Zone)) if (n != null && IsInstanceValid(n)) n.QueueFree(); }
    void ClearView() { StopWatching(); foreach (int k in _shown.Keys.ToArray()) Forget(new Player { Seat = k }); _g.ShowPicks(Array.Empty<Player>()); _toldGhost = Array.Empty<byte>(); }
    Shown Of(Player p)
    {
        if (_shown.TryGetValue(p.Seat, out var s) && s.World == _g.Stage.GetInstanceId()) return s; if (s != null) _shown.Remove(p.Seat); // a new city took the old ones with it
        _glass ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled, DisableFog = true }; _solid ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel, VertexColorUseAsAlbedo = true, EmissionEnabled = true, EmissionEnergyMultiplier = 0.35f, Roughness = 0.6f, DisableFog = true };
        s = _shown[p.Seat] = new Shown { World = _g.Stage.GetInstanceId(), ConeMesh = new ImmediateMesh() }; MeshInstance3D Add(Mesh m, Material mat) { var x = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; _g.Stage.AddChild(x); return x; } s.Cone = Add(s.ConeMesh, _glass); s.Head = Add(Camera(p.C), _solid); s.Zone = Add(null, null); p.GhostNew = p.Ghost != null; return s;
    }
    /// <summary>A small film camera, one metre long, that looks along -Z.</summary>
    static ArrayMesh Camera(Color c)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color k) { foreach (var v in new[] { a, b, d, a, d, e }) { st.SetColor(k); st.AddVertex(v); } }
        void Box(Vector3 lo, Vector3 hi, Color k, float front = 1) { Vector3 P(int i) { var v = new Vector3((i & 1) > 0 ? hi.X : lo.X, (i & 2) > 0 ? hi.Y : lo.Y, (i & 4) > 0 ? hi.Z : lo.Z); if ((i & 4) == 0) { var m = (lo + hi) / 2; v.X = m.X + (v.X - m.X) * front; v.Y = m.Y + (v.Y - m.Y) * front; } return v; } Quad(P(0), P(1), P(3), P(2), k); Quad(P(5), P(4), P(6), P(7), k); Quad(P(4), P(0), P(2), P(6), k); Quad(P(1), P(5), P(7), P(3), k); Quad(P(2), P(3), P(7), P(6), k); Quad(P(4), P(5), P(1), P(0), k); }
        Box(new(-0.24f, -0.24f, -0.2f), new(0.24f, 0.24f, 0.5f), c); Box(new(-0.13f, -0.13f, -0.5f), new(0.13f, 0.13f, -0.2f), c.Darkened(0.45f), 1.9f); Box(new(-0.10f, 0.24f, -0.12f), new(0.10f, 0.44f, 0.14f), c.Darkened(0.25f)); Box(new(-0.10f, 0.24f, 0.18f), new(0.10f, 0.44f, 0.44f), c.Darkened(0.25f)); st.GenerateNormals(); return st.Commit();
    }
    void View(float dt)
    {
        if (_g.Stage == null || _g.Roads == null) return; var me = _g.Rig.Cam.GlobalPosition; float k = 1 - MathF.Exp(-dt * 12); foreach (var p in Others)
        {
            if (!p.Here) continue; var s = Of(p); if (p.Fresh || p.SeenCam.DistanceTo(p.Cam) > 4000) { p.Fresh = false; p.SeenCam = p.Cam; p.SeenLook = p.Look; p.SeenDist = p.Dist; p.SeenCursor = p.Cursor ?? p.Focus; } if (p.Cam != s.B || p.Look != s.R || p.Dist != s.DB) { s.Gap += (Math.Clamp(s.T, 0.03f, 0.25f) - s.Gap) * 0.25f; s.A = p.SeenCam; s.Q = p.SeenLook; s.B = p.Cam; s.R = p.Look; s.DA = p.SeenDist; s.DB = p.Dist; s.T = 0; } s.T += dt; float on = Math.Min(1, s.T / (s.Gap * 1.15f)); /* evenly from one message to the next, else the camera hops */ p.SeenCam = s.A.Lerp(s.B, on); p.SeenLook = s.Q.Slerp(s.R, on).Normalized(); p.SeenDist = Mathf.Lerp(s.DA, s.DB, on); if (p.Cursor is { } cur) p.SeenCursor = p.SeenCursor.DistanceTo(cur) > 3000 ? cur : p.SeenCursor.Lerp(cur, 1 - MathF.Exp(-dt * 18));
            if (p.GhostNew) { p.GhostNew = false; try { ShowGhost(p, s); } catch (Exception e) { GD.PushWarning($"A preview could not be drawn: {e.Message}"); p.Ghost = null; s.Sketch = null; } } else if (s.Spec is { } sp && s.Lot == null) p.GhostNew = true;
            s.Wide += (p.Dist - s.Wide) * k; float away = me.DistanceTo(p.SeenCam); s.Head.Visible = away > 6 && !_g.Map.On; s.Head.GlobalTransform = new Transform3D(new Basis(p.SeenLook).Scaled(Vector3.One * Math.Clamp(away * 0.035f, 1.2f, 160)), p.SeenCam); ConeOf(p, s, away);
        }
        _g.ShowPicks(Others); Along();
    }

    // ------------------------------------------------------------ watching along

    /// <summary>The player whose view this one shares at the moment, or null.</summary>
    public Player Watched { get; private set; } int _touched; const string Watches = "Watching ";
    /// <summary>From now on this view shows what the other one sees, until the player moves it. Gives back why not, or null.</summary>
    public string Watch(Player p)
    {
        if (p == null || !On || !Others.Contains(p) || !p.Here) return "Not in the city yet"; if (Circle(p)) return $"{p.Name} is watching you"; _g.Life.Following = false; Watched = p; _touched = _g.Rig.Touched; _g.Rig.Follow = _g.Rig.Focus; Changes++; return null;
    }
    public void StopWatching() { if (Watched == null) return; Watched = null; if (_g.Rig != null && _g.Life is not { Following: true }) _g.Rig.Follow = null; Changes++; }
    /// <summary>Whether this player watches somebody who, maybe by way of the third, watches us: two views that follow each other never come to rest.</summary>
    bool Circle(Player p) { for (int i = 0; i < Top && p != null; i++) { if (!p.Doing.StartsWith(Watches)) return false; string who = p.Doing[Watches.Length..]; if (who == Me.Name) return true; p = Others.Find(o => o.Name == who); } return false; }
    void Along()
    {
        if (Watched is not { } p) return; if (!Others.Contains(p) || !p.Here || _g.Rig.Touched != _touched || _g.Rig.Follow == null || _g.Life.Following || Circle(p)) { StopWatching(); return; }
        var back = p.SeenLook * Vector3.Back; var r = _g.Rig; r.Follow = p.SeenCam - back * p.SeenDist; r.Dist = p.SeenDist; r.Pitch = Math.Clamp(MathF.Asin(Math.Clamp(back.Y, -1, 1)), 0.04f, 1.55f); r.Yaw += Mathf.AngleDifference(r.Yaw, MathF.Atan2(back.X, back.Z));
    }
    /// <summary>The picture of the other player as a tent from the camera down to the ground. Where they look at the sky or the horizon it ends some way beyond what they look at.</summary>
    /// <summary>How much of a cone shows: all of it up close, less the farther its player zooms out, nothing once it would lie over the whole city.</summary>
    static float Clear(float dist) { float f = Math.Clamp(MathF.Log(1800 / Math.Max(dist, 1)) / MathF.Log(1800 / 350f), 0, 1); return f * f * (3 - 2 * f); }
    void ConeOf(Player p, Shown s, float away)
    {
        s.ConeMesh.ClearSurfaces(); s.Foot.Clear(); const int side = 6; float tan = MathF.Tan(p.Fov * MathF.PI / 360), far = Math.Clamp(p.Dist * 2.6f, 60, 9000), floor = Math.Max(0, C.Hf.Sample(Math.Clamp(p.Focus.X, 0, W.Size), Math.Clamp(p.Focus.Z, 0, W.Size))); var b = new Basis(p.SeenLook); var corner = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
        for (int i = 0; i < 4; i++) for (int j = 0; j < side; j++)
            {
                var q = corner[i].Lerp(corner[(i + 1) % 4], j / (float)side); var d = b * new Vector3(q.X * tan * p.Aspect, q.Y * tan, -1); float t = far; if (d.Y < -0.001f) t = Math.Min(far, Math.Max(1, (p.SeenCam.Y - floor) / -d.Y)); var at = p.SeenCam + d * t; if (W.Inside(at.X, at.Z)) { float g = Math.Max(0, C.Hf.Sample(at.X, at.Z)) + 1.5f; if (at.Y < g || at.Y - g < 25 && t < far) at.Y = g; } s.Foot.Add(at);
            }
        s.Cone.Visible = Cones && p != Watched && !_g.Map.On && away > 12; if (!s.Cone.Visible) return; /* seldom more than a breath of color: whoever works under a cone still has to see the city */ float inside = Within(s.Foot, _g.Rig.Cam.GlobalPosition) || Within(s.Foot, _g.Rig.ShownFocus) ? 0.4f : 1; s.Tint += (inside * Clear(s.Wide) - s.Tint) * 0.1f; if (s.Tint < 0.01f) { s.Cone.Visible = false; return; } var top = new Color(p.C, 0.30f * s.Tint); var low = new Color(p.C, 0.045f * s.Tint); s.ConeMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles); for (int i = 0; i < s.Foot.Count; i++) { s.ConeMesh.SurfaceSetColor(top); s.ConeMesh.SurfaceAddVertex(p.SeenCam); s.ConeMesh.SurfaceSetColor(low); s.ConeMesh.SurfaceAddVertex(s.Foot[i]); s.ConeMesh.SurfaceSetColor(low); s.ConeMesh.SurfaceAddVertex(s.Foot[(i + 1) % s.Foot.Count]); } s.ConeMesh.SurfaceEnd();
    }
    static bool Within(List<Vector3> l, Vector3 p) { bool on = false; for (int i = 0, j = l.Count - 1; i < l.Count; j = i++) if (l[i].Z > p.Z != l[j].Z > p.Z && p.X < (l[j].X - l[i].X) * (p.Z - l[i].Z) / (l[j].Z - l[i].Z) + l[i].X) on = !on; return on; }
    /// <summary>Names, pointers and the outline of what the others see, over the city and over the web map.</summary>
    public void Draw(Overlay o)
    {
        if (!On) return; foreach (var p in Others)
        {
            if (!p.Here || !_shown.TryGetValue(p.Seat, out var s)) continue; if (s.Sketch is { Length: > 0 } q) try { Sketch.Draw(q, o, Trying(p)); } catch (Exception) { s.Sketch = null; }
            if (s.Foot.Count > 2 && Cones && p != Watched && Clear(s.Wide) is > 0.02f and var seen) o.Poly3(s.Foot.Append(s.Foot[0]).ToList(), new Color(p.C, 0.55f * seen), 1.5f); float away = _g.Rig.Cam.GlobalPosition.DistanceTo(p.SeenCam); if (away > 20 && !_g.Map.On) o.Apart(p.SeenCam + Vector3.Up * Math.Clamp(away * 0.035f, 1.2f, 160) * 0.95f, p.Name, p.C, Vector2.Zero, 13);
            if (p.Cursor == null) continue; var at = p.SeenCursor + Vector3.Up * 0.3f; o.Dot(at, 5, p.C, new Color(0.05f, 0.07f, 0.09f, 0.9f), 2); o.Apart(at, p.Doing == "" ? p.Name : $"{p.Name}  {char.ToLower(p.Doing[0])}{p.Doing[1..]}", p.C, new Vector2(16, 14), 13);
        }
    }
    /// <summary>For tests: how many see-through roads of another player are on screen.</summary>
    public int GhostRoads(Player p) => _shown.TryGetValue(p.Seat, out var s) ? s.Roads.Count : 0;
    /// <summary>Takes this player's view to where another one looks.</summary>
    public void Visit(Player p) { if (!p.Here) return; _g.Life.Following = false; _g.Rig.Follow = null; var f = p.Focus; _g.Rig.GoTo(f, Math.Clamp(p.Dist, 60, 6000)); }
}