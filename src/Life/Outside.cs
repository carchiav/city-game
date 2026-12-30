using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Somebody who is outside for a while without going anywhere: at home on the balcony, porch or terrace, or in a park.</summary>
public sealed class Idler : Actor
{
    internal Life.Hangout At; internal Haunt What; internal PedAnim Anim; internal int Party, Slot; internal float Phase, Show, Leave = -1, Company; internal bool Sits;
    // Strollers only: where on their path, which way, how fast, how far to the side, and a rest at the end of it.
    internal Life.Trail Way; internal float S, V, Lat, Side, Rest; internal int Go = 1;
    internal float Tall => Anim is PedAnim.Sit or PedAnim.SitPhone ? 1 : P.Scale;
    public override void Ahead(City c, List<Vector3> l) { }
    /// <summary>For tests: at home or in a park, walking, sitting, how solid they are, and the building or park.</summary>
    public bool Home => What <= Haunt.Court; public bool Walks => Way != null; public bool Seated => Anim is PedAnim.Sit or PedAnim.SitPhone; public float Shown => Show; public Building Of => At.B; public string Where => What.ToString();
}

/// <summary>
/// People outside at home and in parks near the camera. Who is out follows from the building, the day and the hour, so the same place always shows
/// the same people. Each building kind knows its own places (OutPlan); here they are turned to the world and filled. Nothing is saved.
/// </summary>
public partial class Life
{
    public readonly List<Idler> Idlers = new(); /// <summary>Turns all of this off, for tests.</summary>
    public bool NobodyOut; /// <summary>Tests can choose the day of the week: 0 is Monday.</summary>
    public static int? HoldWeekday, HoldMost; /// <summary>For tests: milliseconds for choosing who is out, in all and at worst, and for moving them.</summary>
    public static double OutChoose, OutWorst, OutMove;

    /// <summary>One building or park near the camera with its places in the world.</summary>
    internal sealed class Hangout
    {
        public Building B; public BuildingSpec Shape; public Vector2[] Ground; public float Y, D, Pull = -1; public double PullAt; public bool Park, Settled; public Vector3 Mid; public OutPlan Plan; public Vector3[] Pos, Dir; public bool[] Ok; public Trail[] Ways; public readonly List<Idler> On = new(); public List<Building> Homes;
    }
    /// <summary>A path in a park, turned to the world.</summary>
    internal sealed class Trail
    {
        public Vector3[] P; public float[] At; public bool Loop, Wide; public float Length => At[^1];
        public Vector3 On(float s, out Vector3 dir) { int lo = 0, hi = P.Length - 1; s = Math.Clamp(s, 0, Length); while (lo < hi - 1) { int m = (lo + hi) / 2; if (At[m] <= s) lo = m; else hi = m; } var d = P[hi] - P[lo]; d.Y = 0; dir = d.Normalized(); return P[lo].Lerp(P[hi], (s - At[lo]) / Math.Max(0.001f, At[hi] - At[lo])); }
    }
    readonly Dictionary<int, Hangout> _places = new(); readonly List<Hangout> _round = new(); readonly List<int> _oldPlaces = new(); readonly HashSet<(int, int)> _outIds = new(); float _outScan; Vector3 _outAt = new(1e9f, 0, 0); float _outList, _thin = 1; int _outFrom; bool _outFresh = true;

    /// <summary>How many at most, and how far from the camera.</summary>
    static (int most, float home, float park) OutLimits => Gfx.Preset switch { GfxPreset.Low => (70, 130, 150), GfxPreset.Medium => (180, 190, 230), GfxPreset.High => (360, 260, 360), _ => (1000, 480, 700) };

    // ------------------------------------------------------------ when

    // Share of the places in use in each hour of the day, 1 at the busiest moment of the week. Weekend is Saturday and Sunday.
    static readonly float[] HomeDay = { .01f, 0, 0, 0, 0, 0, .02f, .06f, .06f, .04f, .04f, .04f, .06f, .06f, .06f, .09f, .18f, .36f, .56f, .66f, .62f, .40f, .18f, .05f };
    static readonly float[] HomeEnd = { .05f, .01f, 0, 0, 0, 0, .01f, .05f, .16f, .26f, .26f, .20f, .22f, .26f, .30f, .36f, .50f, .68f, .88f, 1, .96f, .74f, .44f, .18f };
    static readonly float[] ParkDay = { 0, 0, 0, 0, 0, .02f, .08f, .14f, .16f, .22f, .34f, .46f, .54f, .50f, .46f, .54f, .64f, .74f, .74f, .56f, .12f, 0, 0, 0 };
    static readonly float[] ParkEnd = { 0, 0, 0, 0, 0, .01f, .05f, .12f, .26f, .46f, .68f, .86f, .95f, 1, 1, 1, 1, .95f, .84f, .60f, .12f, 0, 0, 0 };
    static readonly float[] PlayDay = { 0, 0, 0, 0, 0, 0, 0, 0, .04f, .10f, .16f, .16f, .10f, .08f, .22f, .85f, 1, .85f, .50f, .18f, .02f, 0, 0, 0 };
    static readonly float[] PlayEnd = { 0, 0, 0, 0, 0, 0, 0, .02f, .14f, .42f, .78f, .95f, .80f, .80f, .95f, 1, 1, .85f, .50f, .18f, .02f, 0, 0, 0 };
    /// <summary>After dark a few stay under the lamps.</summary>
    static readonly float[] LampShare = { .03f, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, .30f, .26f, .16f, .08f };

    /// <summary>The day of the week by the clock on the streets: 0 is Monday. The small hours belong to the night before.</summary>
    static int Weekday(City c, float hour, out int day) { day = (int)Math.Floor(c.Clock / 24) + 700 - (hour < 4 ? 1 : 0); return HoldWeekday ?? day % 7; }
    internal static float OutShare(Haunt what, float hour, int weekday, bool lit)
    {
        bool end = weekday >= 5; if (what <= Haunt.Court) { float a = Junctions.At(HomeDay, hour), b = Junctions.At(HomeEnd, hour), late = Math.Clamp((hour - 15) / 2, 0, 1); if (hour < 4) late = 1; return weekday == 4 ? Mathf.Lerp(a, b, late) : weekday == 6 ? Mathf.Lerp(b, a, late * 0.35f) : end ? b : a; }
        return Junctions.At(what == Haunt.Play ? end ? PlayEnd : PlayDay : end ? ParkEnd : ParkDay, hour) + (lit ? Junctions.At(LampShare, hour) : 0);
    }
    static float Luck(int a, int b, int c, int d) => (People.Mix(People.Mix(a, b * 31 + 7), c * 131 + d) & 0xffff) / 65536f;

    // ------------------------------------------------------------ every frame

    void StepOutside(float dt, float move, Vector3 cam, bool near)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); if (NobodyOut || !near && _places.Count > 0) { if (_places.Count > 0) ClearOutside(); if (NobodyOut) return; }
        _outList -= dt; if ((_outScan -= dt) <= 0 && near) { _outScan = 0.5f; ChooseOutside(cam); double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; OutChoose += ms; OutWorst = Math.Max(OutWorst, ms); t0 = System.Diagnostics.Stopwatch.GetTimestamp(); }
        for (int i = Idlers.Count - 1; i >= 0; i--)
        {
            var p = Idlers[i]; if (p.Leave >= 0) { if ((p.Leave -= dt) < 0) p.Leave = 0; if (p.Leave == 0 && (p.Show -= dt / 1.1f) <= 0) { Drop(i); continue; } } else if (p.Show < 1) p.Show = Math.Min(1, p.Show + dt / 1.1f); if (p.Way != null && move > 0) { if (Frozen(p.P.Seed)) HoldOn(p, Math.Min(move, 0.7f)); else Wander(p, Math.Min(move, 0.7f)); }
        }
        OutMove += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
    }
    void ClearOutside() { for (int i = Idlers.Count - 1; i >= 0; i--) Drop(i); _places.Clear(); _round.Clear(); _huddles.Clear(); _outList = 0; _outFresh = true; }
    /// <summary>For tests: forgets who is out and fills every place again for this hour.</summary>
    public void Refill() { ClearOutside(); _outScan = 0; }
    void Drop(int i) { var p = Idlers[i]; Idlers[i] = Idlers[^1]; Idlers.RemoveAt(Idlers.Count - 1); p.At.On.Remove(p); _outIds.Remove((p.P.Home, p.P.Index)); p.Gone = true; if (p != Selected) return; if (_c.Buildings.ContainsKey(p.At.B.Id)) { Selected = null; Inside = p.At.B; _lastWhy = p.Home ? Purpose.Shop : Purpose.Leisure; _indoors = 5; SelectionChanged?.Invoke(); } else Reroute(p); }

    static void HoldOn(Idler p, float dt) { p.V = Mathf.MoveToward(p.V, 0, dt * 2.5f); if (p.V < 0.05f) { p.V = 0; p.Phase += dt; return; } var w = p.Way; p.S += p.V * dt * p.Go; p.S = w.Loop ? Mathf.PosMod(p.S, w.Length) : Math.Clamp(p.S, 0, w.Length); p.Phase += p.V * dt / PedRenderer.AnimSpeed(PedAnim.Walk, p.P.Female); Follow(p, dt); } static void Wander(Idler p, float dt)
    {
        var w = p.Way; float natural = PedRenderer.AnimSpeed(PedAnim.Walk, p.P.Female); if (p.Rest > 0) { p.Rest -= dt; p.V = Mathf.MoveToward(p.V, 0, dt * 2.5f); if (p.V < 0.05f) { p.V = 0; p.Phase += dt; } if (p.Rest <= 0) p.Go = -p.Go; } else p.V = Mathf.MoveToward(p.V, natural * 0.88f, dt * 1.6f);
        p.S += p.V * dt * p.Go; if (w.Loop) p.S = Mathf.PosMod(p.S, w.Length); else if (p.Rest <= 0 && (p.Go > 0 ? w.Length - p.S : p.S) < 0.6f) p.Rest = 4; p.Phase += p.V * dt / natural; Follow(p, dt);
    }
    /// <summary>People keep to the right of the path, so those who meet walk past each other.</summary>
    static void Follow(Idler p, float dt)
    {
        var at = p.Way.On(p.S, out var d); d *= p.Go; float want = p.Side * p.Go; p.Lat = dt > 9 ? want : Mathf.MoveToward(p.Lat, want, dt * Math.Max(0.02f, p.V) * 0.5f); var r = new Vector3(-d.Z, 0, d.X) * p.Go; p.Pos = at + r * p.Lat; if (p.V < 0.1f && dt < 9) return; p.Dir = dt > 9 || p.Dir.LengthSquared() < 0.01f ? d : Toward(p.Dir, d, Math.Min(1, dt * 4));
    }
    /// <summary>Turns on the spot from one level direction to another. By the angle, because Slerp throws when both are the same, and that is what they are along a straight path.</summary>
    static Vector3 Toward(Vector3 from, Vector3 to, float t) { if (to.LengthSquared() < 0.01f) return from; float a = Mathf.LerpAngle(MathF.Atan2(from.X, from.Z), MathF.Atan2(to.X, to.Z), t); return new(MathF.Sin(a), 0, MathF.Cos(a)); }

    int DrawOutside(int n)
    {
        _outFrom = n; if (_pi.Length < n + Idlers.Count) Array.Resize(ref _pi, n + Idlers.Count + 64);
        foreach (var p in Idlers) if (p.Show > 0.03f) _pi[n++] = new PedInst { Pos = p.Pos, Dir = p.Dir, Avatar = p.P.Avatar, Anim = p.Way == null ? p.Anim : p.V > 0.15f ? PedAnim.Walk : p.Anim, Phase = p.Way == null ? p.Phase + _clock * p.Company : p.Phase, Tint = p.P.Tint, Scale = p.Tall, Highlight = p == Selected && !Following, Fade = 1 - p.Show }; return n;
    }

    // ------------------------------------------------------------ who

    /// <summary>Whether this person stands outside somewhere already.</summary>
    Idler OutNow(Person p) { foreach (var i in Idlers) if (i.P.Home == p.Home && i.P.Index == p.Index) return i; return null; }

    /// <summary>Twice a second: which buildings and parks are near, who should be out there now, and who goes in.</summary>
    void ChooseOutside(Vector3 cam)
    {
        var (most, home, park) = OutLimits; most = HoldMost ?? most; bool fresh = _outFresh || _warm > 0; _outFresh = false; float hour = Game.I?.Hour ?? _c.Hour; int wd = Weekday(_c, hour, out int day); var view = GetViewport()?.GetCamera3D();
        if (_outList <= 0 || cam.DistanceSquaredTo(_outAt) > 100) { _outList = 3; _outAt = cam; List(cam, home, park); }
        // More people than the limit: a few fewer everywhere, rather than none at the far end of the street or on the upper floors.
        float all = 0; foreach (var q in _round) { if (!Ready(q)) continue; if (q.Park && (q.Pull < 0 || _clock - q.PullAt > 25)) Draws(q); for (int k = 0; k < q.Plan.Parties.Length; k++) { var a = q.Plan.Parties[k]; if (Wanted(q, k, a, hour, wd, day, 1)) all += a.Ring ? a.Count : Math.Min(a.Count, 1.7f); } if (q.Park) foreach (var w in q.Ways) if (w != null) all += q.Pull * OutShare(Haunt.Walk, hour, wd, false) * Math.Clamp(w.Length / 13, 1, 9) * 1.3f; }
        float fit = Math.Min(1, most / Math.Max(1, all)); if (fresh || fit < _thin || fit > _thin * 1.3f) _thin = fit >= 1 ? 1 : fit * 0.92f;
        int left = most; for (int i = 0; i < _round.Count; i++)
        {
            var q = _round[i]; bool ready = Ready(q) && !InHeat(q.B.Center); if (!ready && q.On.Count == 0) continue; bool begin = !q.Settled; int quick = begin || fresh ? 99 : 1; if (ready) q.Settled = true;
            for (int k = 0; k < q.Plan.Parties.Length; k++)
            {
                var a = q.Plan.Parties[k]; bool want = ready && left > 0 && Wanted(q, k, a, hour, wd, day, _thin), here = false; foreach (var p in q.On) if (p.Way == null && p.Party == k) { here = true; left--; if (want) p.Leave = p.Leave > 0 ? -1 : p.Leave; else Go(p, view); }
                if (want && !here && quick > 0 && Idlers.Count < most) { int was = Idlers.Count; Fill(q, k, a, day, hour, fresh, view); left -= Idlers.Count - was; bool seen = false; for (int m = was; m < Idlers.Count; m++) seen |= Idlers[m].Show < 1; if (seen) quick--; }
            }
            for (int k = 0; k < q.Ways.Length; k++)
            {
                var w = q.Ways[k]; if (w == null) continue; int n = Math.Clamp((int)(w.Length / 13), 1, 9); for (int j = 0; j < n; j++)
                {
                    float share = OutShare(Haunt.Walk, hour, wd, false); bool want = ready && left > 0 && _thin * q.Pull * share * 1.05f > Luck(q.B.Id, 900 + k * 16 + j, day, (int)((hour + j * 0.7f) / 3.4f)), here = false; foreach (var p in q.On) if (p.Way == w && p.Slot == j) { here = true; left--; if (want) p.Leave = p.Leave > 0 ? -1 : p.Leave; else Go(p, view); }
                    if (want && !here && quick > 0 && Idlers.Count < most) { int was = Idlers.Count; Send(q, w, k, j, n, day, fresh, view); left -= Idlers.Count - was; if (Idlers.Count > was && Idlers[^1].Show < 1) quick--; }
                }
            }
        }
    }
    /// <summary>Out of sight they are gone at once. Where somebody looks they stay a little longer, then fade like a car that leaves.</summary>
    void Go(Idler p, Camera3D view) { if (p.Leave >= 0) return; bool seen = Seen(view, p.Pos); p.Leave = !seen ? 0 : (People.Mix(p.P.Seed, p.Party) & 1023) / 1023f * 9; if (!seen) p.Show = 0; }
    static bool Seen(Camera3D view, Vector3 p) => view != null && (view.IsPositionInFrustum(p + Vector3.Up * 1.9f) || view.IsPositionInFrustum(p) || view.IsPositionInFrustum(p + new Vector3(1, 1, 1)) || view.IsPositionInFrustum(p + new Vector3(-1, 1, -1)));

    static bool Wanted(Hangout q, int k, in Party a, float hour, int wd, int day, float thin)
    {
        // Everybody has their own idea of when the evening starts.
        float h = Mathf.PosMod(hour + (Luck(q.B.Id, k, 3, 5) - 0.5f) * 1.1f, 24); if (q.Park) { if (hour >= 20.6f || hour < 5) h = hour; return thin * q.Pull * OutShare(a.What, h, wd, a.Lit) > Luck(q.B.Id, k, day, (int)((hour + k * 0.37f % 3) / 3.6f)); }
        int part = hour < 4 ? 2 : hour < 12 ? 0 : hour < 15.5f ? 1 : 2; float like = a.What switch { Haunt.Balcony => 0.2f, Haunt.Porch => 0.34f, Haunt.Patio => 0.30f, Haunt.Roof => 0.34f, _ => 0.28f }; return thin * OutShare(a.What, h, wd, false) * like * (0.65f + 0.7f * Math.Clamp(q.B.Desirability, 0, 1)) > Luck(q.B.Id, k, day, part);
    }

    void List(Vector3 cam, float home, float park)
    {
        _round.Clear(); float far = Math.Max(home, park) + 60; foreach (var q in _places.Values) q.D = 1e9f;
        if (cam.Y - Math.Max(0, _c.Hf.Sample(cam.X, cam.Z)) < far + 150) foreach (var b in _c.BuildingsIn(new Rect2(cam.X, cam.Z, 0, 0).Grow(far)))
        {
            bool green = b.Civic?.Group == "Parks"; if (!green && !b.IsHome || b.State != BuildState.Active || b.Rising || !green && b.Count < 1) continue; float tall = green ? 0 : BuildingFactory.HeightFor(b.Look, b.Spec.Stage), dx = Math.Max(0, Math.Abs(b.Center.X - cam.X) - b.Box.Size.X / 2), dz = Math.Max(0, Math.Abs(b.Center.Y - cam.Z) - b.Box.Size.Y / 2), dy = Math.Max(0, Math.Max(cam.Y - b.Y - tall, b.Y - cam.Y)), d = MathF.Sqrt(dx * dx + dy * dy + dz * dz); bool known = _places.TryGetValue(b.Id, out var q); if (d > (green ? park : home) * (known ? 1.12f : 1)) continue;
            if (known && (q.B != b || !q.Shape.Equals(b.Shape) || q.Ground != b.Ground || q.Y != b.Y)) { Leave(q); known = false; } if (!known) _places[b.Id] = q = new Hangout { B = b, Shape = b.Shape, Ground = b.Ground, Y = b.Y, Park = green }; q.D = d; _round.Add(q);
        }
        _round.Sort(static (a, b) => a.D.CompareTo(b.D)); _oldPlaces.Clear(); foreach (var (id, q) in _places) if (q.D > 1e8f) { if (!_c.Buildings.ContainsKey(id) || q.On.Count == 0) { Leave(q); _oldPlaces.Add(id); } else _round.Add(q); } foreach (int id in _oldPlaces) _places.Remove(id);
        void Leave(Hangout q) { for (int i = Idlers.Count - 1; i >= 0; i--) if (Idlers[i].At == q) Drop(i); }
    }

    /// <summary>Turns the places of a building to the world, once its detailed mesh is there. False when nobody should be out: too far, or that mesh is not on screen.</summary>
    static bool Ready(Hangout q)
    {
        if (q.D > 1e8f || q.B.State != BuildState.Active || q.B.Rising || !q.Park && !BuildingView.Detailed(q.B)) { if (q.Plan == null) return false; return false; } if (q.Plan != null) return true;
        if (BuildingFactory.Outdoors(q.Shape) is not { } plan) return false; q.Plan = plan; var (wf, wb) = q.B.Warp(); var line = BuildingFactory.LineOf(q.Shape, wf, wb); var x = q.B.Xform(); int n = plan.Posts.Length; q.Pos = new Vector3[n]; q.Dir = new Vector3[n]; q.Ok = new bool[n];
        for (int i = 0; i < n; i++) { q.Ok[i] = plan.Posts[i].On(line, out var p, out var d); q.Pos[i] = x * p; q.Dir[i] = (x.Basis * d).Normalized(); }
        q.Ways = new Trail[plan.Strolls.Length]; for (int k = 0; k < q.Ways.Length; k++)
        {
            var s = plan.Strolls[k]; int m = s.Pts.Length + (s.Loop ? 1 : 0); var w = new Trail { P = new Vector3[m], At = new float[m], Loop = s.Loop, Wide = s.Wide }; for (int i = 0; i < m; i++) { var p = s.Pts[i % s.Pts.Length]; var c = line.Map(p.X, p.Z, s.Snug); w.P[i] = x * new Vector3(c.X, p.Y, c.Y); if (i > 0) w.At[i] = w.At[i - 1] + w.P[i].DistanceTo(w.P[i - 1]); } if (w.Length > 6) q.Ways[k] = w;
        }
        return true;
    }

    /// <summary>How much of a park is in use at its best hour: many homes close by fill it, and content neighbors go out more.</summary>
    void Draws(Hangout q)
    {
        q.PullAt = _clock; q.Homes ??= new(); q.Homes.Clear(); float near = 0; foreach (var h in _c.BuildingsIn(new Rect2(q.B.Center, Vector2.Zero).Grow(520))) if (h.IsHome && h.State == BuildState.Active && h.Count > 0) { q.Homes.Add(h); near += h.Count * MathF.Exp(-h.Center.DistanceTo(q.B.Center) / 260) * (0.5f + 0.9f * Math.Clamp(h.Desirability, 0, 1)); }
        q.Homes.Sort(static (a, b) => a.Id.CompareTo(b.Id)); int room = q.Plan.Posts.Length; foreach (var w in q.Ways) if (w != null) room += (int)(w.Length / 13); q.Pull = 0.95f * (1 - MathF.Exp(-near * 0.08f / MathF.Pow(Math.Max(10, room), 0.75f)));
    }

    // ------------------------------------------------------------ coming out

    /// <summary>A resident of this home who can be here: not somebody the player knows who is somewhere else right now.</summary>
    Person Free(Building h, int index) { if (index < 0 || index >= h.Count || _outIds.Contains((h.Id, index))) return null; var p = People.Of(_c, h, index); return p.Tie != null && (p == Who || Walkers.Any(w => w.P == p) || Cars.Any(v => v.P == p)) ? null : p; }
    /// <summary>The next visitor of a park: family of the one before, or anybody from around here.</summary>
    Person Visitor(Hangout q, int seed, Person with)
    {
        if (q.Homes == null || q.Homes.Count == 0) return null; if (with != null && (seed & 3) != 0 && _c.Buildings.TryGetValue(with.Home, out var f)) for (int k = 1; k < 4; k++) if (Free(f, with.Index + k * Math.Max(1, f.Homes)) is { } kin) return kin;
        for (int k = 0; k < 5; k++) { int r = People.Mix(seed, k * 77 + 5); var h = q.Homes[r % q.Homes.Count]; if (Free(h, (r >> 9) % Math.Max(1, h.Count)) is { } p) return p; } return null;
    }

    /// <summary>Whether somebody who looks the same is in this group already.</summary>
    bool Twin(Person p, int from) { for (int i = from; i < Idlers.Count; i++) if (Idlers[i].P.Avatar == p.Avatar) return true; return false; }
    static bool Double(Hangout q, Person p, Vector3 at) { foreach (var i in q.On) if (i.P.Avatar == p.Avatar && i.Pos.DistanceSquaredTo(at) < 50) return true; return false; }
    void Fill(Hangout q, int k, in Party a, int day, float hour, bool fresh, Camera3D view)
    {
        int seed = People.Mix(q.B.Id * 53 + k, day * 7 + (int)(hour / 6)), n = a.Ring ? a.Count : Math.Min(a.Count, (seed & 15) < 7 ? 1 : (seed & 15) < 13 ? 2 : 3), homes = Math.Max(1, q.B.Homes), from = Idlers.Count, first = a.Ring ? 0 : a.Count > n && q.Plan.Posts[a.From].Seat ? (seed >> 4) % a.Count : 0; Person last = null;
        for (int j = 0; j < n; j++)
        {
            int i = a.From + (first + j) % a.Count; if (!q.Ok[i]) { if (a.Ring) continue; break; } var post = q.Plan.Posts[i]; int s = People.Mix(seed, j * 13 + 1); Person p;
            p = null; bool any = q.Park || a.What == Haunt.Court || a.What == Haunt.Roof && homes > 3; for (int m = 0; m < 6; m++) { var c = q.Park ? Visitor(q, People.Mix(s, m), last) : Free(q.B, any ? People.Mix(s, m) % Math.Max(1, q.B.Count) /* nobody in it right now: Free finds nobody */ : k % homes + m * homes); if (c == null || Twin(c, from)) continue; p ??= c; if (!Double(q, c, q.Pos[i])) { p = c; break; } } if (p == null) { if (a.Ring) continue; break; }
            last = p; Idlers.Add(new Idler { P = p, At = q, What = a.What, Party = k, Slot = i, Pos = q.Pos[i], Dir = q.Dir[i], Phase = s % 997 * 0.031f, Company = 0.9f + s % 101 * 0.002f }); q.On.Add(Idlers[^1]); _outIds.Add((p.Home, p.Index));
        }
        int got = Idlers.Count - from; if (got == 0) return; var mid = Vector3.Zero; for (int j = from; j < Idlers.Count; j++) mid += Idlers[j].Pos / got;
        for (int j = from; j < Idlers.Count; j++)
        {
            var p = Idlers[j]; var post = q.Plan.Posts[p.Slot]; int s = People.Mix(seed, j - from + 40); float off = (s % 101 / 100f - 0.5f); p.Show = !fresh && Seen(view, p.Pos) ? 0.01f : 1; bool phone = got == 1 ? s % 5 < 2 : s % 9 == 0;
            if (post.Seat) { p.Anim = phone ? PedAnim.SitPhone : PedAnim.Sit; p.Dir = p.Dir.Rotated(Vector3.Up, off * 0.12f); continue; }
            if (post.Rail > 0.85f && (got == 1 ? s % 7 < 5 : j == from && s % 3 != 0)) { p.Anim = post.Rail > 0.99f ? PedAnim.Rail : PedAnim.RailLow; p.Dir = p.Dir.Rotated(Vector3.Up, off * 0.24f); continue; }
            if (got == 1) { p.Anim = phone ? PedAnim.Phone : PedAnim.Idle; p.Dir = p.Dir.Rotated(Vector3.Up, off * (q.Park ? 6 : 1.7f)); continue; }
            var to = mid - p.Pos; to.Y = 0; if (to.LengthSquared() > 0.01f) p.Dir = to.Normalized(); p.Dir = p.Dir.Rotated(Vector3.Up, off * 0.5f); p.Anim = phone ? PedAnim.Phone : (s >> 5) % 5 < 3 ? PedAnim.Talk : PedAnim.Idle;
        }
    }

    /// <summary>One or two people for a path. All on one path walk equally fast, so nobody runs into anybody's back.</summary>
    void Send(Hangout q, Trail w, int k, int j, int n, int day, bool fresh, Camera3D view)
    {
        int seed = People.Mix(q.B.Id * 59 + k * 16 + j, day * 5 + 3), two = w.Wide && seed % 5 < 2 ? 2 : 1; Person last = null; float s = Math.Clamp((j + 0.2f + 0.6f * (seed >> 4 & 63) / 63f) / n * w.Length, 0.7f, Math.Max(0.7f, w.Length - 0.7f)); int go = (seed >> 11 & 1) * 2 - 1;
        for (int i = 0; i < two; i++) { var p = Visitor(q, People.Mix(seed, i + 9), last); if (p == null) return; last = p; var o = new Idler { P = p, At = q, What = Haunt.Walk, Party = k, Slot = j, Way = w, S = s, Go = go, V = PedRenderer.AnimSpeed(PedAnim.Walk, p.Female) * 0.88f, Side = two == 1 ? 0.42f : i == 0 ? 0.12f : 0.82f, Anim = (seed >> i + 13) % 3 == 0 ? PedAnim.Phone : PedAnim.Idle, Phase = (seed + i * 37) % 97 * 0.05f }; Follow(o, 10); o.Show = !fresh && Seen(view, o.Pos) ? 0.01f : 1; Idlers.Add(o); q.On.Add(o); _outIds.Add((p.Home, p.Index)); }
    }

    /// <summary>What somebody outside is doing, in a few words.</summary>
    string Doing(Idler p)
    {
        if (p.What == Haunt.Street) return p.At.B.Harm >= 1 ? "Outside: the building is down" : p.At.B.Harm >= City.UnsafeFrom ? "Outside: the building is not safe" : "Outside until somebody has looked at the building"; bool sit = p.Seated; int with = 0; foreach (var i in p.At.On) if (i != p && i.Way == p.Way && i.Party == p.Party && (p.Way == null || i.Slot == p.Slot)) with++; string place = p.What switch { Haunt.Balcony => "on the balcony", Haunt.Porch => "on the porch", Haunt.Patio => "in the garden", Haunt.Roof => "on the roof terrace", Haunt.Court => "in the courtyard", Haunt.Play => "at the playground", _ => p.At.B.Look == Look.Plaza ? "on the square" : "in the park" };
        string how = p.Way != null ? "Taking a walk " : sit ? "Sitting " : with > 0 ? "Chatting " : ""; if (how == "") place = char.ToUpper(place[0]) + place[1..]; return how + place + (p.Home || p.At.B.Name == null ? "" : $": {p.At.B.Name}");
    }
}
