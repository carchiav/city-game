using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

public enum DataView { None, Land, Air, Noise, Crime, Police, Fire, Health, School, Parks, Traffic, Zones, Jobs, Education, Flows, Transit, Hoods, Under, Parking, Empty }

/// <summary>The running game: owns the city, everything that draws it, the tools and the interface.</summary>
public partial class Game : Node3D
{
    public static Game I { get; private set; }
    public City City; public CameraRig Rig; public SkyRig Sky; public Life Life; public FarCars Far; public Birds Birds; public RoadView Roads, Tracks; public ZoneView Zones; public BuildingView Blds; public YardView Yards; public Hud Hud; public Overlay Ov; public FireView Fires; public DisasterView Damage; public StopRenderer StreetStops; int _stopsFor = -1; public MapMode Map; // MAP
    public ITool Tool { get; private set; } public RoadTool RoadT; public ZoneTool ZoneT; public CivicTool CivicT; public BulldozeTool DozeT; public AssetTool AssetT; public CenterTool CenterT; public MoveTool MoveT; public LineTool LineT; public LayoutTool LayoutT; public LandTool LandT; public TreeTool TreeT;
    TerrainView _terrain; Node3D _world; CanvasLayer _ui; Vector2 _hover; bool _hasHover; double _autosave, _push, _dataT; ImageTexture _dataTex; byte[] _dataPx;
    public DataView View { get; private set; } public Building SelB { get; private set; } public RoadEdge SelE { get; private set; } public RoadEdge SelT { get; private set; } /* an empty plot with a zone */ public ZoneCell SelC { get; private set; } public bool ShowRoutes = true; public event Action SelectionChanged, CityChanged;
    public bool Playing, Busy; public bool DayCycle = true; public float Hour = 10; /// <summary>Dev mode and pictures can stop the sun; the city's own clock runs on.</summary>
    public float? HoldHour; public double AutosaveMinutes = 5; public float FrameMs { get; private set; } public double SimMs, SimWorst;
    /// <summary>Tests hand in a city to open instead of the title screen.</summary>
    public static Func<City> TestCity; public static Vector2? TestMouse; /// <summary>Playing together (Multi/Session.cs). Stage holds what belongs to this city, Drawn what the tool in hand drew last.</summary>
    public Session Party; public Node3D Stage => _world; public Sketch Drawn { get; private set; } public Vector3? Pointer => _hasHover && !OverUi ? new Vector3(_hover.X, _aim ?? Math.Max(0, City.Hf.Sample(Math.Clamp(_hover.X, 0, W.Size), Math.Clamp(_hover.Y, 0, W.Size))), _hover.Y) : null;
    bool Visiting => City?.Guest == true; /// <summary>On a Mac the Command key does what Ctrl does elsewhere, and Ctrl with a click is a right-click.</summary>
    public static readonly bool Mac = OS.GetName() == "macOS", Linux = OS.GetName() is "Linux" or "FreeBSD" or "BSD";

    public override void _Ready()
    {
        // CityGame.exe -- --selfcheck 1 --out <folder>: grows a town, takes pictures, saves, loads and quits.
        // CityGame -- --suite quick --out <folder>: the tests inside the game (tests/Suite.cs).
        if (Suite.Start(this)) { QueueFree(); return; }
        if (TestCity == null && ShotRig.Arg("selfcheck") != "") { GetTree().Root.CallDeferred(Node.MethodName.AddChild, new Show()); QueueFree(); return; }
        I = this; Settings.Load(); BuildingFactory.Init(); GetTree().AutoAcceptQuit = false;
        Rig = new CameraRig { EdgeScroll = Settings.Edge }; AddChild(Rig); DayCycle = Settings.Days; Sky = new SkyRig(); AddChild(Sky); GraphicsSettings.Apply(Gfx.Preset, GetViewport(), Sky); Gfx.Changed += Regrade; Sfx.Init(this);
        _ui = new CanvasLayer { Layer = 5 }; AddChild(_ui); Ov = new Overlay { Paint = PaintOverlay }; _ui.AddChild(Ov); Hud = new Hud(this); _ui.AddChild(Hud); Party = new Session(this); AddChild(Party); Scale(); GetViewport().SizeChanged += Scale; Map = new MapMode(); AddChild(Map); Map.Init(this); // MAP
        if (TestCity != null) { Open(TestCity, true); return; }
        // A quiet map turns behind the title.
        int seed = (int)(Time.GetUnixTimeFromSystem() % 9999) + 1; Open(() => Fresh("New City", (MapKind)Locale.All[0].Maps[seed % 3].map, seed), false); Hud.ShowTitle(true);
    }
    public override void _ExitTree() { if (Hud == null) return; Gfx.Changed -= Regrade; BuildingFactory.Shutdown(); }
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest) Quit(); }
    bool _leaving, _failed;
    public async void Quit()
    {
        if (_leaving) return; if (Playing && City != null && !Visiting && TestCity == null && !(_failed && Hud.WindowOpen)) // closing the window while the question below is open means yes
        {
            _leaving = true; Hud.Loading("Saving"); string why = await Store(City, City.Name + SaveGame.Auto); _leaving = false; _failed = why != null;
            if (why != null) { Hud.Loading(null); Hud.Ask("Your city could not be saved", why + ". If you quit now, everything since the last save is lost.", ("Try again", Quit, "save"), ("Quit without saving", () => GetTree().Quit(), "close")); return; }
        }
        GetTree().Quit();
    }
    /// <summary>Opens a saved city instead of the one that is played.</summary>
    public void OpenFile(string file) { Func<City> make; try { make = SaveGame.Ready(file); } catch (Exception e) { GD.PushWarning(e.Message); Hud.Toast("That city could not be opened", 3); return; } Change(make, say: "Opening your city"); }
    /// <summary>Another city instead of the one that is played. What was built since the last save is stored first, like on quitting; a city that is over keeps the autosave from before.</summary>
    public async void Change(Func<City> make, Action then = null, string say = "Shaping the land")
    {
        if (Busy || _leaving) return; if (Party.Joined) Party.Stop(false); else if (Playing && City is { Over: false, Guest: false } && TestCity == null)
        {
            _leaving = true; Hud.Loading("Saving"); string why = await Store(City, City.Name + SaveGame.Auto); _leaving = false; Hud.Loading(null);
            if (why != null) { Hud.Ask("Your city could not be saved", why + ". If you go on now, everything since the last save is lost.", ("Try again", () => Change(make, then, say), "save"), ("Go on without saving", () => Open(make, true, say, then), "close")); return; }
        }
        Open(make, true, say, then);
    }
    /// <summary>Back to the title screen with its quiet map.</summary>
    public void Title(Action then = null) { int seed = (int)(Time.GetUnixTimeFromSystem() % 9999) + 1; Open(() => Fresh("New City", (MapKind)Locale.All[0].Maps[seed % 3].map, seed), false, then: then); }
    /// <summary>Writes a city down. Gives back null when that worked, and else why not, in words for the player.</summary>
    static async Task<string> Store(City c, string name)
    {
        try { await SaveGame.Save(c, name); return null; }
        catch (Exception e) { GD.PushWarning($"Saving {name} failed: {e.Message}"); return (e.HResult & 0xffff) is 0x70 or 0x27 ? "The disk is full" : "The file could not be written. Another program may be using it, or the folder is protected"; }
    }
    async void Autosave() { string why = await Store(City, City.Name + SaveGame.Auto); if (IsInstanceValid(this) && IsInsideTree()) Hud.Toast(why == null ? "Autosaved" : $"Not autosaved. {why}", why == null ? 0 : 3); }

    void Scale() { var w = GetWindow(); w.ContentScaleFactor = Math.Clamp(MathF.Round(w.Size.Y / 1080f * 8) / 8f, 0.85f, 2.5f) * Settings.UiScale; }
    public void Rescale() => Scale();
    void Regrade() => GraphicsSettings.Apply(Gfx.Preset, GetViewport(), Sky);

    public static City Fresh(string name, MapKind kind, int seed, Difficulty level = Difficulty.Hard, bool free = false) { W.Reset(); var c = City.Founded(level, (int)kind); c.Name = name; c.Seed = seed; c.MapKindId = (int)kind; c.Free = free; c.Planner.NameSeed = seed; MapGenerator.Generate(seed, kind, c.Hf, c.Trees); c.Land = c.MakeLand(); return c; }

    /// <summary>Pays for the land chosen with the land tool and opens the city again with it.</summary>
    public void BuyLand()
    {
        var pick = LandT.Picked.ToList(); if (pick.Count == 0 || Busy) return; if (City.Guided) { Hud.Toast("No more land in the tutorial", 0); return; } double cost = LandT.Price; if (!City.Free) { if (City.Money < cost) { Hud.Toast("Not enough money", 2); return; } City.Money -= cost; } if (Visiting) { if (!City.Free) City.Money += cost; City.Ask?.Invoke(City.Wish.Land, string.Join(";", pick.Select(p => $"{p.x},{p.z}")), 0); LandT.Clear(); Hud.Toast("The city opens again with the new land in a moment", 0); return; } string cut = LandT.CutText; Sfx.Play("cash"); var c = City; Grow(pick, () => Hud.Toast(cut == null ? $"{pick.Count} new square{(pick.Count == 1 ? "" : "s")} of land" : $"{pick.Count} new square{(pick.Count == 1 ? "" : "s")} of land. Now build {cut} on to the new edge", cut == null ? 1 : 2), () => { if (!c.Free) c.Money += cost; });
    }
    /// <summary>Opens the city that is played again with more land, and leaves everything else as it is: the view, the pace, the tray.</summary>
    public void Grow(List<(int x, int z)> tiles, Action then = null, Action failed = null)
    {
        var make = SaveGame.Grow(City, tiles); var o = W.Origin; var (focus, dist, yaw, pitch, speed, paused) = (Rig.Focus, Rig.Dist, Rig.Yaw, Rig.Pitch, City.Speed, City.Paused); bool dev = City.Boost;
        Open(make, true, "Shaping the new land", () => { City.Speed = speed; City.Paused = paused; City.Boost = dev; SetTool(LandT); then?.Invoke(); }, failed, () => { var by = o - W.Origin; Rig.Focus = focus + new Vector3(by.X, 0, by.Y); Rig.Dist = dist; Rig.Yaw = yaw; Rig.Pitch = pitch; Rig.Jump(); });
    }

    /// <summary>Makes or loads a city on another thread, then builds everything that shows it. Look puts the camera where it belongs before the buildings around it are made, then comes when the city is on screen.</summary>
    public async void Open(Func<City> make, bool play, string say = "Shaping the land", Action then = null, Action failed = null, Action look = null)
    {
        if (Busy) return; Busy = true; Hud.Loading(say); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); City c; var size = W.Now; if (_world != null) _world.ProcessMode = ProcessModeEnum.Disabled; /* the size of the map changes under what is still there */ Map.Close();
        try { c = await Read(make, say); } catch (Exception e) { Opening.Now = Opening.Step.No; GD.PushError(e.ToString()); if (_world != null) _world.ProcessMode = ProcessModeEnum.Inherit; failed?.Invoke(); Busy = false; Hud.Loading(null); Hud.Toast("That city could not be opened", 3); return; }
        SetTool(null); Select(null, null); Map.Close(); /* MAP */ if (City != null) { var next = W.Now; W.Set(size.tiles, size.tx, size.tz, size.own); /* it goes the way it came, at its own size */ Life?.Select(null); _world.Free(); _world = null; W.Set(next.tiles, next.tx, next.tz, next.own); } // gone at once: the new sea looks for the ground in the scene and must not find the old one
        City = c; if (_dataPx?.Length != W.SimN * W.SimN * 4) { _dataPx = new byte[W.SimN * W.SimN * 4]; _mapV = new float[W.SimN * W.SimN]; _mapW = new float[W.SimN * W.SimN]; _dataTex = null; } BuildingFactory.Style = c.Here.Climate; EnvShared.SetRegion((MapKind)c.MapKindId); RenderingServer.GlobalShaderParameterSet("dry_land", (float)c.Here.Climate); c.Here.Apply(); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; foreach (var b in c.Buildings.Values) if (b.Civic == null && Brands.Has(b.Look) && b.Look != Look.ApartmentTower) b.Name = Names.Make(b.Spec); /* older cities learn the names on their signs */ if (c.Population == 0) c.Prepare();
        _world = new Node3D { Name = "World" }; AddChild(_world); _terrain = new TerrainView(); _world.AddChild(_terrain); _terrain.Init(c.Hf, c.Land ??= c.MakeLand()); var water = new WaterView(); _world.AddChild(water); water.Init(c.Hf); var trees = new TreeView(); _world.AddChild(trees); trees.Init(c.Hf, c.Trees);
        Roads = new RoadView(); _world.AddChild(Roads); Roads.Init(c.Net, c.Hf); c.SignalsRetimed += Roads.Refresh; Tracks = new RoadView(); _world.AddChild(Tracks); Tracks.Init(c.Rail, c.Hf); Zones = new ZoneView(); _world.AddChild(Zones); Zones.Init(c.Zones, c.Hf); Blds = new BuildingView(); _world.AddChild(Blds); Blds.Init(c); StreetSigns = new SignView(); _world.AddChild(StreetSigns); StreetSigns.Init(c); Yards = new YardView(); _world.AddChild(Yards); Yards.Init(c); var pr = new PedRenderer(); _world.AddChild(pr); var vr = new VehicleRenderer(); _world.AddChild(vr); Life = new Life(); _world.AddChild(Life); Far = new FarCars(); _world.AddChild(Far); Far.Init(c); Birds = new Birds(); _world.AddChild(Birds); var rr = new RailRenderer(); _world.AddChild(rr); Life.Init(c, pr, vr, rr); Birds.Init(c, Life); Life.LightChanged = Roads.Blink; Roads.LightNow = (id, s) => Life.ButtonAt(id, s); Life.Yards = Yards; Tunnels = new TunnelView(); _world.AddChild(Tunnels); Tunnels.Init(c, Life); Fires = new FireView(); _world.AddChild(Fires); Fires.Init(c); Damage = new DisasterView(); _world.AddChild(Damage); Damage.Init(c, Rig); StreetStops = new StopRenderer(); _world.AddChild(StreetStops); StreetStops.AddToGroup(MapMode.HideGroup); HighStops = new RaisedStops(); _world.AddChild(HighStops); HighStops.AddToGroup(MapMode.HideGroup); _stopsFor = -1;
        RoadT = new RoadTool(c, Roads, _world, Hud.Toast) { Mode = RoadMode.Draw, Forecast = p => c.Foresee(p)?.Line }; ZoneT = new ZoneTool(c, Zones, Hud.Toast) { Yaw = () => Rig.Yaw }; CivicT = new CivicTool(c, Blds, Hud.Toast); DozeT = new BulldozeTool(c, Blds, Roads, Hud.Toast) { Signs = StreetSigns }; AssetT = new AssetTool(c, Blds) { Say = Hud.Toast, Signs = StreetSigns }; LayoutT = new LayoutTool(c, Roads, _world, Hud.Toast) { Yaw = () => Rig.Yaw }; LayoutT.Changed += Hud.RefreshTool; CenterT = new CenterTool(c, Hud.Toast) { View = Zones }; CenterT.Changed += () => { if (Tool == CenterT) Hud.Rebuild(); }; MoveT = new MoveTool(c, Blds, Hud.Toast) { Roads = new RoadGrab(c, Roads, _world, Hud.Toast, () => RoadT.Aim) }; LineT = new LineTool(c, Hud.Toast) { View = Blds }; LineT.Changed += Hud.RefreshTool; LandT = new LandTool(c, Hud.Toast); TreeT = new TreeTool(c, Hud.Toast); RoadT.Changed += Hud.RefreshTool;
        c.Newsflash += Hud.News; c.DeskChanged += Hud.ShowDesk; c.GameOver += Hud.ShowDesk; bool warm = false; c.TrafficUpdated += () => { _push = 0; if (!warm) { warm = true; if (Opening.On) c.WarmUp(); else c.WarmSoon(); c.WarmForesee(); } }; Life.SelectionChanged += () => { if (Life.Who != null) { DropHood(); SelB = null; SelE = null; SelT = null; SelC = null; Blds.Highlight(null); } SelectionChanged?.Invoke(); }; c.BuildingRemoved += b => { if (SelB == b) Select(null, null); };
        Rig.Hf = c.Hf; Rig.Follow = null; Rig.Focus = Centre(c); Rig.Dist = play ? 750 : 1500; Rig.Pitch = play ? 0.75f : 0.35f; Rig.Jump(); look?.Invoke(); SetView(DataView.None); c.Paused = true; if (c.Net.Edges.Count > 0) c.StartTraffic(); if (play) await Settle(); Opening.Now = Opening.Step.No; Playing = play; c.Paused = !play; _autosave = 0; Busy = false; Hud.Loading(null); Hud.ShowTitle(!play); CityChanged?.Invoke(); if (play && !c.Guest && c.ChapterDay == 0 && c.ChapterNo == 0 && c.Desk.Count == 0) c.OpenBooks(); if (play) Hud.ShowDesk();
        Ov.Cam = Rig.Cam; then?.Invoke();
    }

    public static Vector3 Centre(City c)
    {
        if (c.Buildings.Count > 0) { var s = Vector2.Zero; foreach (var b in c.Buildings.Values) s += b.Center; s /= c.Buildings.Count; return new Vector3(s.X, 0, s.Y); }
        // Start on flat land about a kilometre in from an edge that a road can reach: every city needs that link, and it is dear.
        var best = new Vector3(4096, 0, 4096); float bs = 1e9f;
        for (int side = 0; side < 4; side++) for (float along = 900; along <= W.Size - 900; along += 130) for (float deep = 750; deep <= 1250; deep += 250)
        {
            Vector2 In(float d) => side switch { 0 => new(d, along), 1 => new(W.Size - d, along), 2 => new(along, d), _ => new(along, W.Size - d) }; var p = In(deep); float lo = 1e9f, hi = -1e9f, road = 0, last = -1e9f;
            for (int k = 0; k < 24; k++) { var q = p + Curve2.Unit(k * 0.262f) * (k % 3 * 170 + 90); float h = c.Hf.Sample(q.X, q.Y); lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
            for (float d = 0; d < deep; d += 40) { var q = In(d); float h = c.Hf.Sample(q.X, q.Y); if (h < 2) road += 60; if (last > -1e8f) road += Math.Max(0, MathF.Abs(h - last) / 40 - 0.10f) * 200; last = h; }
            float s = (lo < 2 ? 200 : 0) + (hi - lo) + road + deep * 0.004f + MathF.Abs(along - W.Size / 2) * 0.0015f; if (s < bs) { bs = s; best = new Vector3(p.X, 0, p.Y); }
        }
        return best;
    }

    // ------------------------------------------------------------ frame

    public override void _Process(double delta)
    {
        float dt = (float)delta; FrameMs = Mathf.Lerp(FrameMs, dt * 1000, 0.05f); if (City == null || Busy || Life == null) return;
        GraphicsSettings.Watch(dt); Rig.Locked = !Playing || Hud.Typing; if (!Playing) { Rig.Yaw += dt * 0.02f; }
        if (Life.Following) Rig.Follow = Life.WhereNow is { } at ? at + Vector3.Up * 1.1f : null; if (Rig.Follow == null) Life.Following = false; Rig.Step(dt);
        if (HoldHour is { } hold) Hour = hold; else Hour = DayCycle || !Playing ? Playing ? City.Hour : 10 : 11; Sky.TimeOfDay = View != DataView.None || Map.On /* MAP */ ? 11 : Hour; Sky.SetFocus(Rig.ShownFocus, Rig.Shown);
        if (!City.Paused) { SignalPhase.Time += Life.StepOf(City, dt); RenderingServer.GlobalShaderParameterSet("signal_time", SignalPhase.Time); }
        if (Playing && !City.Over) { long tk = System.Diagnostics.Stopwatch.GetTimestamp(); City.Tick(dt); double tms = System.Diagnostics.Stopwatch.GetElapsedTime(tk).TotalMilliseconds; SimMs += (tms - SimMs) * 0.05; SimWorst = Math.Max(tms, SimWorst * 0.997); } Overlay.MetresPerPixel = 2 * Rig.Shown * MathF.Tan(Rig.Cam.Fov * MathF.PI / 360) / Math.Max(1, GetViewport().GetVisibleRect().Size.Y);
        PointAtGround(); bool ui = OverUi; if (Tool != null) { Tool.Process(dt); if (_hasHover) Tool.Hover(_hover, ui); } Life.Under = Tunnels.Visible = Below; bool grid = Tool is RoadTool or CivicTool { Def: not null } && !ui && _hasHover; _terrain.SetGrid(grid ? 0.6f : 0, _hover, 160);
        City.Clocked("life", () => Life.Step(dt, Rig.ShownFocus, Rig.Cam.GlobalPosition, Rig.Shown, Gfx.Night, Map.On)); City.Clocked("far cars", () => Far.Step(dt, Life.Moved, new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z), Life.Real, Map.On)); Birds.Step(dt, Life.Moved, Rig.ShownFocus, Rig.Shown, Hour, Map.On || View != DataView.None); // MAP: nobody to draw; Life fills the streets there only once the map is zoomed in
        if (_paintFor != City.RoadsVersion && _paintFor >= 0) City.Clocked("road colors", PushEdits); if ((_push -= delta) <= 0) { bool now = _push < -1e6 || _paintFor != City.RoadsVersion || City.Net.Edges.Count < 6000, all = _push < -1e6 || City.Net.Edges.Count < 6000; _push = 2; if (now) City.Clocked("road colors", all ? PushRoads : PushEdits); else { _painting ??= City.Net.Edges.Values.ToArray(); if (City.Marked.Count > 0) { Roads.Hold(); City.MarksOf(City.Remark(new()), Roads.Kerbs.Bits, Roads.Arrows.Bits); Roads.Kerbs.Push(); } } } if (_painting != null) City.Clocked("road colors", PaintSome); if (View != DataView.None && (_dataT -= delta) <= 0) { _dataT = 1.2; PaintData(); } City.Clocked("hood frame", () => HoodFrame(delta)); if (_stopsFor != City.LinesDrawn) { _stopsFor = City.LinesDrawn; ShowStops(); }
        if (Playing && !Visiting && !City.Guided && TestCity == null && AutosaveMinutes > 0 && (_autosave += delta) > AutosaveMinutes * 60) { _autosave = 0; Autosave(); }
    }

    /// <summary>Bus and streetcar stops on the pavement, in the color of their line.</summary>
    void ShowStops()
    {
        var l = new List<StopInst>(); foreach (var (id, ks) in City.KerbStops) if (City.Net.Edges.TryGetValue(id, out var e)) foreach (var (s, way, _) in ks) { float at = way == 0 ? s.S : e.Length - s.S; var p = Life.Place(e, way, at, e.T.Asphalt, out var d); var bow = e.C.Piece(at); float bend = bow.IsArc ? MathF.Sign(bow.Sweep) * (way == 0 ? 1 : -1) / Math.Max(12, bow.R) : 0; l.Add(new StopInst(p, d, s.Kind == TransitKind.Bus ? StreetStop.Bus : StreetStop.Streetcar, s.Line < City.Lines.Count ? City.Lines[s.Line].Paint : (byte)0, e.T.WalkW >= 3.4f, bend)); } HighStops.Show(City, City.TrackStops()); foreach (var (s, paint) in City.TrackStops()) { if (RaisedStops.High(City, s.Track, s.S)) continue; var t = s.Track; float at = Math.Clamp(s.S, Math.Min(30, t.Length / 2), Math.Max(t.Length - 30, t.Length / 2)); for (int side = -1; side <= 1; side += 2) for (int half = -1; half <= 1; half += 2) { float q = Math.Clamp(at + half * 14, 0, t.Length); var o = t.C.Offset(q, side * 3.1f); var d = t.C.Dir(q) * side; l.Add(new StopInst(new Vector3(o.X, t.HeightAt(q) + 0.35f, o.Y), new Vector3(d.X, 0, d.Y), StreetStop.Streetcar, paint, half > 0, t.C.Piece(q) is { IsArc: true } bow ? MathF.Sign(bow.Sweep) * side / Math.Max(12, bow.R) : 0)); } } StreetStops.SetStops(l.ToArray());
    }

    public SignView StreetSigns; public RaisedStops HighStops;
    public TunnelView Tunnels;
    /// <summary>Whether the subway shows through the ground: in the Transit view, and while the player works on it. Otherwise nobody sees it.</summary>
    public bool Below => !Map.On && (View is DataView.Transit or DataView.Under || Life?.Selected is Walker { Deep: true } || SelT is { T.IsSubway: true } || Tool is RoadTool { Kind: RoadKind.Subway } or CivicTool { Def.Stop: RoadKind.Subway } or LineTool { Kind: TransitKind.Subway } or MoveTool { Held.Civic.Stop: RoadKind.Subway } or BulldozeTool { Digs: true });
    float? _aim; /// <summary>What the pointer is on for the zoom: the ground or bridge one sees there, whatever a tool makes of it. Null in the sky, and past the end of the land unless a tool works there.</summary>
    Vector3? _sight; static Vector3? Level(Vector3 o, Vector3 d, float y) => d.Y < -0.01f && o.Y > y ? o + d * ((y - o.Y) / d.Y) : null;
    bool OverUi { get { if (Session.Home && TestMouse != null) return false; /* three test games share one real mouse */ var c = GetViewport().GuiGetHoveredControl(); return c != null && c != Ov; } }
    Vector2? _clicked; // where a click happened: after a slow frame the pointer may be somewhere else already
    void PointAtGround()
    {
        var m = TestMouse ?? _clicked ?? GetViewport().GetMousePosition(); var o = Rig.Cam.ProjectRayOrigin(m); var d = Rig.Cam.ProjectRayNormal(m); _sight = null; _hasHover = City.Hf.Raycast(o, d, out var hit); if (Tool == LandT && LandT != null && (!_hasHover || !W.Inside(hit.X, hit.Z))) { _sight = Level(o, d, Math.Max(12, Rig.ShownFocus.Y)); if (_hasHover = d.Y < -0.01f) { hit = o + d * ((Math.Max(12, Rig.ShownFocus.Y) - o.Y) / d.Y); _hover = new Vector2(hit.X, hit.Z); } return; }
        if (!_hasHover && Tool is RoadTool { Kind: not RoadKind.Subway } && d.Y < -0.01f) { var p = _hover; float y = 0; for (int i = 0; i < 4; i++) { y = Math.Max(0, City.Hf.Sample(p.X, p.Y)); float t = (y - o.Y) / d.Y; p = new Vector2(Math.Clamp(o.X + d.X * t, 0, W.Size), Math.Clamp(o.Z + d.Z * t, 0, W.Size)); } if (_hasHover = W.Inside(p.X, p.Y, -1)) { _hover = p; RoadT.Aim = _aim = y; _sight = Level(o, d, y); } return; } // past the end of the land a road is meant to leave there
        if (!_hasHover) return;
        // Over water the surface counts, not the bed.
        if (hit.Y < 0 && d.Y < -0.001f) hit = o + d * (-o.Y / d.Y); _aim = hit.Y;
        // A bridge in front of the ground is what the pointer is on.
        float far = o.DistanceTo(hit); foreach (var net in new[] { City.Net, City.Rail }) if (City.RayDeck(net, o, d, far, out var deck)) { hit = deck; far = o.DistanceTo(deck); _aim = deck.Y; }
        _sight = hit; _hover = new Vector2(hit.X, hit.Z); if (RoadT == null) return; if (Tool is RoadTool { Kind: RoadKind.Subway }) { PointBelow(o, d); return; } RoadT.Aim = _aim; DozeT.Aim = _aim; if (Tool == DozeT) { DozeT.Glass = View == DataView.Transit && !Map.On; DozeT.Under = City.RayTunnel(o, d, out _, out _); DozeT.SeenSign = StreetSigns.Pick(o, d, far); } if (Tool == DozeT || Tool == MoveT) DozeT.Seen = MoveT.Seen = PickBuilding(o, d, far, out _, 12, 3);
    }

    /// <summary>With a subway tunnel in hand the pointer reaches through the ground: to a tunnel that is there, or else to the depth a new one would have.</summary>
    void PointBelow(Vector3 o, Vector3 d)
    {
        RoadT.Aim = _aim = null; if (d.Y > -0.02f) return; if (City.RayTunnel(o, d, out _, out var hit) != null) { _hover = new Vector2(hit.X, hit.Z); return; }
        var p = _hover; for (int i = 0; i < 6; i++) { float t = (City.Hf.Sample(p.X, p.Y) - RoadPlanner.Deep - o.Y) / d.Y; if (t < 0) return; p = new Vector2(Math.Clamp(o.X + d.X * t, 0, W.Size), Math.Clamp(o.Z + d.Z * t, 0, W.Size)); } _hover = p;
    }

    RoadEdge[] _painting; int _painted, _paintFor = -1, _paintMarks;
    void Paint(RoadEdge e) => Roads.SetData(e.Slot, View == DataView.Parking ? City.ParkLook(e) : City.Looks(e, City.Busy(e)), MathF.Min(1, e.TotalCars / 9000f), Glow(e.Slot));
    /// <summary>The colors of a big city a few roads a frame, so that no frame waits for all of them. The marks of kerbs and lanes only change with roads and lots: every fifth time is enough for the lots.</summary>
    void PaintSome()
    {
        if (_paintFor != City.RoadsVersion) { PushEdits(); return; } int to = Math.Min(_painting.Length, _painted + Math.Max(600, _painting.Length / 50)); for (; _painted < to; _painted++) Paint(_painting[_painted]); if (_painted < _painting.Length) return;
        _painting = null; _painted = 0; Roads.PushData(); if (++_paintMarks % 5 == 2) { City.Marked.Clear(); City.KerbMarks(Roads.Kerbs.Bits); Roads.Kerbs.Push(); } else if (_paintMarks % 5 == 4) { City.LaneMarks(Roads.Arrows.Bits); Roads.Arrows.Push(); }
    }
    /// <summary>The roads that an edit touched, at once. The rest of the city keeps its colors until its turn comes.</summary>
    void PushEdits()
    {
        if (City.EditsSince(_paintFor) is not { } l || _painting != null && City.Net.Edges.Count < 6000) { PushRoads(); return; } _painting = null; _painted = 0; _paintFor = City.RoadsVersion; Roads.Hold(); var some = City.Alive(l, City.Net); foreach (var e in some) Paint(e); Roads.PushData(); City.MarksOf(City.Remark(some), Roads.Kerbs.Bits, Roads.Arrows.Bits); Roads.Kerbs.Push(); Roads.Arrows.Push();
    }
    readonly HashSet<int> _glows = new();
    /// <summary>Something else is selected, here or by another player: only those marks change that are lit or were.</summary>
    void PushGlow() { if (_paintFor != City.RoadsVersion || City.Net.Edges.Count < 6000) { PushRoads(); return; } var was = _glows.ToArray(); Glows(); foreach (int at in was.Concat(_glows)) Roads.SetHighlight(at, Glow(at)); Roads.PushData(); }
    void Glows() { _glows.Clear(); if (SelE != null) _glows.Add(SelE.Slot); _glows.UnionWith(_theirE.Keys); }
    void PushRoads()
    {
        Glows(); _painting = null; _painted = 0; _paintFor = City.RoadsVersion; Roads.Hold(); foreach (var e in City.Net.Edges.Values) Paint(e); Roads.PushData(); City.Marked.Clear(); City.KerbMarks(Roads.Kerbs.Bits); Roads.Kerbs.Push(); City.LaneMarks(Roads.Arrows.Bits); Roads.Arrows.Push();
    }

    // ------------------------------------------------------------ data maps

    public void SetView(DataView v)
    {
        View = v; Sky.DataView = v is DataView.None or DataView.Zones ? 0 : 1; Roads?.SetTrafficView(v == DataView.Traffic ? 1 : v == DataView.Parking ? 2 : 0); _push = -1e9; /* at once */ if (Tool is not (ZoneTool or CenterTool)) Zones?.Show(v == DataView.Zones || Tool is RoadTool, v == DataView.Zones); _dataT = 0; if (v is DataView.None or DataView.Traffic or DataView.Zones or DataView.Flows or DataView.Transit or DataView.Under) _terrain?.SetOverlay(null, 0); _tintFor = -1; Hud.RefreshView(); if (DozeT != null) { DozeT.Glass = v == DataView.Transit; if (Tool == DozeT) Hud.RefreshTool(); /* what it takes first depends on the view */ }
    }
    public static Color Ramp(float v, bool goodHigh) { v = Math.Clamp(v, 0, 1); if (!goodHigh) v = 1 - v; var a = new Color(0.82f, 0.16f, 0.13f); var b = new Color(0.97f, 0.78f, 0.24f); var c = new Color(0.17f, 0.66f, 0.33f); return v < 0.5f ? a.Lerp(b, v * 2) : b.Lerp(c, v * 2 - 1); }
    void PaintData()
    {
        var (map, good) = View switch { DataView.Land => (City.LandValue, true), DataView.Air => (City.Air, false), DataView.Noise => (City.Noise, false), DataView.Crime => (City.Crime, false), DataView.Police => (City.CovPolice, true), DataView.Fire => (City.CovFire, true), DataView.Health => (City.CovHealth, true), DataView.School => (City.CovSchool, true), DataView.Parks => (City.CovPark, true), DataView.Jobs => (People_(b => Math.Min(1, (b.Edge?.Jobless ?? 0) * 3.5f)), false), DataView.Education => (People_(b => b.Education / 130f), true), DataView.Parking => (ParkField(), true), DataView.Empty => (EmptyField(), false), _ => (null, true) }; if (map == null) return;
        bool homes = View is DataView.Jobs or DataView.Education, cover = View is >= DataView.Police and <= DataView.Parks, high = View == DataView.School;
        Parallel.For(0, W.SimN, z => { for (int x = 0; x < W.SimN; x++) { int i = z * W.SimN + x; float v = high ? Math.Max(map[i], City.CovHigh[i]) : map[i], a = View == DataView.Empty ? v * 0.75f : View == DataView.Parking ? Math.Min(0.5f, _mapW[i] * 0.25f) : homes ? Math.Min(0.88f, _mapW[i] * 3) : cover ? Math.Min(0.86f, v * 6) : View == DataView.Land ? 0.8f : Math.Min(0.86f, 0.12f + v * 5); var c = Ramp(v, good); int k = i * 4; _dataPx[k] = (byte)(c.R * 255); _dataPx[k + 1] = (byte)(c.G * 255); _dataPx[k + 2] = (byte)(c.B * 255); _dataPx[k + 3] = (byte)(a * 255); } });
        var img = Image.CreateFromData(W.SimN, W.SimN, false, Image.Format.Rgba8, _dataPx); if (_dataTex == null) _dataTex = ImageTexture.CreateFromImage(img); else _dataTex.Update(img); _terrain.SetOverlay(_dataTex, 0.9f);
    }

    float[] _mapV, _mapW;
    /// <summary>Spreads a value that belongs to homes over the ground around them.</summary>
    float[] People_(Func<Building, float> f)
    {
        Array.Clear(_mapV); Array.Clear(_mapW); foreach (var b in City.Buildings.Values) if (b.IsHome && b.State == BuildState.Active) { float v = f(b); int cx = (int)(b.Center.X / 16), cz = (int)(b.Center.Y / 16); for (int z = Math.Max(0, cz - 3); z <= Math.Min(W.SimN - 1, cz + 3); z++) for (int x = Math.Max(0, cx - 3); x <= Math.Min(W.SimN - 1, cx + 3); x++) { float w = Math.Max(0, 1 - ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / 11f); if (w <= 0) continue; int i = z * W.SimN + x; _mapV[i] += v * w; _mapW[i] += w; } }
        for (int i = 0; i < _mapV.Length; i++) if (_mapW[i] > 0) _mapV[i] /= _mapW[i]; return _mapV;
    }

    // ------------------------------------------------------------ tools and selection

    public void SetTool(ITool t)
    {
        if (t != null && Party?.Adrift == true) { Hud.OpenLost(); return; } if (Tool == t) { if (t != null) { t.Exit(); t.Enter(); } return; } Tool?.Exit(); Tool = t; t?.Enter(); Rig.Beyond = t != null && t == LandT; if (t != null) { Select(null, null); Life?.Select(null); }
        if (Tool is not (ZoneTool or CenterTool)) Zones?.Show(View == DataView.Zones || t is RoadTool, View == DataView.Zones); Hud.RefreshTool();
    }
    /// <summary>An empty plot with a zone: its panel says why nothing stands there.</summary>
    public void SelectPlot(ZoneCell c) { Life?.Select(null); Select(null, null); SelC = c; SelectionChanged?.Invoke(); }
    public void Select(Building b, RoadEdge e, RoadEdge track = null) { DropHood(); SelB = b; SelE = e; SelT = track; SelC = null; if (Blds != null) { Blds.Highlight(b); PushGlow(); } if ((b != null || e != null || track != null) && Life?.Who != null) Life.Select(null); SelectionChanged?.Invoke(); }

    void Pick()
    {
        var m = TestMouse ?? _clicked ?? GetViewport().GetMousePosition(); var o = Rig.Cam.ProjectRayOrigin(m); var d = Rig.Cam.ProjectRayNormal(m); float far = City.Hf.Raycast(o, d, out var hit) ? o.DistanceTo(hit) : 9000; var b = PickBuilding(o, d, far, out float bt); if (((View is DataView.Hoods or DataView.Flows) || City.Free && DevLinks && b == null && City.RoadAt(_hover, 6, _aim, out _) == null) && _hasHover) { Sfx.Play("click"); SelectHood(City.HoodAtSpot(_hover)); return; } var a = Map.On ? null /* MAP */ : Life.PickAt(o, d, b != null ? bt : far); Sfx.Play("click");
        if (a != null) { Select(null, null); Life.Select(a); return; } if (Below && b?.Civic?.Stop is null && City.RayTunnel(o, d, out _, out _) is { } tunnel) { Life.Select(null); Select(null, null, tunnel); return; } if (b != null) { Select(b, null); return; }
        var e = _hasHover ? City.RoadAt(_hover, 18, _aim, out _) : null; if (e != null) { e.C.Closest(_hover, out float dd); if (dd > e.T.Half + 0.5f) e = null; } Life.Select(null); var tr = _hasHover ? City.Pointed(City.Rail, _hover, 6, _aim, out float ts) : null; if (tr != null && (e == null || MathF.Abs(tr.HeightAt(tr.C.Closest(_hover, out _)) - (_aim ?? 0)) < 1.2f)) { Select(null, null, tr); return; } var on = _hasHover && e == null ? City.BuildingAt(_hover) : null; if (on == null && e == null && _hasHover && City.Zones.CellAt(_hover) is { B: null, Zone: not (Zone.None or Zone.Civic) } plot) { SelectPlot(plot); return; } Select(on, e);
    }
    /// <summary>The building the pointer is on. <paramref name="tall"/>: only ones at least this high; <paramref name="inside"/>: this far inside the edge of the lot.</summary>
    Building PickBuilding(Vector3 o, Vector3 d, float far, out float best, float tall = 0, float inside = 0)
    {
        best = far; Building hit = null; var a = new Vector2(o.X, o.Z); var end = o + d * Math.Min(far, 3000);
        foreach (var b in City.BuildingsIn(new Rect2(a, Vector2.Zero).Expand(new Vector2(end.X, end.Z)).Grow(2)))
        {
            // The lot as an upright prism: clip the ray against its sides, then against ground and roof.
            float t0 = 0, t1 = best, h = Math.Max(2, BuildingFactory.HeightFor(b.Look, b.Spec.Stage)) * (b.State == BuildState.Construction ? Math.Max(0.1f, b.Progress) : 1), s = MathF.Sign(Poly.SignedArea(b.Ground)); bool ok = h >= tall;
            for (int i = 0; i < 4 && ok; i++) { var p = b.Ground[i]; var e = b.Ground[(i + 1) % 4] - p; var n = new Vector2(-e.Y, e.X) * s; float dn = d.X * n.X + d.Z * n.Y, pn = (a - p).Dot(n) - inside * e.Length(); if (MathF.Abs(dn) < 1e-6f) { ok = pn >= 0; continue; } float t = -pn / dn; if (dn > 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t); ok = t0 < t1; }
            if (!ok) continue; if (MathF.Abs(d.Y) > 1e-5f) { float u = (b.Y + Terraces.Span(b.Spec).low - 0.5f - o.Y) / d.Y, v = (b.Y + h * 0.85f - o.Y) / d.Y; t0 = Math.Max(t0, Math.Min(u, v)); t1 = Math.Min(t1, Math.Max(u, v)); } if (t0 < t1 && t0 < best) { best = t0; hit = b; }
        }
        return hit;
    }

    // ------------------------------------------------------------ input

    bool _orbit, _pan; float _moved;
    public override void _UnhandledInput(InputEvent ev)
    {
        if (!Playing || City == null || Busy) return;
        switch (ev)
        {
            case InputEventMouseButton mb:
                if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed && Hud.ChatWheel(mb.Position)) { } else if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) Rig.Zoom(mb.Factor > 0 ? mb.Factor : 1, _sight); else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) Rig.Zoom(-(mb.Factor > 0 ? mb.Factor : 1), null);
                else if (mb.ButtonIndex == MouseButton.Right) { if (mb.Pressed) { _orbit = true; _moved = 0; } else if (_orbit) { _orbit = false; if (_moved < 7) Back(); } } else if (mb.ButtonIndex == MouseButton.Middle) _pan = mb.Pressed;
                else if (mb.ButtonIndex == MouseButton.Left) { _clicked = mb.Position; try { PointAtGround(); if (Tool != null) { if (_hasHover || !mb.Pressed) { if (mb.Pressed) Tool.Hover(_hover, false); Tool.Click(_hover, mb.Pressed); Hud.RefreshTool(); } } else if (mb.Pressed) Pick(); } finally { _clicked = null; } }
                break;
            case InputEventMouseMotion mm: if (_orbit) { _moved += mm.Relative.Length(); if (_moved > 5) Rig.Orbit(mm.Relative); } else if (_pan) { Rig.Follow = null; Life.Following = false; Rig.Pan(mm.Relative); } break;
            case InputEventMagnifyGesture g: Rig.Zoom((g.Factor - 1) * 8, null); break; case InputEventPanGesture g: Rig.Zoom(-g.Delta.Y, null); break;
            case InputEventKey { Pressed: true } k: if (OnKey(k)) GetViewport().SetInputAsHandled(); break;
        }
    }
    public override void _Input(InputEvent ev)
    {
        // The hint of the button that was just clicked would take Esc for itself, and the window would stay.
        if (ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } && City != null && !Busy && Hud.WindowOpen && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit)) { Back(true); GetViewport().SetInputAsHandled(); return; }
        if (ev is InputEventMouseButton { Pressed: false } mb) { if (mb.ButtonIndex == MouseButton.Middle) _pan = false; if (mb.ButtonIndex == MouseButton.Left && Tool != null && OverUi) Tool.Click(_hover, false); }
    }

    /// <summary>One step back: stop the road, put the tool away, drop the selection, open the menu.</summary>
    void Back(bool menu = false)
    {
        if (Hud.CloseWindow() || Hud.CloseLetter()) return; if (Tool != null) { if (!Tool.Cancel()) SetTool(null); Hud.RefreshTool(); return; } if (Life.Who != null || SelB != null || SelE != null || SelT != null || SelC != null || SelH != null) { Life.Select(null); Select(null, null); return; } if (View != DataView.None) { SetView(DataView.None); return; } if (Map.On) { Map.On = false; return; } if (menu) Hud.OpenMenu();
    }

    bool OnKey(InputEventKey k)
    {
        if (Hud.Typing && k.Keycode != Key.Escape) return false; if (k.CtrlPressed || Mac && k.MetaPressed) { if (k.Keycode == Key.Z && !k.Echo) { Undo(); return true; } if (k.Keycode == Key.S && !k.Echo) { SaveNow(City.Name); return true; } return false; }
        if (Hud.LetterOpen && k.Keycode != Key.Escape) return false; if (Tool != null && Tool.Key(k.Keycode)) { Hud.RefreshTool(); return true; } if (k.Echo) return false;
        switch (k.Keycode)
        {
            case Key.Enter: case Key.KpEnter: return Hud.OpenChat(); case Key.Escape: Back(true); return true; case Key.Space: City.Paused = !City.Paused; return true; case Key.Key1: case Key.Key2: case Key.Key3: case Key.Key4: City.Paused = false; City.Speed = (int)(k.Keycode - Key.Key0); return true;
            case Key.B: SetTool(Tool == DozeT ? null : DozeT); return true; case Key.R: Hud.OpenGroup("Roads"); return true; case Key.Z: Hud.OpenGroup("Zones"); return true; case Key.P: Hud.OpenGroup("Parks"); return true; case Key.U: Hud.OpenGroup("Utilities"); return true; case Key.G: Hud.OpenGroup("Buildings"); return true; case Key.O: Hud.OpenGroup("Unique"); return true; case Key.L: Hud.OpenLayouts(); return true; case Key.K: Hud.OpenGroup("Land"); return true; case Key.C: Hud.OpenGroup("Services"); return true; case Key.T: Hud.OpenGroup("Transit"); return true; case Key.F: ToggleFollow(); return true; case Key.H: Hud.Visible = !Hud.Visible; return true; case Key.Quoteleft: Hud.ShowIcons = !Hud.ShowIcons; Hud.Toast(Hud.ShowIcons ? "Neighborhood bubbles are back" : "Neighborhood bubbles are hidden. Press ` to show them again", 0); return true;
            case Key.F5: SaveNow(City.Name); return true; case Key.F12: Shot(); return true; case Key.F10: if (Settings.Dev || City.Free) ToggleDev(); return true; case Key.F9: Hud.ToggleDevPanel(); return true; case Key.V: SetTool(Tool == MoveT ? null : MoveT); return true; case Key.N: ToggleUnder(); return true; case Key.M: Map.On = !Map.On; return true; // MAP
        }
        return false;
    }
    public void ToggleDev() { if (Visiting) { Hud.Toast("Only the host can turn dev mode on or off", 0); return; } City.Free = !City.Free; if (!City.Free) { City.Boost = false; if (Tool == AssetT) SetTool(null); } else if (City.Over) { City.Over = false; City.RedMonths = 0; City.Desk.Clear(); } Hud.Toast(City.Free ? "Dev mode on. Money is unlimited, and Buildings places anything anywhere" : "Dev mode off", 1); Hud.DevChanged(); }
    public void Undo()
    {
        SelB = null; SelE = null; SelT = null; SelC = null; if (Tool == null || !Tool.TakeBack()) { string w = City.Undo(); Hud.Toast(w switch { null => "Nothing to undo", "road" => "Road undone", "roads" => "Roads undone", "upgrade" => "Road change undone", "sign" => "Sign undone", "roundabout" => "Roundabout undone", "bulldoze" => "Demolition undone", "zone" => "Zoning undone", "rail" => "Track undone", "center" => "City center undone", "move" => "Moved back", "trees" => "Trees undone", "line" => "Line change undone", "changed" => "Somebody has built there since, so it stays", _ => "Undone" }, 0); if (w != null) Sfx.Play("click"); } else Sfx.Play("click");
        Hud.RefreshTool(); SelectionChanged?.Invoke();
    }
    public void ToggleFollow() { if (Life.Who == null) return; Life.Following = !Life.Following; if (Life.Following) { Rig.Dist = Math.Min(Rig.Dist, 26); Rig.Pitch = Math.Min(Rig.Pitch, 0.42f); Rig.Follow = Life.WhereNow; } else Rig.Follow = null; Hud.RefreshTool(); }
    public async void SaveNow(string name, bool sure = false)
    {
        if (Visiting) { Hud.Toast("The host's computer saves this city", 0); return; } if (City.Guided) { Hud.Toast("The tutorial is only for practice and is not saved", 0); return; } // A city keeps its own file. Under any other name that is taken it would wipe out another city.
        if (!sure && !SaveGame.Same(name, City.Name) && SaveGame.Taken(name)) { Hud.Ask($"There is already a city called {name}", "Saving under this name replaces it, and it can't be brought back.", ("Replace it", () => SaveNow(name, true), "save"), ("Choose another name", Hud.SaveAs, "close")); return; }
        var c = City; string was = c.Name, why; c.Name = name; why = await Store(c, name); if (why != null) c.Name = was; if (!IsInstanceValid(this) || !IsInsideTree()) return; Hud.Toast(why == null ? "Saved" : $"Not saved. {why}", why == null ? 1 : 3); Hud.RefreshSaves();
    }
    void Shot() { string d = ProjectSettings.GlobalizePath("user://screenshots"); System.IO.Directory.CreateDirectory(d); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(d, $"{City.Name} {DateTime.Now:yyyy-MM-dd HHmmss}.png")); Hud.Toast("Picture saved", 0); }

    // ------------------------------------------------------------ lines and labels in the scene

    /// <summary>Each station in the underground view: its name, the line, and how many wait on the platforms.</summary>
    void UnderLabels(Overlay o)
    {
        foreach (var g in City.Stops.Where(s => s.Kind == TransitKind.Subway && s.B != null).GroupBy(s => s.B)) { var b = g.Key; var at = new Vector3(b.Center.X, b.Y + 4, b.Center.Y); float d = at.DistanceTo(Rig.Cam.GlobalPosition); if (d > 4500) continue; var (w, m) = Life.FolkAt(b); o.Label(at, (b.Name ?? g.First().Name) + (w + m > 0 && d < 1500 ? $"    {w} waiting" + (m > 0 ? $", {m} walking" : "") : ""), Colors.White, Vector2.Zero, 14); }
    }
    /// <summary>The N key, the map list and the button at a station: the city turns pale and everything below it shows.</summary>
    public void ToggleUnder(Building at = null)
    {
        bool on = at != null || View != DataView.Under; Map.On = false; SetView(on ? DataView.Under : DataView.None); if (at != null) { Rig.Follow = null; Life.Following = false; Rig.GoTo(new Vector3(at.Center.X, at.Y - 8, at.Center.Y), 62); }
        if (on && !City.Rail.Edges.Values.Any(e => e.T.IsSubway)) Hud.Toast("No subway yet. Build stations and tunnels under Transit", 0);
    }

    readonly List<Vector3> _line = new();
    void PaintOverlay(Overlay o)
    {
        if (City == null || Busy || Life == null) return; Hud.PaintLesson(o); if (Tool is LineTool) LinesMap(o); /* under the new route and its numbers */ if (Party.On) { o.Rec = Drawn = new Sketch(); Tool?.DrawOverlay(o); o.Rec = null; PaintPicks(o); Party.Draw(o); } else Tool?.DrawOverlay(o); if (Tool is RoadTool) { var f = Rig.Focus; /* close to the ground only near the edge: it would lie across the whole street */ if (Math.Min(Math.Min(f.X, f.Z), Math.Min(W.Size - f.X, W.Size - f.Z)) < 300 + Rig.Shown * 4) LandT.Border(o, new Color(0.45f, 0.95f, 0.60f, 0.6f), 2); }
        if (Life.Selected is { } a)
        {
            _line.Clear(); a.Ahead(City, _line); for (int i = 0; i < _line.Count; i++) _line[i] += Vector3.Up * 0.25f; o.Poly3(_line, new Color(0.40f, 0.80f, 1f, 0.85f), 3); if (_line.Count > 1) o.Ring(_line[^1], 2.2f, new Color(1f, 0.86f, 0.35f), 2.5f);
            if (!Life.Following) o.Label(a.Pos + Vector3.Up * (a is Walker ? 2.3f : 2.6f), a.P.Name, Colors.White, new Vector2(0, -16), 14);
        }
        else if (Life.Inside != null && Life.WhereNow is { } w) o.Label(w + Vector3.Up * 3, Life.Who.Name, Colors.White, new Vector2(0, -16), 14);
        if (SelE != null && ShowRoutes && City.Net.Edges.ContainsKey(SelE.Id)) Routes(o);
        if (SelT != null) { _line.Clear(); int q = SelT.C.Dots(2, 16); for (int i = 0; i <= q; i++) _line.Add(SelT.Pos(SelT.Length * i / q) + Vector3.Up * 0.8f); o.Poly3(_line, new Color(0.45f, 0.80f, 1f), 4); }
        if (SelC != null) { _line.Clear(); for (int i = 0; i <= SelC.P.Length; i++) { var p = SelC.P[i % SelC.P.Length]; _line.Add(new Vector3(p.X, Math.Max(City.Hf.Sample(p.X, p.Y), 0) + 0.6f, p.Y)); } o.Poly3(_line, new Color(0.45f, 0.80f, 1f), 3); }
        if (View == DataView.Traffic || Tool is RoadTool { Mode: RoadMode.Junction }) Jams(o); if (Tool is not LineTool && (View == DataView.Transit || Tool is RoadTool { Kind: RoadKind.Rail or RoadKind.Subway } || Tool is CivicTool { Def: { Stop: not null } or { Look: Look.TramDepot or Look.BusDepot } })) LinesMap(o);
        if (View == DataView.Parking) Parks(o); if (View == DataView.Empty) Empties(o); if (View == DataView.Under) UnderLabels(o); if (View == DataView.Flows) Flows(o); PaintHoods(o); PaintDev(o); if (Tool == null && Rig.Shown < 1400 && !Map.On /* MAP */) Troubles(o);
    }

    /// <summary>Who uses this road, and where they come from and go to.</summary>
    void Routes(Overlay o)
    {
        int n = 0; foreach (var t in City.TripsOn(SelE.Id))
        {
            if (n++ > 60) break; var c = t.Mode switch { Mode.Walk => new Color(0.55f, 0.95f, 0.55f, 0.35f), Mode.Bus => new Color(1f, 0.6f, 0.9f, 0.4f), Mode.Rail => new Color(1f, 0.92f, 0.4f, 0.45f), Mode.Truck => new Color(1f, 0.66f, 0.3f, 0.4f), _ => new Color(0.45f, 0.75f, 1f, 0.35f) };
            _line.Clear(); for (int k = 0; k < t.Edges.Length; k++) { if (!City.Net.Edges.TryGetValue(t.Edges[k], out var e)) break; int q = e.C.Dots(1, 5); for (int i = 0; i <= q; i++) { float s = e.Length * i / q; if (t.Dirs[k] == 1) s = e.Length - s; _line.Add(e.Pos(s) + Vector3.Up * 0.5f); } } o.Poly3(_line, c, 2);
        }
    }
    /// <summary>How full the junctions are, and how far their queues reach back.</summary>
    void Jams(Overlay o)
    {
        float reach = Math.Min(2600, Rig.Shown * 1.7f); var at = new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z); int shown = 0; var l = new List<(RoadNode n, float w)>(); foreach (var n in City.Net.Nodes.Values) if (n.Legs.Length > 2 && n.P.DistanceTo(at) < reach) l.Add((n, n.Factor)); l.Sort((a, b) => b.w.CompareTo(a.w)); var used = new List<Vector2>();
        foreach (var (n, w) in l)
        {
            var p = n.Pos + Vector3.Up; if (Rig.Cam.IsPositionBehind(p)) continue; foreach (var g in n.Legs) if (g.CanArrive && g.E.Queue[g.Way] * Junctions.Real > 2) { float len = Math.Min(g.E.Length - g.Cut, g.E.Queue[g.Way] * Junctions.Real * Junctions.Room / Math.Max(1, g.E.T.Lanes(g.Way))); _line.Clear(); float side = -Math.Max(1.6f, g.E.T.OneWay ? 0 : g.E.T.Asphalt * 0.45f); for (int i = 0; i <= 6; i++) { float s = g.Cut + len * i / 6; var q = g.Off(s, g.E.T.OneWay ? 0 : side); _line.Add(new Vector3(q.X, g.Y(s) + 0.6f, q.Y)); } o.Poly3(_line, new Color(RoadTool.Heat(g.E.Fill[g.Way]), 0.9f), 5); }
            if (shown > 46 || w < 0.02f) continue; var sc = Rig.Cam.UnprojectPosition(p); if (used.Any(u => u.DistanceTo(sc) < 46)) continue; used.Add(sc); shown++; o.Label(p + Vector3.Up * 2, $"{w:0.00}", RoadTool.Heat(w), Vector2.Zero, 13);
        }
    }

    /// <summary>Every line in its color with its stops, and how many people use them.</summary>
    void LinesMap(Overlay o)
    {
        foreach (var l in City.Lines)
        {
            if (Tool is LineTool lt && l.Kind != lt.Kind && View != DataView.Transit) continue;
            bool deep = l.Kind == TransitKind.Subway; /* near by, the tunnel itself shows the way */ var col = RailRenderer.LineColor(l.Paint).Lightened(0.15f); var seen = new HashSet<RoadEdge>(); if (!deep || Rig.Shown > 1100) { _line.Clear(); foreach (var w in l.Way) /* one stroke as long as the line goes on, a hundred short ones took most of the frame */ { if (!seen.Add(w.e)) { if (_line.Count > 1) o.Poly3(_line, col, 4); _line.Clear(); continue; } int q = w.e.C.Dots(1, 8); for (int i = 0; i <= q; i++) { var v = w.e.Pos(w.e.Length * (w.d == 0 ? i : q - i) / q) + Vector3.Up; if (_line.Count > 0 && i == 0 && v.DistanceSquaredTo(_line[^1]) > 3600) { o.Poly3(_line, col, 4); _line.Clear(); } if (_line.Count == 0 || v.DistanceSquaredTo(_line[^1]) > 1) _line.Add(v); } } if (_line.Count > 1) o.Poly3(_line, col, 4); }
            foreach (var s in l.Stops) { var p = new Vector3(s.P.X, deep && s.B != null ? s.B.Y + 2 : s.Track.HeightAt(s.S) + 2, s.P.Y); o.Ring(p, 9, col, 3); if (Rig.Shown < 2600 && Tool is not LineTool) o.Tag(p + Vector3.Up * 6, $"{s.Name}    {s.On:N0} a day{(City.CrowdAt(s) > 0.85f ? $", {City.CrowdAt(s) * 100:0}% full" : "")}", City.CrowdAt(s) > 1 ? new Color(1, 0.7f, 0.6f) : Colors.White, 12); }
        }
        if (View == DataView.Transit && Tool is not LineTool) foreach (var l in City.Lines) if (City.StateOf(l) is { Bad: > 0 } st) { var s = st.Where ?? l.Stops[0]; o.Apart(new Vector3(s.P.X, s.Track.HeightAt(s.S) + 14, s.P.Y), $"{l.Name}: {char.ToLower(st.Word[0])}{st.Word[1..]}", st.Bad > 1 ? new Color(1, 0.6f, 0.5f) : new Color(1, 0.85f, 0.4f), new Vector2(0, -30), 13); }
    }
    void Troubles(Overlay o)
    {
        // One tag for a cluster, with how many it stands for, so they never pile up.
        float reach = Math.Min(900, Rig.Shown * 1.6f); var at = new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z); var tags = new List<(Vector2 s, Vector3 p, string t, int n)>();
        foreach (var b in City.BuildingsIn(new Rect2(at, Vector2.Zero).Grow(reach))) { if (b.State == BuildState.Construction) continue; string t = City.BlazeAt(b) != null ? "On fire" : b.State == BuildState.Abandoned ? null /* they have a map of their own */ : !b.Powered && !City.OutFor(b) ? "No power" : !b.Watered && b.Spec.Stage > 1 ? "No water" : null; if (t == null) continue; var p = new Vector3(b.Center.X, b.Y + BuildingFactory.HeightFor(b.Look, b.Spec.Stage) + 2, b.Center.Y); if (Rig.Cam.IsPositionBehind(p)) continue; var s = Rig.Cam.UnprojectPosition(p); int k = tags.FindIndex(x => x.t == t && MathF.Abs(x.s.X - s.X) < 150 && MathF.Abs(x.s.Y - s.Y) < 70); if (k >= 0) { var x = tags[k]; tags[k] = (x.s, x.p, x.t, x.n + 1); } else if (tags.Count < 40) tags.Add((s, p, t, 1)); }
        foreach (var (_, p, t, n) in tags) o.Apart(p, n > 1 ? $"{t}  {n}" : t, t == "On fire" ? new Color(1, 0.6f, 0.5f) : new Color(1, 0.85f, 0.4f), Vector2.Zero, 12);
    }
}

/// <summary>Choices that belong to the player rather than to a city.</summary>
public static class Settings
{
    const string File = "user://settings.cfg"; public static float UiScale = 1; /// <summary>What the others call this player.</summary>
    public static string Player = ""; /// <summary>Another room server than the one that came with the game; empty for that one.</summary>
    public static string Rooms = ""; /// <summary>The version that last ran here, so that the news of a new one shows once.</summary>
    public static string Seen = ""; /// <summary>Move at the screen edge, and day and night: kept here until the game has its camera.</summary>
    public static bool Edge, Days = true;
    /// <summary>How many people the city remembers for good. 0 follows the graphics preset and the memory in this computer.</summary>
    public static int People; public static int PeopleAuto => (int)((Gfx.Preset switch { GfxPreset.Low => 60, GfxPreset.Medium => 200, GfxPreset.High => 500, _ => 1500 }) * (OS.GetMemoryInfo()["physical"].AsInt64() switch { > 0 and < 9000000000L => 0.5f, > 45000000000L => 4, > 28000000000L => 2, _ => 1 }));
    /// <summary>Cards that can carry Ultra: the upper end of recent generations.</summary>
    static bool Strong => System.Text.RegularExpressions.Regex.IsMatch(RenderingServer.GetVideoAdapterName(), @"RTX (4070 Ti|4080|4090|50[789]0)|RX (7900|90[78]0)"); /// <summary>Built-in graphics that start on Low; Apple's chips and the big ones of Intel and AMD manage Medium.</summary>
    static bool Weak => !System.Text.RegularExpressions.Regex.IsMatch(RenderingServer.GetVideoAdapterName(), @"Apple M|Arc|Radeon\D* [6-8][5-9]0M"); public static int PeopleLimit => People > 0 ? People : PeopleAuto;
    /// <summary>What the unlock code for dev mode gives. Here are only three digits of its fingerprint, short on purpose: this source is public, and with a full one anybody could try out codes at home until one fits. Three digits fit thousands of words, so they tell nobody which one it is.</summary>
    static string _dev = ""; const string DevIs = "003"; static bool Fits(string key) { try { return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Convert.FromHexString(key))).StartsWith(DevIs) && key.Length == 64; } catch (FormatException) { return false; } }
    /// <summary>Whether the player has unlocked dev mode on this computer. Until then no menu and no key offers it.</summary>
    public static bool Dev { get; private set; }
    /// <summary>Slow on purpose: call it beside the game.</summary>
    public static string DevKey(string code) => Convert.ToHexString(RoomServer.SecretOf("dev " + (code ?? "").Trim()));
    public static bool Unlock(string key) { if (!Fits(key)) return false; _dev = key; return Dev = true; }
    public static void Lock() { _dev = ""; Dev = false; }
    public static void Load()
    {
        var f = new ConfigFile(); bool has = f.Load(File) == Error.Ok; bool small = RenderingServer.GetVideoAdapterType() != RenderingDevice.DeviceType.DiscreteGpu;
        Gfx.Preset = ForTest is { } wish ? wish : has ? (GfxPreset)(int)f.GetValue("video", "preset", 1) : small ? Weak ? GfxPreset.Low : GfxPreset.Medium : Strong ? GfxPreset.Ultra : GfxPreset.High; Gfx.Scale = (float)f.GetValue("video", "scale", 0f); Sfx.Volume = (float)f.GetValue("sound", "volume", 0.6f); UiScale = (float)f.GetValue("ui", "scale", 1f); People = (int)f.GetValue("city", "people", 0); DisasterView.Shakes = (bool)f.GetValue("ui", "shake", true); Units.Metric = (bool)f.GetValue("ui", "metric", false); Player = Session.Clean((string)f.GetValue("party", "name", ""), 24); Rooms = Session.Clean((string)f.GetValue("party", "rooms", ""), 200); try { byte[] key = Convert.FromHexString((string)f.GetValue("party", "key", "")); CityGame.Rooms.Secret = key.Length == 32 ? key : null; } catch (FormatException) { } Seen = has ? (string)f.GetValue("ui", "seen", "") : Updates.Mine; Edge = (bool)f.GetValue("ui", "edge", false); Days = (bool)f.GetValue("ui", "daycycle", true); Unlock((string)f.GetValue("ui", "extra", ""));
    }
    /// <summary>For tests: the graphics from the start, or everything would be drawn twice.</summary>
    public static GfxPreset? ForTest;
    public static void Save(Game g) { var f = new ConfigFile(); f.SetValue("video", "preset", (int)Gfx.Preset); f.SetValue("video", "scale", Gfx.Scale); f.SetValue("sound", "volume", Sfx.Volume); f.SetValue("ui", "scale", UiScale); f.SetValue("city", "people", People); f.SetValue("ui", "metric", Units.Metric); f.SetValue("party", "name", Player); f.SetValue("party", "rooms", Rooms); f.SetValue("party", "key", CityGame.Rooms.Secret is { } key ? Convert.ToHexString(key) : ""); f.SetValue("ui", "extra", _dev); f.SetValue("ui", "seen", Seen); f.SetValue("ui", "edge", g.Rig.EdgeScroll); f.SetValue("ui", "shake", DisasterView.Shakes); f.SetValue("ui", "daycycle", g.DayCycle); f.Save(File); }
}
