using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Trips between neighborhoods, one neighborhood at a time. Places that lie close together, seen from it, share one thick line that splits up near its end, like a river and its arms.</summary>
public partial class Game
{
    /// <summary>One line of the picture: to a single neighborhood, or to several that share it.</summary>
    sealed class Arm { public Vector2 P, Fork; public float Out, In, Ride, Car, Near; public Hood H, Top; public int Count = 1; public List<Arm> Arms = new(); public List<Vector3> Line; public float All => Out + In; }
    Arm _tripTree; List<Arm> _arms = new(), _ends = new(); int _tripFor = -1, _tripHoods = -1; double _tripDay = -99; readonly List<(Hood h, float n)> _tripSums = new(); int _tripMore; float _tripRest;

    void Flows(Overlay o)
    {
        var h = SelH ?? (_hasHover && Tool == null ? City.HoodAtSpot(_hover) : null); if (Math.Abs(City.Day - _tripDay) > 3 || _tripHoods != City.HoodVersion) { _tripDay = City.Day; _tripHoods = City.HoodVersion; _tripFor = -1; _tripSums.Clear(); foreach (var a in City.Hoods) if (a.Name != null && a.People + a.Jobs > 8) _tripSums.Add((a, City.Hoods.Sum(b => b == a ? 0 : City.Flow(a, b) + City.Flow(b, a)))); _tripSums.Sort((a, b) => b.n.CompareTo(a.n)); }
        if (h == null) { foreach (var (a, n) in _tripSums) o.Tag(Spot(a), $"{a.Name}    {n:N0} trips a day", Colors.White, 13); return; }
        if (_tripFor != h.Id) { _tripFor = h.Id; PlanTrips(h); } if (_tripTree == null) { o.Tag(Spot(h), $"{h.Name}    no trips to other neighborhoods yet", new Color(1, 0.92f, 0.6f), 14); return; }
        float dim = SelH == null ? 0.7f : 1, all = Math.Max(1, _tripTree.All); foreach (var a in _arms) { float w = 1.8f + 26 * a.All / all; o.Poly3(a.Line, new Color(0.05f, 0.08f, 0.12f, 0.55f * dim), w + 2.4f); } foreach (var a in _arms) o.Poly3(a.Line, new Color(TripColor(a), 0.95f * dim), 1.8f + 26 * a.All / all);
        foreach (var a in _ends) o.Dot(a.Line[^1], 2.5f + 4 * MathF.Sqrt(a.All / all), TripColor(a), new Color(0.05f, 0.08f, 0.12f, 0.8f), 1.5f);
        o.Tag(Spot(h), $"{h.Name}    {_tripTree.All:N0} trips a day, there and back, {TripHow(_tripTree)}", new Color(1, 0.92f, 0.6f), 15);
        // The thick lines first, then the places at their ends: what has no room is left out until the player comes closer.
        foreach (var a in _tripTree.Arms.OrderByDescending(a => a.All)) if (a.Count > 1 && a.All > all * 0.04f) o.Tag(a.Line[^1], $"{a.Top.Name} and {a.Count - 1} near it    {a.All:N0}, {TripHow(a)}", Colors.White, 14);
        int n0 = 0, most = Rig.Shown > 6000 ? 12 : Rig.Shown > 3000 ? 24 : 80; foreach (var a in _ends) if (n0++ < most) o.Tag(a.Line[^1] + Vector3.Up * 12, $"{a.H.Name}    {a.All:N0}", new Color(0.86f, 0.90f, 0.95f), 12);
    }
    /// <summary>How these trips are made: orange where nearly everybody drives, blue where a third or more ride, green where most walk. Thick and orange is where a line would fill up.</summary>
    static Color TripColor(Arm a)
    {
        if (a.Ride + a.Car < a.All * 0.4f) return new Color(0.42f, 0.86f, 0.48f); float t = Math.Clamp(a.Ride / Math.Max(1, a.Ride + a.Car) / 0.36f, 0, 1); var mid = new Color(0.84f, 0.80f, 0.86f); return t < 0.5f ? new Color(1f, 0.58f, 0.18f).Lerp(mid, t * 2) : mid.Lerp(new Color(0.30f, 0.62f, 1f), t * 2 - 1);
    }
    static string TripHow(Arm a) { float s = Math.Max(1, a.All); return $"{a.Ride / s * 100:0}% ride"; }

    void PlanTrips(Hood h)
    {
        _tripTree = null; _arms.Clear(); _ends.Clear(); var o = h.Center; var l = City.Hoods.Where(b => b != h && b.Name != null).Select(b => new Arm { H = b, Top = b, P = b.Center, Out = City.Flow(h, b), In = City.Flow(b, h), Ride = City.How(h, b).ride, Car = City.How(h, b).car, Near = b.Center.DistanceTo(o) }).Where(a => a.All >= 1).OrderByDescending(a => a.All).ToList(); if (l.Count == 0) return;
        // The many tiny ones would only be hair: what makes up 97 of 100 trips is drawn.
        float sum = l.Sum(a => a.All), got = 0; int keep = 0; while (keep < l.Count && keep < 90 && got < sum * 0.97f) got += l[keep++].All; _tripMore = l.Count - keep; _tripRest = sum - got; float outs = l.Sum(a => a.Out), ins = l.Sum(a => a.In), rides = l.Sum(a => a.Ride), cars = l.Sum(a => a.Car); l.RemoveRange(keep, l.Count - keep); _ends.AddRange(l);
        // The two lines that part last, seen from here, are joined first, again and again.
        while (l.Count > 1)
        {
            float low = 0.62f; int x = -1, y = -1; for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { var a = l[i].P - o; var b = l[j].P - o; if (a.Dot(b) <= 0) continue; float c = l[i].P.DistanceTo(l[j].P) / (Math.Min(a.Length(), b.Length()) + 250); if (c < low) { low = c; x = i; y = j; } } if (x < 0) break;
            var p = l[x]; var q = l[y]; var m = new Arm { Out = p.Out + q.Out, In = p.In + q.In, Ride = p.Ride + q.Ride, Car = p.Car + q.Car, P = (p.P * p.All + q.P * q.All) / (p.All + q.All), Near = Math.Min(p.Near, q.Near), Count = p.Count + q.Count, Top = p.Top == p.H && q.H == null ? q.Top : p.All >= q.All ? p.Top : q.Top }; m.Top = new[] { p, q }.Select(s => s.Top).OrderByDescending(t => City.Flow(h, t) + City.Flow(t, h)).First(); m.Arms.Add(p); m.Arms.Add(q); l.RemoveAt(y); l.RemoveAt(x); l.Add(m);
        }
        _tripTree = new Arm { P = o, Fork = o, Out = outs, In = ins, Ride = rides, Car = cars, Arms = l }; foreach (var a in l) Lay(a, o, (a.P - o).Normalized()); _arms.Sort((a, b) => b.All.CompareTo(a.All));
        void Lay(Arm a, Vector2 from, Vector2 dir)
        {
            var to = a.P; if (a.H == null) { var d = (a.P - from).Normalized(); float near = a.Arms.Min(s => (s.P - from).Dot(d)); to = from + d * Math.Max(near * 0.68f, 0); } a.Fork = to; float len = from.DistanceTo(to); var end = len < 1 ? dir : a.H != null ? (to - from).Normalized() : (a.P - from).Normalized(); a.Line = new(); int n = Math.Clamp((int)(len / 60), 2, 28);
            for (int k = 0; k <= n; k++) { float u = (float)k / n, v = 1 - u; var q = from * (v * v * v) + (from + dir * len * 0.38f) * (3 * v * v * u) + (to - end * len * 0.3f) * (3 * v * u * u) + to * (u * u * u); a.Line.Add(new(q.X, Math.Max(City.Hf.Sample(q.X, q.Y), 0) + 8, q.Y)); } _arms.Add(a); foreach (var s in a.Arms) Lay(s, to, end);
        }
    }
}