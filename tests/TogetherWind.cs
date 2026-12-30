using System; using System.Collections.Generic; using System.Linq; using Godot;
namespace CityGame;
/// <summary>--part wind, with a city whose net is knitted (--knit 1, or saved that way): what players do to a road that winds, by the host and by a guest in turns. Its line has to stay where it is, and everybody has the same city.</summary>
public partial class Together
{
    /// <summary>Roads that wind in a layout: copied, written as text, read again and laid down elsewhere.</summary>
    void Copied()
    {
        int n = 0, same = 0, laid = 0, pieces = 0, own = 0, opts = 0; float off = 0; foreach (var e in _h.Net.Edges.Values.Where(e => e.C.Links != null && e.Length is > 130 and < 260 && !e.AnyBridge && !e.T.IsPath).OrderBy(e => e.Id * 7919 % 1009).Take(25).ToList())
        {
            var mid = (e.C.A + e.C.B) / 2; var l = _h.CopyLayout(mid, 0.4f, new Vector2(e.Length * 0.5f + 20, e.Length * 0.5f + 20), false, false); l.Roads.RemoveAll(q => q.Kind != e.T.Kind || q.C.At(q.C.Length / 2).Length() > 60 || q.C.Links == null); if (l.Roads.Count != 1) continue; n++; l.Roads[0].Opt |= (ushort)RoadOpt.NoParking; var t = Layout.Read(l.Write())[0]; var a = l.Roads[0].C; var b = t.Roads[0].C; if (a.Count() == b.Count() && Enumerable.Range(0, 41).All(i => a.At(a.Length * i / 40).DistanceTo(b.At(b.Length * i / 40)) < 0.03f)) same++;
            var r = new Random(e.Id); for (int i = 0; i < 1500; i++)
            {
                var p = new Vector2(500 + (float)r.NextDouble() * (W.Size - 1000), 500 + (float)r.NextDouble() * (W.Size - 1000)); if (_h.Net.Nearest(p, e.Length * 0.6f + 60, out _) != null) continue; var s = _h.PlanLayout(t, p, 1.1f); if (s.Error != null) continue; if (_h.BuildLayout(t, s, out _) != 0) break; laid++;
                var c = s.At.OutC(b); for (float q = 0; q <= c.Length; q += 3) { _h.Net.Nearest(c.At(q), 5, out float w); var near = _h.Net.Nearest(c.At(q), 5, out w); off = Math.Max(off, near == null ? 99 : near.C.At(w).DistanceTo(c.At(q))); }
                pieces += c.Count(); var all = Enumerable.Range(0, c.Count()).Select(k => _h.Net.Nearest(c.At(c.Start(k) + c.Part(k).Length / 2), 2, out _)).Distinct().ToList(); own += all.Count; opts += all.Count(x => x != null && (x.Opt & RoadOpt.NoParking) != 0); _h.Undo(); break;
            }
        }
        Check("a layout keeps the line of a road that winds", n > 0 && same == n && laid > 0 && off < 0.1f && opts == own, $"{n} copied, {same} the same as text, {laid} laid down, {off * 100:0.0} cm off at most, {pieces} pieces as {own} roads, {opts} of them with what the player had set");
    }
    /// <summary>What the two sides do every few minutes: compare everything and put right what is different.</summary>
    void Heal(string what) { int wrong = 0; for (int i = 0; i < N; i++) for (int round = 0; round < 3; round++) for (int p = 0; p < City.Sync.Parts; p++) { var a = _hs.Answer(_gs[i].Question(p), out int n); wrong += n; if (a != null) _gs[i].FromHost(0, a); } Settle(); GD.Print($"--   compared once more: {wrong} drawers wrong"); Same(what + ", compared once more"); }
    void Wind()
    {
        var r = new Random((int)Num("seed", "5")); var l = _h.Net.Edges.Values.Where(e => (e.C.Links != null || ShotRig.Arg("single") == "1" && !e.T.Fast && !e.T.IsPath) && e.Length > Num("over", "130") && !e.AnyBridge).OrderBy(e => r.Next()).Take((int)Num("roads", "10")).Select(e => e.Id).ToList(); Check("there are roads that wind", l.Count > 0, $"{_h.Net.Edges.Values.Count(e => e.C.Links != null)}"); int n = 0, sides = 0, wide = 0, once = 0;
        foreach (int id in l)
        {
            var me = n++ % 2 == 0 ? _h : _g[0]; if (!me.Net.Edges.TryGetValue(id, out var e)) continue; string who = $"{e.T.Kind} {e.Name} {id}, {e.C.Count()} pieces, {(me == _h ? "host" : "guest")}"; var was = e.C; var kind = e.T; var dots = Enumerable.Range(0, (int)(was.Length / 2) + 1).Select(i => was.At(Math.Min(i * 2f, was.Length))).ToArray(); int homes = me.Buildings.Count;
            float Off(City c) => dots.Max(p => { float b = 99; foreach (var q in c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(1))) { q.C.Closest(p, out float d); b = Math.Min(b, d); } return b; }); bool Whole(City c) => c.Net.Edges.TryGetValue(id, out var q) && Curves.Same(q.C, was) && q.T == kind; bool All(Func<City, bool> f) => f(_h) && _g.All(f);
            // a side street out of it and away again
            RoadPlan pl = null; foreach (float at in new[] { 0.5f, 0.42f, 0.58f, 0.35f, 0.65f }) { foreach (int s in new[] { 1, -1 }) { var p = was.At(at * was.Length); var q = me.Planner.Plan(new List<Curve2> { Curve2.Line(p, p + was.Right(at * was.Length) * s * 55) }, RoadType.Of(RoadKind.Street), 0, 0); if (q.Ok) { pl = q; break; } } if (pl != null) break; }
            if (pl != null && me.BuildRoad(pl) is { Count: > 0 } made)
            {
                sides++; Settle(); int side = made[0].Id; Check($"{who}: a side street, the line stays", All(c => Off(c) < 0.02f) && All(c => c.Net.Edges.ContainsKey(side)), $"{Off(_h) * 1000:0} mm, in {(_h.Net.Edges.ContainsKey(id) ? "one" : "two")}"); Same(who + ": a side street");
                me.Bulldoze(me.Net.Edges[side]); Settle(); var one = _h.Net.Nearest(was.At(was.Length / 2), 1, out _); if (one != null && MathF.Abs(one.Length - was.Length) < 0.5f) once++; Check($"{who}: away again", All(c => Off(c) < 0.02f), $"{one?.C.Count()} pieces, {one?.Length:0.0} of {was.Length:0.0} m"); Same(who + ": away again");
                string a = me.Undo(), b = me.Undo(); Settle(); Check($"{who}: both undone", All(Whole) && me.Buildings.Count == homes, $"{a}, {b}; {homes} and {me.Buildings.Count} buildings"); Same(who + ": both undone");
            }
            else GD.Print($"--   {who}: no place for a side street");
            // another type and back
            if (!me.Net.Edges.TryGetValue(id, out e)) continue; var to = RoadType.Of(kind.Kind == RoadKind.Street ? RoadKind.Road : RoadKind.Street); if (me.UpgradeRoad(e, to, false, out var why)) { wide++; Settle(); Check($"{who}: now {to.Kind}", All(c => Off(c) < 0.02f && c.Net.Nearest(was.At(was.Length / 2), 1, out _)?.T == to)); Same(who + ": another type"); me.Undo(); Settle(); Check($"{who}: and back", All(Whole) && me.Buildings.Count == homes); Same(who + ": and back"); } else GD.Print($"--   {who}: stays as it is: {why}");
            // all of it away and back
            if (!me.Net.Edges.TryGetValue(id, out e)) continue; me.Bulldoze(e); Settle(); Check($"{who}: demolished", All(c => !c.Net.Edges.ContainsKey(id))); string z = me.Undo(); Settle(); Check($"{who}: there again", All(Whole) && me.Buildings.Count == homes, $"{z}; {homes} and {me.Buildings.Count} buildings"); Same(who + ": there again");
        }
        if (ShotRig.Arg("single") != "1") Copied(); Settle(); Heal("roads that wind"); Owned("roads that wind"); GD.Print($"{n} roads, {sides} side streets, {once} of them left one road again, {wide} changed their type");
    }
}