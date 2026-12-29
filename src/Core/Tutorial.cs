using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City
{
    /// <summary>The practice city of the tutorial: never saved, no letters, no chapters, no fires or crashes.</summary>
    public bool Guided; /// <summary>The calendar stands still while cars drive on, so that a jam that is to be fixed stays as it is.</summary>
    public bool DateHeld;
}

/// <summary>
/// The tutorial: a small prepared map and the steps through it, one at a time. Each step has parts that notice by themselves when they are done.
/// Nothing here draws anything; the card and the ring around the right button are in UI/HudTutorial.cs.
/// </summary>
public sealed class Tutorial
{
    /// <summary>One thing to do. Way lists the buttons that lead there, in order: bar (bottom bar), card and button (tray), side (top right), window, speed.</summary>
    public sealed class Part { public string Text; public Func<bool> Done; public string[] Way = Array.Empty<string>(); }
    public sealed class Step { public string Id, Icon, Head, Text; public Part[] Parts; public Action Enter; /* what to say when it does not get on */ public Func<string> Stuck; }

    public readonly City C; public readonly Vector2 P, In, Side; public readonly List<Step> Steps = new(); public int Now { get; private set; } = -1; public Step At => Now >= 0 && Now < Steps.Count ? Steps[Now] : null; public bool Over => Now >= Steps.Count;
    /// <summary>Set by the screen: where the camera should go, whether a line is being drawn, which map is on and which window is open.</summary>
    public Action<Vector2, float> Show; public Func<bool> Drawing = () => false; public DataView View; public string Window;
    /// <summary>Seconds a finished step stays on the card before the next one comes. After the jam there is time to see the road change its color.</summary>
    float Rest => At?.Id == "jam" ? 4 : 1.4f; float _rest; public bool Ready { get; private set; }
    public event Action Changed;

    // ------------------------------------------------------------ the map

    /// <summary>From the middle of the town: so far along the country road, away from the edge, and so far to its right.</summary>
    public Vector2 Spot(float along, float right) => P + In * along + Side * right;
    static (Vector2 p, Vector2 into) Middle(City c) { var p3 = Game.Centre(c); var p = new Vector2(p3.X, p3.Z); return (p, new[] { (p.X, new Vector2(1, 0)), (W.Size - p.X, new Vector2(-1, 0)), (p.Y, new Vector2(0, 1)), (W.Size - p.Y, new Vector2(0, -1)) }.OrderBy(x => x.Item1).First().Item2); }

    const float Far = 1500, /* where the busy part begins and ends */ Work = 640, WorkEnd = 780, Live = 1200, LiveEnd = 1460;
    static Vector2 _p, _in;
    /// <summary>A flat piece of the mesas with one country road from the edge of the map.</summary>
    public static City Make()
    {
        for (int seed = 12; ; seed++)
        {
            var c = Game.Fresh("Tutorial", MapKind.SanDiegoMesas, seed, Difficulty.Relaxed); var (p, into) = Middle(c); Flatten(c, p, into); float back = into.X != 0 ? into.X > 0 ? p.X : W.Size - p.X : into.Y > 0 ? p.Y : W.Size - p.Y;
            if (!Road(c, RoadKind.Road, p - into * back, p + into * Far) && seed < 24) continue;
            c.Guided = true; c.Boost = true; c.Day = 22.25; /* the first month is over when the money comes up */ c.Money = Math.Max(c.Money, 150e6); (_p, _in) = (p, into); return c;
        }
    }
    static void Flatten(City c, Vector2 p, Vector2 into)
    {
        var right = Curve2.RightOf(into); float level = Math.Max(8, c.Hf.Sample(p.X, p.Y)); int n = c.Hf.N; for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            var q = new Vector2(x, z) * W.HStep - p; float u = q.Dot(into), v = MathF.Abs(q.Dot(right)), du = Math.Max(0, Math.Max(-350 - u, u - Far - 150)), dv = Math.Max(0, v - 400), d = MathF.Sqrt(du * du + dv * dv); if (d >= 300) continue;
            float t = Mathf.SmoothStep(0, 300, d); c.Hf.H[z * n + x] = Mathf.Lerp(level, c.Hf.H[z * n + x], t);
        }
    }
    static bool Road(City c, RoadKind k, Vector2 a, Vector2 b) { var pl = c.Planner.Plan(new List<Curve2> { Curve2.Line(a, b) }, RoadType.Of(k), 0, 0); return pl.Ok && c.BuildRoad(pl) is { Count: > 0 }; }

    // ------------------------------------------------------------ the steps

    public Tutorial(City c)
    {
        C = c; P = _p; In = _in; Side = Curve2.RightOf(_in);
        Steps.Add(new() { Id = "camera", Icon = "eye", Head = "Look around", Text = "Try the three moves. You will use them all the time.", Enter = () => Show?.Invoke(P, 650), Parts = new Part[] {
            new() { Text = "Move: W A S D, or drag with the middle mouse button", Done = () => _moved > 90 }, new() { Text = "Turn: drag with the right mouse button, or Q and E", Done = () => _turned > 0.35f }, new() { Text = "Zoom: the mouse wheel", Done = () => _zoomed > 0.35f } } });
        float roads = 0; Steps.Add(new() { Id = "road", Icon = "road", Head = "Build a street", Text = "Homes need a street in front of them. Click where it starts on the country road, then where it ends. A right-click stops.", Enter = () => { roads = Reached(); Show?.Invoke(P + Side * 60, 600); }, Parts = new Part[] {
            new() { Text = "A street of [120m] or more that begins at the country road", Done = () => Reached() - roads > 118, Way = new[] { "bar:Roads", "button:Streets", "button:Straight" } } } });
        Steps.Add(new() { Id = "zones", Icon = "homes", Head = "Say what may be built", Text = "Drag over the squares beside a street. People and companies build there by themselves. They need homes, and work and shops near by.", Parts = new Part[] {
            new() { Text = "Homes: 20 squares or more", Done = () => Zoned(Zone.ResLow, Zone.ResMed, Zone.ResHigh) >= 20, Way = new[] { "bar:Zones", "card:Houses" } }, new() { Text = "Shops: 8 or more", Done = () => Zoned(Zone.ComLow, Zone.ComMed) >= 8, Way = new[] { "bar:Zones", "card:Local shops" } },
            new() { Text = "Workshops: 12 or more, away from the homes", Done = () => Zoned(Zone.IndMed, Zone.IndHigh) >= 12, Way = new[] { "bar:Zones", "card:Light industry" } } } });
        Steps.Add(new() { Id = "power", Icon = "power", Head = "Power and water", Text = "Nobody moves into a house without them. Put both beside a street: power and water run along the streets.", Parts = new Part[] {
            new() { Text = "A wind turbine", Done = () => Has(d => d.Look is Look.WindTurbine or Look.SolarFarm or Look.GasPlant or Look.CoalPlant), Way = new[] { "bar:Utilities", "card:" + CivicDef.Of(Look.WindTurbine).Name } }, new() { Text = "A water tower", Done = () => Has(d => d.Look is Look.WaterTower or Look.WaterPump), Way = new[] { "bar:Utilities", "card:" + CivicDef.Of(Look.WaterTower).Name } } } });
        Steps.Add(new() { Id = "people", Icon = "people", Head = "Let time run", Text = "Now builders come, and then the first families. The four arrows at the top set how fast time goes. The bars at the bottom left show what people want more of.", Stuck = WhyEmpty, Parts = new Part[] {
            new() { Text = "Press the fastest speed", Done = () => _fast |= !C.Paused && C.Speed == City.Fastest, Way = new[] { "speed:4" } }, new() { Text = "40 people live here", Done = () => C.Population >= 40 } } });
        Steps.Add(new() { Id = "money", Icon = "money", Head = "Look at the money", Text = "Taxes come in every month, and everything you build costs something every month. The number under your money at the top says which is more.", Enter = () => { C.Speed = 1; _money = false; }, Parts = new Part[] {
            new() { Text = "Open the money window", Done = () => _money |= Window == "Money", Way = new[] { "side:Money" } }, new() { Text = "Have a look, then close it", Done = () => _money && Window == null } } });
        Steps.Add(new() { Id = "service", Icon = "fire", Stuck = Short, Head = "A fire station", Text = "Fires spread from house to house. A station near by puts them out in time. It costs money every month, so build a service when people are there to use it.", Parts = new Part[] {
            new() { Text = "A fire station beside a street", Done = () => Has(d => d.Look == Look.FireStation || d.City == Look.FireStation), Way = new[] { "bar:Services", "card:" + CivicDef.Of(Look.FireStation).Name } } } });
        Steps.Add(new() { Id = "bus", Icon = "bus", Stuck = Short, Head = "A bus line", Text = "A bus takes cars off the road. It needs a depot, and stops where people live and where they work. Click the stops one after the other. A right-click ends the line.", Parts = new Part[] {
            new() { Text = "A bus depot beside a street", Done = () => Has(d => d.Look == Look.BusDepot), Way = new[] { "bar:Transit", "card:" + CivicDef.Of(Look.BusDepot).Name } }, new() { Text = "A line with two or three stops", Done = () => !Drawing() && C.MyLines.Any(l => l.Kind == TransitKind.Bus && l.Stops.Count >= 2), Way = new[] { "bar:Transit", "card:" + City.KindName(TransitKind.Bus) + " line" } } } });
        Steps.Add(new() { Id = "jam", Icon = "signal", Head = "Fix a jam", Text = "The town has grown. Many people now live at one end of the country road and work at the other, and all of them drive through the narrow piece between. Red on the map means full.", Enter = Crowd, Stuck = () => _tried && Load() > Fine ? $"Better, but still too full: {Load() * 100:0}% of what it can take. Make the whole piece between the two parts an avenue." : null, Parts = new Part[] {
            new() { Text = "Open the traffic map", Done = () => _seen |= View == DataView.Traffic, Way = new[] { "side:City maps", "window:Traffic" } }, new() { Text = "Give it more lanes: pick Avenue and Change a road, then click the red road", Done = () => _tried && Load() <= Fine, Way = new[] { "bar:Roads", "button:Streets", "card:Avenue", "button:Change a road" } } } });
    }

    public void Begin() => Go(0);
    /// <summary>On to the next step, done or not.</summary>
    public void Skip() => Go(Now + 1);
    void Go(int i) { Now = i; Ready = false; _rest = 0; _moved = _turned = _zoomed = 0; C.Money = Math.Max(C.Money, 60e6); /* enough for whatever comes next */ At?.Enter?.Invoke(); _was = null; Changed?.Invoke(); }

    /// <summary>Every frame: watches the camera, keeps the practice city out of trouble and goes on when all parts of the step are done.</summary>
    public void Frame(float dt, CameraRig rig)
    {
        if (Over) return; if (rig != null) Watch(rig); if ((_check -= dt) > 0) return; _check = 0.2f;
        if (C.Money < 5e6) C.Money = 5e6; foreach (var b in C.Buildings.Values) if (b.Civic != null && b.State == BuildState.Construction) b.Progress = Math.Max(b.Progress, 0.999f); /* nobody should have to wait for a plant here */
        if (At.Id == "jam") Rush();
        if (!At.Parts.All(p => p.Done())) { Ready = false; _rest = 0; return; }
        if (!Ready) { Ready = true; Sfx.Play("click"); Changed?.Invoke(); } if ((_rest += 0.2f) >= Rest) Go(Now + 1);
    }
    float _check, _moved, _turned, _zoomed; bool _fast, _money, _seen, _tried; (Vector3 f, float d, float y, float p, int touched)? _was;
    void Watch(CameraRig r)
    {
        var now = (r.Focus, r.Dist, r.Yaw, r.Pitch, r.Touched); if (_was is { } w && w.touched != r.Touched) { if (MathF.Abs(w.d - r.Dist) < 0.01f) _moved += new Vector2(w.f.X - r.Focus.X, w.f.Z - r.Focus.Z).Length(); else _zoomed += MathF.Abs(MathF.Log(r.Dist / w.d)); _turned += MathF.Abs(w.y - r.Yaw) + MathF.Abs(w.p - r.Pitch); } _was = now;
    }

    // ------------------------------------------------------------ what is there already

    int Zoned(params Zone[] z) => C.Zones.Strips.Values.SelectMany(s => s).SelectMany(s => s.Cells).Count(x => x != null && z.Contains(x.Zone));
    bool Has(Func<CivicDef, bool> which) => C.Buildings.Values.Any(b => b.Civic != null && which(b.Civic));
    /// <summary>Metres of street that can be reached from the edge of the map.</summary>
    float Reached()
    {
        float sum = 0; var seen = new HashSet<RoadNode>(C.Net.Nodes.Values.Where(n => n.Outside && n.Edges.Count > 0)); var open = new Stack<RoadNode>(seen); var got = new HashSet<RoadEdge>(); while (open.Count > 0) foreach (var e in open.Pop().Edges) { if (e.T.IsPath || !got.Add(e)) continue; sum += e.Length; foreach (var n in new[] { e.A, e.B }) if (seen.Add(n)) open.Push(n); } return sum;
    }
    /// <summary>A town that has outgrown its first plant.</summary>
    string Short() => C.PowerUsed > C.PowerMade ? "The town needs more power by now. Put up one more wind turbine." : C.WaterUsed > C.WaterMade ? "The town needs more water by now. Put up one more water tower." : null;
    string WhyEmpty() => C.Population >= 40 ? null : Zoned(Zone.ResLow, Zone.ResMed, Zone.ResHigh) == 0 ? "Nobody can come yet: there is no place for homes. Choose Zones and paint some." : C.PowerMade <= 0 || C.WaterMade <= 0 ? "Nobody can come yet: power or water is missing. Both are under Utilities." : C.Paused ? "Time stands still. Press one of the arrows at the top." : null;

    // ------------------------------------------------------------ the jam

    /// <summary>How full the narrow piece may be when it counts as fixed: red begins at 85%, or much less than before.</summary>
    float Fine => Math.Max(0.85f, _first * 0.7f); float _first; int _roads; /// <summary>How full the narrow piece is, 1 is all it can take: as the map shows it, and never less than what wants to drive there, also when a line further back holds some of it up.</summary>
    public float Load() => C.Net.Nearest(Spot((WorkEnd + Live) / 2, 0), 14, out _) is { } e ? Math.Max(C.Busy(e), Enumerable.Range(0, 2).Max(w => e.T.Lanes(w) > 0 ? Junctions.Flow(e, w, 17) / (Junctions.Sat * 0.9f * Math.Max(1, e.CarLanes(w))) : 0)) : 9;
    public (Vector2 a, Vector2 b) Narrow => (Spot(WorkEnd + 30, 0), Spot(Live - 30, 0));
    /// <summary>Puts up apartments at the far end of the country road and offices before them, with nothing but that road between.</summary>
    void Crowd()
    {
        bool free = C.Free; C.Free = true; int n = 0; foreach (var (u, home) in new[] { (Work, false), (WorkEnd, false), (Live, true), ((Live + LiveEnd) / 2, true), (LiveEnd, true) })
        {
            Road(C, RoadKind.Road, Spot(u, 0), Spot(u, 210)); Road(C, RoadKind.Road, Spot(u, 0), Spot(u, -210)); foreach (int way in new[] { -1, 1 }) for (float v = 62; v < 200; v += 40) foreach (int s in new[] { -1, 1 })
            {
                var at = Spot(u + s * (RoadType.Of(RoadKind.Road).Half + 16.05f), way * v); if (C.BuildingAt(at) != null) continue; var face = -In * s; var b = C.PlaceFree(home ? Look.WalkUp : Look.OfficeMid, 3, 2, n++, at, MathF.Atan2(face.Y, face.X), 4, 4, false); if (b == null) continue;
                b.Zone = home ? Zone.ResHigh : Zone.ComHigh; b.Capacity = home ? 95 : 99; b.Homes = home ? 46 : 0; b.Occupancy = 0.95f; if (home) b.Education = 130;
            }
        }
        // Wide on both sides of the narrow piece, so that widening that one is all it takes; and what a town this big needs of power and water.
        foreach (float u in new[] { (Work + WorkEnd) / 2, (Live * 3 + LiveEnd) / 4, (Live + LiveEnd * 3) / 4 }) if (C.Net.Nearest(Spot(u, 0), 14, out _) is { } e) C.UpgradeRoad(e, RoadType.Of(RoadKind.Avenue), false, out _);
        for (int i = 0; i < 2; i++) Put(Look.GasPlant, Spot(Work - 130, 60)); for (int i = 0; i < 3; i++) Put(Look.WaterPump, Spot(Work - 130, -60)); C.Free = free; C.FinishAll(); C.SetHour(17); for (int i = 0; i < 4; i++) { C.StepDay(); C.TrafficNow(); } for (int i = 0; i < Counts; i++) C.TrafficNow(); C.SetHour(17); C.WarmUp(); C.Speed = 1; C.Paused = false; C.DateHeld = true; _first = Load(); _roads = C.RoadsVersion; _seen = _tried = false; Show?.Invoke(Spot((WorkEnd + Live) / 2, 0), 900);
    }
    /// <summary>It stays five in the afternoon, and what the player changes shows in the traffic at once.</summary>
    void Rush() { if (C.Hour is < 16.9f or > 18) C.SetHour(17); if (_roads == C.RoadsVersion) return; _roads = C.RoadsVersion; _tried = true; for (int i = 0; i < Counts; i++) C.TrafficNow(); C.WarmUp(); }
    /// <summary>So many counts until everybody has found their way anew.</summary>
    const int Counts = 8;
    void Put(Look l, Vector2 near) { for (int r = 0; r < 14; r++) for (int a = 0; a < 12; a++) { var p = C.PlanCivic(CivicDef.Of(l), near + Curve2.Unit(a * MathF.PI / 6) * r * 16); if (p.Error != null || p.Lost > 0) continue; C.PlaceCivic(p); return; } }
}