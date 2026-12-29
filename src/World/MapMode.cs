using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The web map: the same city, camera and clicks, drawn like an online map. Land, water and buildings keep their meshes and get
/// flat colours; streets, tracks and names are drawn anew (MapRoads, MapLabels); everything small is hidden. The two looks never
/// mix: the last picture of one fades away over the other, so each only has to be right by itself.
/// </summary>
public sealed partial class MapMode : Node3D
{
    const float Fade = 0.34f;
    Game _g; bool _on, _traffic, _transit; Godot.Environment _env; TextureRect _veil; float _left; MapRoads _roads; MapBuildings _blds; MapLabels _names; PanelContainer _strip; Button _bTraffic, _bTransit; readonly List<Node3D> _hidden = new(); ImageTexture _land; bool _landOld = true; Task<byte[]> _making; float _low = 1; double _tick, _check; Vector4 _state; City _for;
    /// <summary>Other things of the scene that have no place on a map can join this group.</summary>
    public const string HideGroup = "map_hide";
    static bool _ready;

    public void Init(Game g)
    {
        _g = g; ProcessPriority = 900; if (!_ready) { _ready = true; if (!ProjectSettings.HasSetting("shader_globals/map_state")) RenderingServer.GlobalShaderParameterAdd("map_state", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(1, 900, 8000, 20000)); }
        EnvShared.EnsureGlobals(); _env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.965f, 0.965f, 0.957f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.9f, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled, TonemapMode = Godot.Environment.ToneMapper.Linear };
        var ui = g.Hud.GetParent(); _names = new MapLabels(g) { Visible = false }; ui.AddChild(_names); ui.MoveChild(_names, g.Hud.GetIndex()); _veil = new TextureRect { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale }; ui.AddChild(_veil); ui.MoveChild(_veil, g.Hud.GetIndex()); _veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Panel(); g.SelectionChanged += () => { if (_on) _roads.Highlight(g.SelE); };
    }

    // ------------------------------------------------------------ on and off

    public bool On { get => _on; set { if (value == _on || _g.City == null || _g.Busy) return; Veil(); if (value) Enter(); else Leave(); } }
    /// <summary>Colours the streets by how busy they are right now.</summary>
    public bool Traffic { get => _traffic; set { _traffic = value; _bTraffic?.SetPressedNoSignal(value); if (_on) Overlays(); } }
    /// <summary>Shows the transit lines in their colours, with every stop.</summary>
    public bool Transit { get => _transit; set { _transit = value; _bTransit?.SetPressedNoSignal(value); if (!value) DropStop(); if (_on) Overlays(); } }
    bool _jams, _parks; /* the traffic data map means the same thing here */ bool Jams => _traffic || _g.View is DataView.Traffic or DataView.Parking; void Overlays() { bool jams = Jams, parks = _g.View == DataView.Parking; if (jams != _jams || parks != _parks) _tick = 0; _jams = jams; _parks = parks; _roads.Parking = parks; _roads.Traffic = jams; _roads.Transit = _transit; if (_names.Stops != _transit) { _names.Stops = _transit; _names.Stale(); } }
    /// <summary>Squares of buildings that are still being made, for tests.</summary>
    internal int Waiting => _blds?.Waiting ?? 0;
    /// <summary>Another city is about to open.</summary>
    public void Close() { DropStop(); if (_on) Leave(); if (_for == null) return; _for.Hf.Changed -= OnLand; _for = null; _roads?.Free(); _roads = null; _blds?.Free(); _blds = null; _names.Clear(); _landOld = true; }

    /// <summary>Holds the last picture on screen and lets it fade.</summary>
    void Veil() { if (DisplayServer.GetName() == "headless") return; using var img = GetViewport().GetTexture().GetImage(); _veil.Texture = ImageTexture.CreateFromImage(img); _veil.Visible = true; _veil.Modulate = Colors.White; _left = Fade; }

    void Enter()
    {
        var c = _g.City; _on = true; if (_for != c) { _for = c; c.Hf.Changed += OnLand; _roads = new MapRoads(); AddChild(_roads); _roads.Init(c); _blds = new MapBuildings(); AddChild(_blds); _blds.Init(c); } var land = _landOld ? Land(c) : null; _landOld = false;
        foreach (var n in _g.GetNode("World").GetChildren()) if (n is Node3D { Visible: true } x && (x is WaterView or TreeView or RoadView or YardView or PedRenderer or VehicleRenderer or RailRenderer or FireView || x.IsInGroup(HideGroup))) { _hidden.Add(x); x.Visible = false; if (x is TreeView) x.SetProcess(false); }
        RenderingServer.GlobalShaderParameterSet("map_view", 1f); _g.Rig.Cam.Environment = _env; _g.Blds.Muted = true; _blds.Open(); _roads.Refresh(); _roads.Visible = true; _roads.Highlight(_g.SelE); Overlays(); Follow(); Sharp(); _names.Visible = true; _names.Settle(); if (land != null) Take(land.Result); Ground().SetMap(true, _land); _strip.Visible = true;
    }
    void Leave()
    {
        DropStop(); _on = false; foreach (var x in _hidden) if (IsInstanceValid(x)) { x.Visible = true; if (x is TreeView) x.SetProcess(true); } _hidden.Clear(); RenderingServer.GlobalShaderParameterSet("map_view", 0f); _g.Rig.Cam.Environment = null; Ground().SetMap(false); _g.Blds.Muted = false; _blds.Clear(); _roads.Visible = false; _names.Visible = false; _strip.Visible = false; _g.Sky.Sun.ShadowEnabled = true; GraphicsSettings.Apply(Gfx.Preset, GetViewport(), _g.Sky);
    }
    TerrainView Ground() => _g.GetNode("World").GetChildren().OfType<TerrainView>().First();
    void OnLand(Rect2I r) => _landOld = true;

    // ------------------------------------------------------------ every frame

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame MapMode");
        if (_left > 0) { _left -= Math.Min((float)delta, 1 / 30f); float t = Math.Clamp(_left / Fade, 0, 1); _veil.Modulate = new Color(1, 1, 1, t * t * (3 - 2 * t)); if (_left <= 0) { _veil.Visible = false; _veil.Texture = null; } }
        if (!_on || _g.City == null || _g.Busy) return; if (_jams != Jams || _parks != (_g.View == DataView.Parking)) Overlays(); _low = Mathf.MoveToward(_low, _jams || _transit ? 0.22f : 1, (float)delta * 3); Follow(); Sharp(); _blds.Step(delta, _g.Blds.Lit);
        if (_jams && (_tick -= delta) <= 0) { _tick = 1; if (_parks) _roads.PushParking(); else _roads.PushTraffic(); }
        if ((_check -= delta) <= 0) { _check = 0.4; _roads.Refresh(); if (_stop != null) ShowStop(); } PutCard();
        if (_landOld && _making == null) { _landOld = false; _making = Land(_g.City); } else if (_making is { IsCompleted: true } m) { _making = null; Take(m.Result); }
    }

    // ------------------------------------------------------------ a stop on the transit map

    Vector2? _stop; PanelContainer _card; VBoxContainer _rows; Vector3 _pin; string _said = "";
    /// <summary>What the card of the chosen stop says, for tests.</summary>
    internal string Said => _said;
    /// <summary>The stops that share one symbol on the map: all within 30 m that a line really serves.</summary>
    List<Stop> Halt(Vector2 p) => _g.City.Stops.Where(s => s.Line >= 0 && s.Line < _g.City.Lines.Count && s.P.DistanceSquaredTo(p) < 30 * 30).ToList();
    /// <summary>A station has its symbol where its building stands, and a subway platform lies twelve metres below: whoever clicks the symbol means the station.</summary>
    static Vector3? Sign(Stop s) => s.B is { } b ? new Vector3(b.Center.X, b.Y + 0.5f, b.Center.Y) : null;
    static Vector3 Where(Stop s) => new(s.P.X, s.Track.HeightAt(s.S) + 0.5f, s.P.Y);

    /// <summary>A click on the transit map: a stop near the pointer is chosen, its riders are shown and its lines get thicker. False when there is none.</summary>
    public bool PickStop(Vector2 at)
    {
        if (!_on || !_transit || _g.City == null) return false; var cam = _g.Rig.Cam; Stop best = null; float near = 18;
        foreach (var s in _g.City.Stops) { if (s.Line < 0 || s.Line >= _g.City.Lines.Count) continue; var w = Where(s); if (cam.IsPositionBehind(w)) continue; float d = cam.UnprojectPosition(w).DistanceTo(at); if (Sign(s) is { } sign && !cam.IsPositionBehind(sign)) d = Math.Min(d, cam.UnprojectPosition(sign).DistanceTo(at)); if (d < near) { near = d; best = s; } }
        if (best == null) { DropStop(); return false; } _stop = best.P; _pin = Sign(best) ?? Where(best); ShowStop(); PutCard(); return true;
    }
    void DropStop() { _stop = null; _said = ""; if (_card != null) _card.Visible = false; _roads?.Thick(new()); }

    void ShowStop()
    {
        var all = Halt(_stop.Value); if (all.Count == 0) { DropStop(); return; } var lines = all.Select(s => s.Line).ToHashSet(); _roads.Thick(lines);
        if (_card == null) { _card = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; _rows = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; _card.AddChild(_rows); _g.Hud.AddChild(_card); _g.Hud.MoveChild(_card, 0); }
        float on = all.Sum(s => s.On), off = all.Sum(s => s.Off); string title = all.Select(s => s.B?.Name ?? s.Name).FirstOrDefault(n => !string.IsNullOrEmpty(n)) ?? "Stop"; var text = new List<(string t, Color? dot)> { (title, null), ($"{on + off:N0} riders a day", null), ($"{on:N0} get on, {off:N0} get off", null) };
        foreach (int i in lines.OrderBy(i => i)) { var l = _g.City.Lines[i]; text.Add(($"{l.Name}: {l.Riders:N0} riders a day", RailRenderer.LineColor(l.Paint))); }
        string said = string.Join("\n", text.Select(x => x.t)); if (said != _said || !_card.Visible)
        {
            _said = said; foreach (var x in _rows.GetChildren()) { _rows.RemoveChild(x); x.QueueFree(); }
            for (int i = 0; i < text.Count; i++) { var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; if (text[i].dot is { } c) row.AddChild(new ColorRect { Color = c, CustomMinimumSize = new Vector2(14, 6), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }); var t = new Label { Text = text[i].t, MouseFilter = Control.MouseFilterEnum.Ignore }; t.AddThemeFontSizeOverride("font_size", i < 2 ? 16 : 13); if (i == 2) t.Modulate = new Color(1, 1, 1, 0.75f); row.AddChild(t); _rows.AddChild(row); }
            _card.ResetSize();
        }
        _card.Visible = true;
    }
    /// <summary>The card stays beside its stop while the map moves.</summary>
    void PutCard()
    {
        if (_stop == null || _card is not { Visible: true }) return; var cam = _g.Rig.Cam; bool seen = !cam.IsPositionBehind(_pin); _card.Modulate = new Color(1, 1, 1, seen ? 1 : 0); if (!seen) return; var p = _names.GetGlobalTransformWithCanvas().AffineInverse() * cam.UnprojectPosition(_pin); var room = _names.Size; _card.Position = new Vector2(p.X + 18 + _card.Size.X > room.X ? p.X - 18 - _card.Size.X : p.X + 18, Math.Clamp(p.Y - _card.Size.Y / 2, 8, Math.Max(8, room.Y - _card.Size.Y - 8)));
    }
    /// <summary>Comes before the game's own clicks: a stop hides the street under it.</summary>
    public override void _UnhandledInput(InputEvent ev)
    {
        if (_on && _transit && _g.Tool == null && !_g.Busy && ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb && PickStop(mb.Position)) { Sfx.Play("click"); _g.Select(null, null); GetViewport().SetInputAsHandled(); }
    }

    static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    /// <summary>Buildings stand up while the camera is near and tilted, and lie down as footprints when it looks from far away or straight down. With traffic or transit lines on they stay low, so no street is hidden.</summary>
    void Follow()
    {
        float dist = _g.Rig.Shown, pitch = MathF.Asin(Math.Clamp(_g.Rig.Cam.GlobalBasis.Z.Y, -1, 1)), rise = (1 - Smooth(1.20f, 1.45f, pitch)) * (1 - Smooth(1500, 2700, dist)) * _low; if (rise < 0.01f) rise = 0;
        var s = new Vector4(rise, _names.Size.Y > 0 ? _names.Size.Y : 900, Math.Max(2600, dist * 3.2f), Math.Max(9000, dist * 8)); if (s != _state) { _state = s; RenderingServer.GlobalShaderParameterSet("map_state", s); } _names.Rise = rise; _blds.Rise = rise; _g.Sky.Sun.ShadowEnabled = rise > 0.02f;
    }
    /// <summary>Thin lines and small letters need every pixel, and a map is cheap enough to draw them all.</summary>
    void Sharp() { var v = GetViewport(); if (v.Scaling3DScale < 1) { v.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear; v.Scaling3DScale = 1; } }

    // ------------------------------------------------------------ the land

    static int N => W.Tiles * 512;
    void Take(byte[] px) { using var img = Image.CreateFromData(N, N, false, Image.Format.Rgba8, px); if (_land == null || _land.GetWidth() != N) _land = ImageTexture.CreateFromImage(img); else _land.Update(img); }
    /// <summary>Works out the light on the hills and where the woods are, one texel every 8 m. The lists are copied here, the rest happens on other threads.</summary>
    static Task<byte[]> Land(City c)
    {
        var trees = c.Trees.Chunks.SelectMany(l => l).ToArray(); var lots = c.Buildings.Values.Select(b => b.Box).ToArray(); return Task.Run(() => Land(c.Hf.H, trees, lots));
    }
    static byte[] Land(float[] H, TreeInst[] trees, Rect2[] lots)
    {
        var h = new float[N * N]; var wood = new float[N * N]; var px = new byte[N * N * 4];
        Parallel.For(0, N, z => { for (int x = 0; x < N; x++) h[z * N + x] = Math.Max(H[(2 * z + 1) * W.HN + 2 * x + 1], 0); });
        foreach (var t in trees) { int x = Math.Clamp((int)(t.X / 8), 0, N - 1), z = Math.Clamp((int)(t.Z / 8), 0, N - 1); wood[z * N + x] += t.Kind is 4 or 8 ? 0.10f : t.Height * 0.045f; }
        Blur(h, N, 2); Blur(h, N, 2); Blur(wood, N, 3); Blur(wood, N, 3);
        // Gardens are not woods.
        foreach (var b in lots) for (int z = Math.Max(0, (int)(b.Position.Y / 8) - 1); z <= Math.Min(N - 1, (int)(b.End.Y / 8) + 1); z++) for (int x = Math.Max(0, (int)(b.Position.X / 8) - 1); x <= Math.Min(N - 1, (int)(b.End.X / 8) + 1); x++) wood[z * N + x] = 0;
        Blur(wood, N, 2); var sun = new Vector3(-0.55f, 0.95f, -0.66f).Normalized();
        Parallel.For(0, N, z => { for (int x = 0; x < N; x++) { float gx = (h[z * N + Math.Min(x + 1, N - 1)] - h[z * N + Math.Max(x - 1, 0)]) / 16, gz = (h[Math.Min(z + 1, N - 1) * N + x] - h[Math.Max(z - 1, 0) * N + x]) / 16; float lit = new Vector3(-gx, 1, -gz).Normalized().Dot(sun) / sun.Y - 1; int k = (z * N + x) * 4; px[k] = (byte)(127.5f + 127.5f * Math.Clamp(lit * 1.35f, -1, 1)); px[k + 1] = (byte)(255 * Math.Clamp(wood[z * N + x], 0, 1)); float lo = 1e9f, hi = -1e9f; for (int j = Math.Max(0, 2 * z - 2); j <= Math.Min(W.HN - 1, 2 * z + 4); j += 2) for (int i = Math.Max(0, 2 * x - 2); i <= Math.Min(W.HN - 1, 2 * x + 4); i += 2) { float y = H[j * W.HN + i]; lo = Math.Min(lo, y); hi = Math.Max(hi, y); } px[k + 2] = lo > 1 ? (byte)255 : hi < -1 ? (byte)0 : (byte)128; px[k + 3] = 255; } });
        return px;
    }
    static void Blur(float[] a, int n, int r)
    {
        var b = new float[a.Length]; float k = 1f / (2 * r + 1);
        Parallel.For(0, n, z => { float s = 0; for (int i = -r; i <= r; i++) s += a[z * n + Math.Clamp(i, 0, n - 1)]; for (int x = 0; x < n; x++) { b[z * n + x] = s * k; s += a[z * n + Math.Min(x + r + 1, n - 1)] - a[z * n + Math.Max(x - r, 0)]; } });
        Parallel.For(0, n, x => { float s = 0; for (int i = -r; i <= r; i++) s += b[Math.Clamp(i, 0, n - 1) * n + x]; for (int z = 0; z < n; z++) { a[z * n + x] = s * k; s += b[Math.Min(z + r + 1, n - 1) * n + x] - b[Math.Max(z - r, 0) * n + x]; } });
    }

    /// <summary>What the map tints a building as: 0 homes, 1 shops, 2 offices, 3 industry, 4 civic, 5 school, 6 health, 7 park, 8 parking, 9 transit, 10 utilities, 11 farm. The colours stand in map_bld.gdshader.</summary>
    public static int UseOf(Look l) => Special.Of(l) is { } odd ? odd.Homes > 0 ? 0 : odd.Dev >= Dev.CO2 ? 2 : 1 : l switch
    {
        Look.ShopSmall or Look.Diner or Look.StripMall or Look.MixedUse or Look.MixedTall or Look.Hotel or (>= Look.GasStation and <= Look.SelfStorage) => 1, Look.MedicalPlaza or Look.Clinic or Look.Hospital or Look.HealthCenter => 6, Look.OfficeLow or Look.OfficeMid or Look.OfficeTower or Look.OfficeSmall or Look.OfficePark or Look.TechCampus or Look.OfficeBlock or Look.OfficeHigh => 2,
        Look.Farm => 11, Look.Workshop or Look.Factory or Look.Warehouse or Look.Refinery or Look.LightFactory or Look.FlexIndustrial or Look.Distribution or Look.OfficeWarehouse => 3, (>= Look.CoalPlant and <= Look.Incinerator) => 10, Look.ElementarySchool or Look.HighSchool or Look.College or Look.CitySchool or Look.CityHighSchool or Look.CityCollege => 5,
        (>= Look.SmallPark and <= Look.SportsField) or (>= Look.DogPark and <= Look.NatureReserve) => 7, Look.PolicePost or Look.PoliceHQ or Look.FireHouse or Look.BranchLibrary or Look.PoliceStation or Look.FireStation or Look.Library or Look.CityHall or Look.Museum or Look.Stadium => 4, (>= Look.ParkingSmall and <= Look.ParkingGarage) => 8, Look.BusDepot or Look.TrainStation or Look.TrainTransfer or Look.SubwayStation or Look.TramDepot => 9, _ => 0
    };

    // ------------------------------------------------------------ switches and pictures

    void Panel()
    {
        _strip = new PanelContainer { Visible = false }; _g.Hud.AddChild(_strip); _strip.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 14); _strip.GrowVertical = Control.GrowDirection.Begin; var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 6); _strip.AddChild(row);
        Button B(string icon, string text, string tip, bool toggle, Action a) { var b = new Button { Text = text == "" ? "" : "      " + text, TooltipText = tip, ToggleMode = toggle, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(36, 36) }; b.AddChild(new Icon(icon, 18) { AnchorTop = 0.5f, AnchorBottom = 0.5f, OffsetTop = -9, OffsetBottom = 9, OffsetLeft = 9, OffsetRight = 27 }); b.Pressed += () => { Sfx.Play("click"); a(); }; row.AddChild(b); return b; }
        _bTraffic = B("road", "Traffic", "How busy the streets are right now", true, () => Traffic = !Traffic); _bTransit = B("train", "Transit", "Lines and stops in their colors. Click a stop to see its riders", true, () => Transit = !Transit); B("ruler", "Measure", "Measure a distance: click from point to point", false, () => _g.Hud.Measure());
        B("save", "", "Save map as picture, at twice the size of the screen", false, async () => { string p = await SavePicture(); _g.Hud.Toast(p != null ? "Map saved as a picture" : "The picture could not be saved", p != null ? 0 : 3); }); B("close", "", "Back to the living city (M)", false, () => On = false);
    }

    /// <summary>Draws the current view once more at twice the size, names included, and writes it beside the screenshots. Returns the path, or null.</summary>
    public async Task<string> SavePicture()
    {
        if (!_on) return null; var main = GetViewport(); var size = GetWindow().Size; var cam = _g.Rig.Cam; float k = Math.Min(2, 8192f / Math.Max(size.X, size.Y));
        var vp = new SubViewport { Size = new Vector2I((int)(size.X * k), (int)(size.Y * k)), Size2DOverride = (Vector2I)main.GetVisibleRect().Size, Size2DOverrideStretch = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa, MeshLodThreshold = main.MeshLodThreshold, World3D = main.World3D ?? main.FindWorld3D() };
        AddChild(vp); var eye = new Camera3D { Fov = cam.Fov, Near = cam.Near, Far = cam.Far, Environment = _env }; vp.AddChild(eye); eye.GlobalTransform = cam.GlobalTransform; eye.MakeCurrent(); vp.AddChild(_names.Copy());
        for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var img = vp.GetTexture().GetImage(); vp.QueueFree();
        string dir = ProjectSettings.GlobalizePath("user://screenshots"), path = System.IO.Path.Combine(dir, $"{_g.City.Name} map {DateTime.Now:yyyy-MM-dd HHmmss}.png"); var ok = await Task.Run(() => { System.IO.Directory.CreateDirectory(dir); img.Convert(Image.Format.Rgb8); return img.SavePng(path); }); img.Dispose(); return ok == Error.Ok ? path : null;
    }
}