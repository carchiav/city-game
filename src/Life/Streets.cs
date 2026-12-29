using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Streets for a camera that moves fast (#188). A street that has just come near has no cars yet: until it has those the equations put there, FarCars goes on drawing it, queue and all, so it is never
/// empty in between. The circle that gets cars runs a little ahead of the camera, long queues and the nearest streets come first, and cars left behind where nobody sees them make room.
/// How many cars belong on a street and how many of them stand comes from OnRoad as everywhere; nothing here changes that. Freeways and ramps have rules of their own (Freeways.cs).
/// </summary>
public partial class Life
{
    /// <summary>For tests: streets as in 4.5, empty until their cars have been sent out.</summary>
    public static bool OldStreets;

    /// <summary>One direction of a street in the circle. Once it has its cars it stays ready until it is out of the circle again.</summary>
    sealed class Street { public int Tries, Seen; public float Since; public bool Ready; }
    /// <summary>A direction that still waits for its cars: how many it needs, and how urgent it is (the smaller, the sooner).</summary>
    struct Lacking { public Need N; public int Goal; public float Rank; public Street State; }
    readonly List<Lacking> _lacking = new(); readonly Dictionary<int, Street> _streets = new(); readonly float[] _rings = new float[32];
    Vector2 _leadAt, _leadPace, /* the middle of the circle at the last count, and the place the player looked at then */ _circleAt, _countAt, /* where and how far streets were drawn last */ _shownAt; float _circleAge, _shownR, _lineReach; int _streetTick;

    /// <summary>For tests: directions of streets that still wait for their cars, and all that are looked after.</summary>
    public (int waiting, int all) StreetState => (_lacking.Count, _streets.Count);

    void ForgetStreets() { _lacking.Clear(); _streets.Clear(); _shownR = 0; }

    /// <summary>Where the player will look in a moment. A jump to another place has no direction, and the circle never runs so far ahead that the place itself is near its edge.</summary>
    Vector2 LeadOf(Vector2 at, float dt, float reach)
    {
        var step = at - _leadAt; _leadAt = at; if (OldStreets) return at; if (step.Length() > Math.Max(300, reach * 0.35f)) _leadPace = Vector2.Zero; else _leadPace = _leadPace.Lerp(step / Math.Max(dt, 0.004f), 1 - MathF.Exp(-dt * 8));
        var lead = _leadPace * 0.35f; float most = reach * 0.25f; if (lead.Length() > most) lead = lead.Normalized() * most; return at + lead;
    }
    /// <summary>Whether the camera crosses the city faster than anybody could look at single cars: 700 metres a second. Only where FarCars draws the streets it has not filled.</summary>
    bool Flies => !OldStreets && FarCars.On && _leadPace.LengthSquared() > 700 * 700;
    /// <summary>Whether the camera has moved so far since the last count that the next one cannot wait for its turn.</summary>
    bool Hurries(Vector2 ahead, float reach, float dt) { _circleAge += dt; return !OldStreets && _circleAge > 0.1f && ahead.DistanceTo(_circleAt) > Math.Max(60, reach * 0.15f); }

    /// <summary>How far cars last when there are too many roads for them, counted from the middle outwards. Coming from the outskirts into the middle of a big city the circle is right at once this way, and not after two seconds in which streets far out take the cars.</summary>
    float Lasts(float reach, float cars) { Array.Clear(_rings); foreach (var q in _near) _rings[Math.Clamp((int)(q.Far / reach * 32), 0, 31)] += q.Cars + q.Light; float sum = 0; for (int i = 0; i < 32; i++) if ((sum += _rings[i]) > cars) return reach * Math.Max(1, i) / 32; return reach; }

    /// <summary>After each count: which streets came near since the last one and need their cars.</summary>
    void ListStreets(Vector2 at, Vector2 ahead)
    {
        _circleAt = ahead; _countAt = at; _circleAge = 0; _lacking.Clear(); if (OldStreets || _away || Empty) return; _streetTick++;
        foreach (var q in _near)
        {
            if (q.E.T.IsPath || q.E.T.Fast) continue; int key = q.E.Id * 2 + q.Way;
            if (!_streets.TryGetValue(key, out var s))
            {
                // A street that has just been built where cars are drawn already is not one that came near: the others around it must not go back to FarCars for it.
                q.E.C.Closest(_shownAt, out float d); _streets[key] = s = new Street { Since = _clock, Ready = _shownR > 0 && d <= _shownR };
            }
            s.Seen = _streetTick; if (s.Ready) continue; int goal = (int)(q.Cars + 0.3f); if (goal < 1) { s.Ready = true; continue; }
            q.E.C.Closest(ahead, out float l); _lacking.Add(new Lacking { N = q, Goal = goal, Rank = l * (q.Queue >= 4 ? 0.6f : 1), State = s });
        }
        foreach (var (key, s) in _streets) if (s.Seen != _streetTick) _streets.Remove(key); _lacking.Sort((a, b) => a.Rank.CompareTo(b.Rank));
    }

    /// <summary>For tests: the nearest streets that still wait, with how many cars they have and need.</summary>
    public string Waits() { string s = ""; foreach (var q in _lacking) { if (s.Length > 260) break; if (q.N.Far > 500) continue; s += $"{q.N.E.Name} at {q.N.Far:0} m {CarsOn(q.N.E, q.N.Way)}/{q.Goal} (queue {q.N.Queue:0}, tries {q.State.Tries}, {q.N.E.T.Kind}); "; } return s; }
    int CarsOn(RoadEdge e, int way) { var n = _count.GetValueOrDefault(e.Id); return way == 0 ? n.c0 : n.c1; }
    /// <summary>Whether a street has its cars, or as many as find a place on it. One that nobody could be sent to yet, because all cars are in use, goes on waiting, and FarCars goes on drawing it.</summary>
    bool Complete(in Lacking q)
    {
        int have = CarsOn(q.N.E, q.N.Way); var s = q.State; return have >= q.Goal * 0.8f || s.Tries >= 12 && have >= q.Goal * 0.4f || s.Tries >= 30 || s.Tries > 0 && _clock - s.Since > 3;
    }

    /// <summary>Sends cars to the streets that wait for them, the most urgent first, before anybody else gets any. It takes its time out of what Spawn has in this frame. Without FarCars (Low and Medium) one could see them appear, so there only while the streets are being filled anyway.</summary>
    void FillStreets(int maxCars)
    {
        if (_lacking.Count == 0 || !FarCars.On && _warm <= 0) return; long began = System.Diagnostics.Stopwatch.GetTimestamp(); double Spent() => System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds; double most = _warm > 0 ? _fillMs * 0.6 : 2.5; maxCars += _fwBand;
        foreach (var q in _lacking)
        {
            if (Cars.Count >= maxCars || Spent() > most) break; var e = q.N.E; int way = q.N.Way; if (!_c.Net.Edges.ContainsKey(e.Id) || CarsOn(e, way) >= q.Goal) continue; if (!Gather(e, way)) { if (!_seeking) q.State.Tries = 99; continue; }
            for (int k = 1, miss = 0; miss < 4 && Cars.Count < maxCars && CarsOn(e, way) < q.Goal; k++)
            {
                if (AddCar(e, way, _c.Traffic.CarTrips, false, false, q.N.Queue, true, Gathered())) { var n = _count.GetValueOrDefault(e.Id); if (way == 0) n.c0++; else n.c1++; _count[e.Id] = n; var b = BlockOf(Flat(e.Pos(e.Length / 2))); var a = _area.GetValueOrDefault(b); a.have++; _area[b] = a; } else { miss++; if (!_seeking) q.State.Tries++; }
                if (Spent() > most) break;
            }
        }
        _fillMs = Math.Max(1.5, _fillMs - Spent());
    }

    /// <summary>Cars of Life are drawn up to the nearest street that still waits, and never past the edge of the circle. The circle shrinks at once and grows over a few frames, so nobody flickers between the two; "at once" when nobody could see it anyway.</summary>
    void Reveal(Vector2 at, float reach, float dt, bool atOnce)
    {
        if (OldStreets) return; float r = reach - at.DistanceTo(_circleAt), moved = at.DistanceTo(_countAt); int n = 0;
        for (int i = 0; i < _lacking.Count; i++) { var q = _lacking[i]; if (Complete(q)) { q.State.Ready = true; continue; } _lacking[n++] = q; if (q.N.Far - moved < r) { q.N.E.C.Closest(at, out float d); r = Math.Min(r, d); } }
        _lacking.RemoveRange(n, _lacking.Count - n); _shownAt = at; if (!FarCars.On || Real <= 0) { _shownR = 0; return; }
        r = Math.Max(1, r); _shownR = atOnce ? r : Math.Min(r, _shownR + reach * 3 * dt); Real = Math.Min(Real, _shownR);
    }

    /// <summary>Whether a car may go because others need its place: it is outside the circle and FarCars draws where it is, so nobody sees it leave. Vehicles on a line and engines stay as long as they always did.</summary>
    bool Spare(Car v, float far, float reach) => far > Real && v.Line == null && v.Fire == null && !v.Urgent && Flat(v.Pos).DistanceTo(_circleAt) > reach * 1.02f;
}
