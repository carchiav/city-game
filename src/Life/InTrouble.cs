using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// What cars and people near the camera do in a disaster. Only to look at: who is hurt, which roads are shut and how the city gets on is worked out in Core/Disasters.
/// Everybody works it out alone from what the city says (the shaking, the damage, the burning ground), so guests see the same kind of thing.
/// Earthquake: cars and people stop while the ground moves, then those from damaged buildings stand out in front of them for a few dates.
/// Wildfire: close to the flames nobody sits outside, whoever is on foot hurries, parked cars drive away, and fire engines stand on the streets nearest to it.
/// </summary>
public partial class Life
{
    /// <summary>For tests: as up to 28 December 2026, when everybody carried on.</summary>
    public static bool Unmoved;

    // ------------------------------------------------------------ the ground shakes

    float _shake = 1e9f, _shakeLong; const float Felt = 0.05f; /* of the pull of the earth: from here on people hold on to something */
    void Rumble(float m, float secs, Vector2 at) { if (!Unmoved && City.Shaking(m, _drawAt.DistanceTo(at)) >= Felt) { _shake = 0; _shakeLong = secs; } }
    /// <summary>Whether somebody stands still because the ground moves. Some notice sooner than others, and not all dare to go on at once.</summary>
    bool Frozen(int seed) { if (_shake > _shakeLong + 8) return false; float a = (People.Mix(seed, 71) & 1023) / 1023f, b = (People.Mix(seed, 72) & 1023) / 1023f; return _shake > 0.3f + 1.1f * a && _shake < _shakeLong + 1.5f + 5.5f * b; }

    /// <summary>A few times a second as far as it costs anything, and nothing at all while no disaster is near.</summary>
    void StepTrouble(float dt, float move, Vector2 at)
    {
        if (move > 0) _shake += dt; if (Unmoved) return; if (_heatFor != _c.ScarsVersion) Heat(); if (_heat.Count > 0 && move > 0) { if ((_flee -= dt) <= 0) { _flee = 0.7f; Flee(at); } } if ((_lineScan -= dt) <= 0) { _lineScan = 2; FireLine(at); } foreach (var f in _fireLine) if (!f.Crew && (f.Eta -= move) <= 0) f.Crew = true;
        if ((_huddle -= dt) <= 0) { _huddle = 0.5f; Huddle(at); }
    }

    // ------------------------------------------------------------ in front of damaged buildings

    float _huddle; readonly Dictionary<int, (Hangout q, float since)> _huddles = new(); const double Outside_ = 10; /* event hours, five dates: until the letter has come and the first crews are at work */
    /// <summary>Those from a damaged building wait on the sidewalk in front of it.</summary>
    void Huddle(Vector2 at)
    {
        bool quake = _c.Trouble is { Kind: Doom.Quake, Stage: >= Disaster.Struck } d && _c.EventHour < d.Strikes + Outside_; if (!quake && _huddles.Count == 0) return; var view = GetViewport()?.GetCamera3D();
        var (most, far, _) = OutLimits; most /= 3; var here = new HashSet<int>(); int n = 0; if (quake && !_away && !Empty && _shake > _shakeLong * 0.6f)
            foreach (var b in _c.BuildingsIn(new Rect2(at, Vector2.Zero).Grow(far)).Where(b => b.Harm >= City.HurtFrom && b.Cause == (byte)Doom.Quake && b.Edge != null && b.Edge.T.HasWalk && !b.Edge.AnyBridge && (b.IsHome || b.Spec.Stage > 1 || b.Civic != null)).OrderBy(b => b.Center.DistanceSquaredTo(at)))
            {
                if (n >= most) break; here.Add(b.Id); if (!_huddles.TryGetValue(b.Id, out var h)) _huddles[b.Id] = h = (new Hangout { B = b, Y = b.Y }, _clock); n += h.q.On.Count; if (h.q.On.Count == 0 && !h.q.Settled && (_shake > 60 /* the camera came later: they stand there already */ || _clock - h.since > 1 + (People.Mix(b.Id, 5) & 7))) { h.q.Settled = true; Gather(h.q, _shake > 60 ? null : view); n += h.q.On.Count; }
            }
        foreach (var (id, h) in _huddles.ToArray()) if (!here.Contains(id)) { foreach (var p in h.q.On) Go(p, view); if (h.q.On.Count == 0) _huddles.Remove(id); }
    }
    /// <summary>Two to four in each little group, one group for every few yards of the front, more for a big building.</summary>
    void Gather(Hangout q, Camera3D view)
    {
        var b = q.B; var e = b.Edge; float wide = Math.Max(6, b.Ground[0].DistanceTo(b.Ground[1])) - 3; int all = Math.Clamp((b.IsHome ? b.Homes * 2 : 6) , 2, 16), groups = Math.Clamp((int)(wide / 5), 1, Math.Max(1, (all + 2) / 4)), left = all; float side = b.EdgeSide;
        for (int g = 0; g < groups && left > 0; g++)
        {
            float s = b.EdgeS + (g - (groups - 1) / 2f) * Math.Min(6, wide / groups) + (People.Mix(b.Id, g + 60) % 100 / 100f - 0.5f); if (s < e.CutA + 1.5f || s > e.Length - e.CutB - 1.5f) continue; if (_c.AtDriveway(e, s, b.EdgeSide)) { s += 4; if (s > e.Length - e.CutB - 1.5f || _c.AtDriveway(e, s, b.EdgeSide)) continue; }
            int seed = People.Mix(b.Id * 61 + g, 3), n = Math.Min(left, 2 + seed % 3), from = Idlers.Count; float turn = seed % 628 / 100f; var mid = e.C.Offset(s, (e.T.WalkOffset + 0.1f) * side); left -= n;
            for (int i = 0; i < n; i++)
            {
                Person p = null; for (int k = 0; k < 5 && p == null; k++) { var x = People.Of(_c, b, People.Mix(seed, i * 9 + k) % Math.Max(4, b.Homes * 2)); if (x.Tie == null && !_outIds.Contains((x.Home, x.Index)) && !Twin(x, from)) p = x; } if (p == null) continue;
                var o = new Vector2(MathF.Cos(turn + i * MathF.Tau / n), MathF.Sin(turn + i * MathF.Tau / n)) * (n == 2 ? 0.42f : 0.62f); var at = mid + o; e.C.Closest(at, out _); int m = People.Mix(seed, i + 30); var to = i > 0 && m % 3 != 0 ? -o : b.Center - at; /* some talk, some look at the house */
                Idlers.Add(new Idler { P = p, At = q, What = Haunt.Street, Party = g, Slot = i, Pos = new Vector3(at.X, e.HeightAt(s) + 0.14f, at.Y), Dir = new Vector3(to.X, 0, to.Y).Normalized(), Phase = m % 997 * 0.031f, Company = 0.9f + m % 101 * 0.002f, Anim = m % 4 == 0 ? PedAnim.Phone : i > 0 && m % 3 != 0 ? PedAnim.Talk : PedAnim.Idle, Show = 1 }); var made = Idlers[^1]; made.Show = view != null && Seen(view, made.Pos) ? 0.01f : 1; q.On.Add(made); _outIds.Add((p.Home, p.Index));
            }
        }
    }

    // ------------------------------------------------------------ a wildfire close by

    int _heatFor; readonly HashSet<int> _heat = new(), _flames = new(); float _flee, _lineScan; const int Warm = 64, Round = 4; static int HeatKey(float x, float z) => (int)MathF.Floor(z / Warm) * 4096 + (int)MathF.Floor(x / Warm);
    /// <summary>Within about 250 m of ground that burns now.</summary>
    bool InHeat(Vector2 p) => _heat.Count > 0 && _heat.Contains(HeatKey(p.X, p.Y));
    void Heat()
    {
        _heatFor = _c.ScarsVersion; _heat.Clear(); _flames.Clear(); if (_c.Trouble is not { Kind: Doom.Wildfire, Letter: 0 }) return; const int T = City.ScarSide; int tn = W.SimN / T;
        foreach (var (k, t) in _c.Scars) for (int i = 0; i < t.Length; i++) if (t[i] > City.Char) _flames.Add(HeatKey((k % tn * T + i % T + 0.5f) * 16, (k / tn * T + i / T + 0.5f) * 16));
        foreach (int id in _c.Aflame) if (_c.Buildings.TryGetValue(id, out var b)) _flames.Add(HeatKey(b.Center.X, b.Center.Y)); foreach (int f in _flames) for (int z = -Round; z <= Round; z++) for (int x = -Round; x <= Round; x++) if (x * x + z * z <= Round * Round + 1) _heat.Add(f + z * 4096 + x);
    }
    /// <summary>For tests: cars that drove away from a fire so far.</summary>
    public int Fled; /// <summary>For tests: how many of these stand in front of damaged buildings, and the fires at the edge of the brush that engines were sent to.</summary>
    public int Huddled => Idlers.Count(i => i.What == Haunt.Street); public int Lines => _fireLine.Count; public bool Close(Vector2 p) => InHeat(p); public bool Still_(int seed) => Frozen(seed);
    /// <summary>People who live close to the flames get into their cars and drive off, a few at a time, to wherever one of their trips goes that is not close to the fire too.</summary>
    void Flee(Vector2 at)
    {
        if (Empty || _away || Cars.Count > Limits.cars + 20) return; int gone = 0; foreach (var (id, bays) in _lotBays)
        {
            if (gone >= 2) return; if (!_c.Buildings.TryGetValue(id, out var b) || !b.IsHome || b.Edge == null || b.Edge.ShutFor > 0 || !InHeat(b.Center) || (People.Mix(id, _tick >> 5) & 7) != 0 || !bays.Any(x => x.Taken && x.Since < 1e8) || !_c.Traffic.CarTrips.TryGetValue(b.Edge.Id, out var l)) continue;
            foreach (var t in l) if (t.From == id && t.Mode == Mode.Car && t.Edges[0] == b.Edge.Id && Safe(t) && Allowed(t, 0) && Rider(t) is { } p) { if (PullOut(b.Edge, t, p, p.Car)) { Fled++; gone++; } break; }
        }
        foreach (var (id, bays) in _kerb) if (_c.Net.Edges.TryGetValue(id, out var e) && e.ShutFor <= 0 && InHeat(Flat(e.Pos(e.Length / 2)))) foreach (var b in bays) if (b.Taken && b.Since < 1e8 && b.E != null && !e.T.Slant && (Mix(b.Id) + (_tick >> 6)) % 23 == 0 && !_goes.Contains(b)) { _goes.Add(b); Fled++; if (++gone >= 3) return; }
    }
    bool Safe(Trip t) => !_c.Buildings.TryGetValue(t.To, out var to) || !InHeat(to.Center);

    readonly List<City.Blaze> _fireLine = new(); bool Burns(City.Blaze f) => _c.Blazes.Contains(f) || _fireLine.Contains(f);
    /// <summary>Where engines stand at a wildfire: at houses that burn, then at the houses nearest to the flames. More of them once crews from other cities are here. The crews of the equations hold the fire; these are how that looks.</summary>
    void FireLine(Vector2 at)
    {
        if (_fireLine.Count > 0) _fireLine.RemoveAll(f => _heat.Count == 0 || !_c.Buildings.ContainsKey(f.B.Id) || f.B.Edge == null || f.B.Edge.ShutFor > 0 || !InHeat(f.B.Center) || f.B.Center.DistanceTo(at) > 1800); if (_heat.Count == 0 || _away || _c.Trouble is not { Kind: Doom.Wildfire } d) return;
        int most = d.Help && _c.EventHour > d.HelpAt + 2 ? 6 : 3; if (_fireLine.Count >= most) return; var stations = _c.FireHousesNear(at, 4500).ToArray(); if (stations.Length == 0) return;
        bool Ok(Building b) => b.Edge != null && b.Edge.ShutFor <= 0 && b.Harm < 1 && !b.Edge.T.Fast && _fireLine.All(f => f.B.Center.DistanceTo(b.Center) > 90); float Near(Building b) { float best = 1e9f; foreach (int k in _flames) best = Math.Min(best, new Vector2((k % 4096 + 0.5f) * Warm, (k / 4096 + 0.5f) * Warm).DistanceTo(b.Center)); return best; }
        var next = _c.Aflame.Select(id => _c.Buildings.GetValueOrDefault(id)).Where(b => b != null && b.Center.DistanceTo(at) < 900 && Ok(b)).OrderBy(b => b.Center.DistanceSquaredTo(at)).FirstOrDefault() ?? _c.BuildingsIn(new Rect2(at, Vector2.Zero).Grow(900)).Where(b => InHeat(b.Center) && Ok(b)).OrderBy(Near).FirstOrDefault(); if (next == null) return;
        var from = stations.OrderBy(s => s.Center.DistanceSquaredTo(next.Center)).First(); _fireLine.Add(new City.Blaze { B = next, Station = from, Eta = Math.Min(40, from.Center.DistanceTo(next.Center) / 11), Fire = 0 });
    }
}
