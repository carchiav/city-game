using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Right arrows beside a split phase, in a saved city (--city file): goes through a whole round of every junction that has one and looks, with ways drawn for itself, whether anybody else who has green could be in the way;
/// then watches the busiest of them (--spots 2 --secs 25 --hour 17): how many turn right on the arrow while their own light is red, and whether anybody touches. --shot folder: a picture of one that is lit (with a window). --old 1: no arrows, as in 4.5.
/// </summary>
public partial class RightSafe : Node3D
{
    int _bad; City _c; Game _g; static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture); SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { Check("ran to the end", false, e.ToString()); } GD.Print(_bad == 0 ? "RIGHTS SAFE" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    /// <summary>A way through a junction: from the outer or inner lane of one arm to that of another.</summary>
    static Vector2[] Way(RoadNode n, int from, int to, bool right)
    {
        var a = n.Legs[from]; var b = n.Legs[to]; float Lane(in Leg l, bool arrives) { var t = l.E.T; int c = t.Lanes(arrives ? l.Way : 1 - l.Way); float x = t.OneWay ? (right ? c * 0.5f - 0.5f : 0) * t.LaneW : t.MedianHalf + (right ? c - 0.5f : 0.5f) * t.LaneW; return arrives ? -x : x; }
        var p = a.Off(a.Cut, Lane(a, true)); var q = b.Off(b.Cut, Lane(b, false)); var d = -a.Dir(a.Cut); var e = b.Dir(b.Cut); float k = p.DistanceTo(q) * 0.4f; var r = new Vector2[25]; for (int i = 0; i < 25; i++) { float t = i / 24f, u = 1 - t; r[i] = p * (u * u * u) + (p + d * k) * (3 * u * u * t) + (q - e * k) * (3 * u * t * t) + q * (t * t * t); } return r;
    }
    async Task All()
    {
        string file = ShotRig.Arg("city"), shot = ShotRig.Arg("shot", ""); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; Engine.MaxFps = 60; Gfx.Set((GfxPreset)3); while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.HoldHour = Num("hour", "17"); _c.Speed = 2; for (int i = 0; i < 2500 && !_c.Counted; i++) await Frame();
        SignalPhase.OldRights = false; var all = _c.Net.Nodes.Values.Where(n => n.Control == NodeControl.Signals && Enumerable.Range(0, n.Legs.Length).Any(i => SignalPhase.HasRight(n, i) && SignalPhase.RightFor(n, i, new(n.Cycle, n.Green, n.Left0, n.Left1), out _) > 0)).ToList(); int arms = 0, meets = 0, checkedWays = 0; float lit = 0, round = 0;
        foreach (var n in all)
        {
            int k = n.Legs.Length; float was = n.Offset; for (int i = 0; i < k; i++) if (SignalPhase.HasRight(n, i)) arms++; var told = new HashSet<(int, int, int, int)>();
            for (float s = 0; s < n.Cycle; s += 0.5f)
            {
                n.Offset = was + s; for (int i = 0; i < k; i++) if (n.Legs[i].CanArrive) { round += 0.5f; if (SignalPhase.Right(n, i) == 0) lit += 0.5f; }
                for (int i = 0; i < k; i++) for (int t = 0; t < k; t++) if (SignalPhase.Right(n, i, t) < 2) for (int b = 0; b < k; b++) for (int u = 0; u < k; u++)
                {
                    if (b == i || b == u || !n.Legs[b].CanArrive || !n.Legs[u].CanLeave || !n.May(b, u)) continue; bool goes = SignalPhase.State(n, b) < 2 || SignalPhase.Right(n, b, u) < 2; if (!goes || !told.Add((i, t, b, u))) continue; checkedWays++;
                    var x = Way(n, i, t, true); var y = Way(n, b, u, LaneRules.Turn(n, b, u) > 0); bool meet = t == u; for (int e = 0; e < 24 && !meet; e++) for (int f = 0; f < 24 && !meet; f++) meet = Geometry2D.SegmentIntersectsSegment(x[e], x[e + 1], y[f], y[f + 1]).VariantType != Variant.Type.Nil;
                    if (meet) { meets++; if (meets < 8) GD.Print($"      {string.Join(" / ", n.Legs.Select(l => l.E.Name).Distinct())}: the arrow from {i} to {t} meets {b} to {u}"); }
                }
            }
            n.Offset = was;
        }
        Check("nobody who has green can be in the way of a right arrow", meets == 0 && all.Count > 0, $"{all.Count} junctions, {arms} arms with an arrow, lit {lit / Math.Max(1, round):P0} of the time; {checkedWays} pairs of ways, {meets} meet"); if (all.Count == 0) return;
        SignalPhase.OldRights = ShotRig.Arg("old", "") == "1"; int rights = 0, touch = 0, through = 0, walked = 0; foreach (var n in all.OrderByDescending(n => n.Legs.Sum(l => l.E.TotalCars)).Skip((int)Num("first", "0")).Take((int)Num("spots", "2")))
        {
            _g.Rig.Focus = new Vector3(n.P.X, n.Y, n.P.Y); _g.Rig.Dist = 110; _g.Rig.Pitch = 0.95f; _g.Rig.Jump(); var seen = new HashSet<Car>(); var hit = new HashSet<(Car, Car)>(); double t = 0, secs = Num("secs", "25"); int r0 = rights, h0 = through;
            while (t < secs + 6)
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; t += Math.Min(0.1, GetProcessDeltaTime()); if (t < 6) continue; var inside = _g.Life.Cars.Where(v => v.Crossing && v.Node == n && !v.Gone).ToList();
                foreach (var v in inside) if (seen.Add(v)) { through++; if (v.Turn > 0.6f && SignalPhase.State(n, v.From) == 2 && SignalPhase.Right(n, v.From, v.To) < 2) rights++; }
                for (int i = 0; i < inside.Count; i++) for (int j = 0; j < inside.Count; j++) { var p = inside[i]; var q = inside[j]; if (p == q || p.From == q.From || !(p.Turn > 0.6f && SignalPhase.Right(n, p.From, p.To) < 2) || hit.Contains((p, q))) continue; bool meet = false; for (float x = -p.Len / 2 + 0.7f; x < p.Len / 2 - 0.5f && !meet; x += 0.6f) for (float y = -q.Len / 2 + 0.7f; y < q.Len / 2 - 0.5f && !meet; y += 0.6f) meet = (p.Pos + p.Dir * x).DistanceTo(q.Pos + q.Dir * y) < 1.3f; if (meet) { hit.Add((p, q)); GD.Print($"      touch: from {p.From} to {p.To} at {p.V:0} m/s and from {q.From} to {q.To} at {q.V:0} m/s, light {SignalPhase.State(n, q.From)}"); } }
                if (shot != "" && t > 8 && Enumerable.Range(0, n.Legs.Length).FirstOrDefault(i => SignalPhase.Right(n, i) == 0 && SignalPhase.State(n, i) == 2, -1) is >= 0 and var a)
                {
                    var l = n.Legs[a]; _c.Paused = true; float s = l.Cut + 0.8f; var at = l.Off(s, -(l.E.T.Asphalt + 0.75f)); var d = l.Dir(s); System.IO.Directory.CreateDirectory(shot); async Task Save(string name) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{shot}/{name}.png"); }
                    _g.Rig.Focus = new Vector3(n.P.X, n.Y, n.P.Y); _g.Rig.Dist = 70; _g.Rig.Pitch = 0.8f; _g.Rig.Yaw = MathF.Atan2(d.X, d.Y); _g.Rig.Jump(); for (int i = 0; i < 20; i++) await Frame(); await Save("junction"); _g.Rig.Focus = new Vector3(at.X, l.Y(s) + 3.2f, at.Y); _g.Rig.Dist = 9; _g.Rig.Pitch = 0.12f; _g.Rig.Jump(); for (int i = 0; i < 20; i++) await Frame(); await Save("lamp"); GD.Print($"      picture of arm {a} at {n.P.Round()}"); return;
                }
            }
            touch += hit.Count; GD.Print($"      {string.Join(" / ", n.Legs.Select(l => l.E.Name).Distinct())}: {through - h0} cars through, {rights - r0} right on the arrow alone");
        }
        Check("cars use the arrow", rights > 0 || SignalPhase.OldRights, $"{rights} of {through}"); Check("and touch nobody", touch == 0, $"{touch}");
    }
}