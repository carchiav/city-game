using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>How to play: topics at the left, short steps at the right, with buttons that open what a step is about. The first two pages look at the city that is open and say what is done and what it lacks.</summary>
public partial class Hud
{
    static readonly (string id, string name, string icon)[] Topics = { ("start", "Your first town", "star"), ("now", "What my city needs now", "hood"), ("zones", "Zones and demand", "homes"), ("roads", "Drawing roads", "road"), ("traffic", "Fixing traffic", "signal"), ("transit", "Buses and trains", "bus"), ("services", "Services, and when", "shield"), ("money", "Money", "money"), ("tall", "Tall buildings", "tower"), ("friends", "Playing with friends", "people"), ("keys", "Keys and camera", "gear"), ("sources", "Where San Diego is from", "news") };
    VBoxContainer _helpBox; ScrollContainer _helpScroll; string _helpAt = ""; Action _helpLive; readonly Dictionary<string, Button> _helpTabs = new();
    const float HelpWide = 760;

    void OpenHelp() => OpenHelp(null);
    /// <summary>Opens at a topic: the one asked for, else the first town while it is small, else what the city needs.</summary>
    public void OpenHelp(string topic)
    {
        var v = Window("How to play", 1060); var h = Row(); h.AddThemeConstantOverride("separation", 22); v.AddChild(h); var side = new VBoxContainer { CustomMinimumSize = new Vector2(232, 0) }; h.AddChild(side); _helpTabs.Clear();
        foreach (var (id, name, icon) in Topics) { if (id == "now" && !_g.Playing) continue; string k = id; var b = B(name, () => HelpPage(k), icon, null, true); b.CustomMinimumSize = new Vector2(232, 38); side.AddChild(b); _helpTabs[id] = b; }
        _helpScroll = new ScrollContainer { CustomMinimumSize = new Vector2(HelpWide + 20, 560), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; h.AddChild(_helpScroll); _helpBox = new VBoxContainer { CustomMinimumSize = new Vector2(HelpWide, 0) }; _helpBox.AddThemeConstantOverride("separation", 10); _helpScroll.AddChild(_helpBox);
        if (_g.Playing) { var box = _helpBox; _live.Add(() => { if (IsInstanceValid(box) && box == _helpBox) _helpLive?.Invoke(); }); } HelpPage(topic ?? (_g.Playing && C.Population >= 1000 ? "now" : "start"));
    }

    /// <summary>One step: picture, heading, a few sentences, and buttons that lead there. With a test in front of it, a tick shows by itself once it is done.</summary>
    void Step(string icon, string head, string text, Func<bool> done, params (string name, Action act)[] ways)
    {
        var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Theme_.Box(Theme_.Raised, 8, 14, 10)); _helpBox.AddChild(p); var r = Row(); r.AddThemeConstantOverride("separation", 14); p.AddChild(r); r.AddChild(new Icon(icon, 28) { SizeFlagsVertical = SizeFlags.ShrinkCenter }); var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 4); r.AddChild(v);
        var tick = L("", 13, Theme_.Good, true); v.AddChild(Row(L(head, 16, null, true), Stretch(), tick)); var l = L(Units.Fill(text), 14, Theme_.Dim, false, true); l.CustomMinimumSize = new Vector2(HelpWide - 90, 0); v.AddChild(l);
        if (_g.Playing && ways.Length > 0) { var w = Row(); w.AddThemeConstantOverride("separation", 6); v.AddChild(w); foreach (var (name, act) in ways) { var a = act; w.AddChild(Go(B(name, () => { CloseWindow(); a(); }))); } }
        if (_g.Playing && done != null) _helpLive += () => tick.Text = done() ? "Done" : "";
    }
    /// <summary>A button on a card, in a color that shows that it is one.</summary>
    static Button Go(Button b) { b.AddThemeColorOverride("font_color", Theme_.Accent); b.AddThemeColorOverride("font_hover_color", Theme_.Accent.Lightened(0.3f)); foreach (string s in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(s, Theme_.Box(new Color(Theme_.Accent, s == "normal" ? 0.14f : 0.26f), 6, 10, 5)); return b; }
    void Step(string icon, string head, string text, params (string name, Action act)[] ways) => Step(icon, head, text, null, ways);
    (string, Action) Tray(string g) => ("Open " + g, () => { if (_open != g) OpenGroup(g); });
    (string, Action) RoadsAt(string tab) => ("Open " + tab, () => { if (_open != "Roads") OpenGroup("Roads"); RoadTab(tab); });
    (string, Action) MapOf(string name, DataView d) => (name, () => _g.SetView(d));
    void Intro(string t) { var l = L(Units.Fill(t), 15, null, false, true); l.CustomMinimumSize = new Vector2(HelpWide, 0); _helpBox.AddChild(l); }

    void HelpPage(string id)
    {
        _helpAt = id; _helpLive = null; foreach (var (k, b) in _helpTabs) b.SetPressedNoSignal(k == id); Wipe(_helpBox); _helpScroll.ScrollVertical = 0;
        switch (id)
        {
            case "start":
                Intro("Do these in order and you have a town that grows. Pause with Space while you build: it costs nothing.");
                Step("road", "1. Bring a road in from the edge", "Everybody and everything comes over that road: new people, goods, customers. Start at the edge of the map, or at a highway that is there already, and click your way to flat land. Then add two or three side streets, about [80m] apart.", () => C.Exits > 0, RoadsAt("Streets"));
                Step("power", "2. Power", "One wind turbine is enough to begin with. It has to stand beside a road: power runs along the streets.", () => C.PowerMade > 0, Tray("Utilities"));
                Step("water", "3. Water", "A water tower beside the same streets. Without water nothing bigger than a house is built.", () => C.WaterMade > 0, Tray("Utilities"));
                Step("homes", "4. Homes", "Paint low density homes along two or three streets, not more. Then press 1 to let time run. People build and move in by themselves within a few weeks.", () => C.Population > 0, Tray("Zones"));
                Step("shops", "5. Somewhere to work", "Zone a few shops on the busiest street, and some industry at the other end of town, where its trucks and smoke bother nobody. Without jobs the first people leave again.", () => C.Jobs >= 50, Tray("Zones"));
                Step("people", "6. Reach 250 people", "That is the first goal. Zone a little more whenever the bars at the bottom left stand high, and leave the services for later: every one of them costs money each month.", () => C.Population >= 250, ("Open the money window", OpenBudget));
                Step("eye", "Nothing is built on a spot?", "Close the tray and click the empty plot. The panel says what is in the way and what to do about it."); break;
            case "now": NowPage(); break;
            case "zones":
                Intro("You choose what may be built where. People and companies decide whether they come.");
                Step("chart", "The bars at the bottom left", "They show what the city wants: homes for three incomes, shops and offices, and industry. A bar that points up wants more, one that points down has too many. Rest the pointer on a bar to read how many.");
                Step("homes", "Homes", "Low density is houses, middle density is row houses and small apartments, high density is towers. Start low. Houses along quiet streets draw people with more money.", Tray("Zones"));
                Step("shops", "Shops and offices", "Shops need people passing by, so put them on busy streets and near homes. Offices need people with schooling and grow later.", Tray("Zones"));
                Step("factory", "Industry", "Gives the first jobs and pays taxes. Keep it away from homes and close to the highway: its trucks should not drive through the neighborhoods.", Tray("Zones"), MapOf("Air pollution map", DataView.Air));
                Step("up", "Better buildings", "A building goes from level 1 to 5 when land, services and work around it are good. Parks, schools, short trips and quiet streets lift it. Smoke, noise and crime hold it back.", MapOf("Land value map", DataView.Land));
                Step("gear", "One kind of building only", "Exact type, at the right end of the zone tray, lets you pick the one building type that may come on the plots you paint, for example only cottage courts. Most places do better without it: builders know what suits the land.", Tray("Zones"));
                Step("star", "Unique buildings", $"{Special.Unique.Count(d => !d.Many)} buildings there is only one of, from a donut bakery to a twisting tower, landmarks of San Diego among them. You pay for them and choose the spot; people like to live near them. Campus halls can be built as often as you like. Odd little houses also turn up by themselves now and then.", Tray("Unique"));
                Step("brush", "While painting", "Hold Shift to take a zone away again. Taking the zone away does not tear down what stands there."); break;
            case "roads":
                Intro("Click to start, click to build, and keep clicking to go on. Right-click stops.");
                Step("straight", "Shapes", "Straight, curved or freehand: the choice is in the tray. Point at another road and yours joins it, with a junction where they cross. Ctrl+Z takes the last piece back.", RoadsAt("Streets"));
                Step("up", "Bridges and cuts", "PgUp lifts the road, PgDn lowers it. Point at a road below or above and yours climbs to meet it, or goes over it.");
                Step("avenue", "Which road where", "Small streets for homes. A wider road every few blocks to collect their traffic. Highways only between parts of the city. A junction on a wide road slows it down, so let few small streets end there.");
                Step("ramp", "Highways", "Join them with ramps, not with junctions. A ramp that comes off a highway peels away by itself and gets its merge lane.", RoadsAt("Highways"));
                Step("upgrade", "Changing a road", "Draw a wider kind over it, or add lanes, bus lanes, trees and parking under Extras.", RoadsAt("Extras"));
                Step("merge", "One lane from ramp to ramp", "Where cars squeeze over between two ramps, Lane to next ramp makes the merge lane run all the way to the next exit. Click the highway between the two ramps.", RoadsAt("Extras"));
                Step("rushlane", "A lane for the rush hour", "A rush-hour lane is driven on from 7 to 10 in the morning and 3 to 7 in the evening. The rest of the day and at night it is parking. Good on busy streets with homes, where cars stand overnight. Less so between shops and offices: there the places are gone just when people come to work.", RoadsAt("Extras"));
                Step("tree", "Trees", "The tree brush under Parks plants as you move the mouse and keeps clear of buildings, roads and water by itself. Shift takes trees out.", Tray("Parks"));
                Step("layout", "Ready-made pieces", "Interchanges, circles and whole blocks to stamp down. You can also copy a piece of your own city.", RoadsAt("Layouts")); break;
            case "traffic":
                Intro("Jams start at junctions, not on the road between them. Find the junction that is full, and help that one.");
                Step("eye", "1. Find it", "The traffic map writes a number at each junction. 1.00 is full. Above that a queue grows, and once it reaches the junction before, that one jams too.", MapOf("Traffic map", DataView.Traffic));
                Step("turn", "2. Give turns their own lane", "Cars that wait to turn left block everybody behind them. A turn lane is the cheapest help there is.", RoadsAt("Junctions"));
                Step("signal", "3. Lights or a roundabout", "Where two busy roads meet, lights do better than signs. A roundabout is good where the streets are about equally busy.", RoadsAt("Junctions"));
                Step("road", "4. A second way", "One bridge or one road to the industry carries everything. A second one helps more than two more lanes.", MapOf("Where people travel", DataView.Flows));
                Step("bus", "5. Fewer cars", "Shops and jobs near homes make trips short enough to walk. Where many live close together, buses and trains take over.", Tray("Transit"));
                Step("parking", "6. Parking", "Drivers who find no place circle, and fill the street doing it. Lots and garages end that. The parking map shows where places are free at this hour.", RoadsAt("Parking"), MapOf("Parking map", DataView.Parking)); break;
            case "transit":
                Intro("No line starts by itself. You place the stops and say which way a line goes. Below about 4,000 people cars are enough.");
                Step("bus", "Buses", "Place a bus depot first. Then draw a line stop by stop: along homes, past shops and jobs, and back. Ten minutes between buses is a good start.", Tray("Transit"));
                Step("tram1", "Streetcars and subway", "For streets where the buses are packed. Lay the track, place the stations, then draw the line. A subway costs the most, carries the most and is never stuck in traffic.", Tray("Transit"));
                Step("walk", "How far people walk", "About 5 minutes to a bus, 7 to a streetcar, 12 to the subway and 19 to a train. The blue circles show who can reach a stop.", MapOf("Transit map", DataView.Transit));
                Step("people", "Full or empty", "When a line is packed, people are left behind and drive if they can: let more vehicles run. When it is empty, it does not go where people want to go.", ("All lines", OpenLines), MapOf("Where people travel", DataView.Flows)); break;
            case "services":
                Intro("Build a service when people start to miss it, not before. Each has to be paid for every month. This is about when:");
                foreach (var (icon, name, when) in new[] { ("power", "Power, water", "From the first day. Watch both as the city grows"), ("fire", "Fire station", "From about 400 people. Fires grow within minutes and jump to the next house"), ("tree", "Parks", "From about 600. Small ones are cheap and lift the blocks around them"), ("school", "Elementary school", "As soon as there are children. It shows years later, in who finds work"), ("heart", "Clinic", "From about 900. A hospital serves a much larger area"), ("shield", "Police", "When the crime map turns red somewhere. In a dense center one headquarters does the work of many small stations"), ("trash", "Garbage", "The county takes the first loads. After that a landfill, away from homes"), ("school", "High school", "From about 2,500. Offices and better jobs need it"), ("bus", "Transit", "From about 4,000, where homes and jobs stand close together") })
                { var n = L(name, 15, null, true); n.CustomMinimumSize = new Vector2(180, 0); var w = L(when, 14, Theme_.Dim, false, true); w.CustomMinimumSize = new Vector2(HelpWide - 260, 0); var r = Row(new Icon(icon, 22) { SizeFlagsVertical = SizeFlags.ShrinkCenter }, n, w); r.AddThemeConstantOverride("separation", 12); _helpBox.AddChild(r); }
                Step("road", "They drive too", "A fire engine that stands in a jam comes too late. Put stations on a road with room, near the middle of what they serve.", Tray("Services"), MapOf("Fire cover", DataView.Fire), MapOf("Crime map", DataView.Crime)); break;
            case "money":
                Intro("The city starts with borrowed money. It is meant to last until taxes carry the city, so spend it slowly.");
                Step("money", "The number at the top left", "What is there now, and below it what comes or goes in a month. A little below zero is normal for the first town.", ("Open the money window", OpenBudget));
                Step("news", "Why it changed", "The top of the money window says it in words: what grew, what costs the most, and how long the reserves last.", ("Open the money window", OpenBudget));
                Step("star", "Goals and grants", "Each chapter asks something of the city and pays for it. Now and then a letter offers a side goal as well: a third of the grant at once, the rest when it is done. You can say no. The Goals window says what is missing, how to get there and how long you have.", ("Open the goals", OpenGoals));
                Step("chart", "Fees come once", "Builders pay for each new home and for the street in front of it. That pays for the first schools. The teachers and repairs have to be paid for every year after, so do not count on fees.");
                Step("road", "Do not save on roads", "Below 100% streets wear out faster than they are mended, and the bill later is bigger.");
                Step("down", "In the red", "Below zero for too long and the state takes over: 6 months on Normal, 14 on Relaxed, 4 on Hard. Close what nobody needs, raise a tax a little, or borrow while the city is still sound."); break;
            case "tall":
                Intro("High-rises need three things: a city center, a zone for them, and a city that wants them.");
                Step("center", "City center", "Under Zones, City center. Towers grow only inside its circle. A main downtown goes all the way up, a satellite hub about half as high, a suburban center about a third. For a custom center you draw the shape by hand and choose its height and curve.", Tray("Zones"));
                Step("tower", "High density inside it", "Zone high density homes and offices in the circle. In the dashed ring around it there are no towers, but apartments grow taller.", Tray("Zones"));
                Step("train", "A way to get there", "Without transit and parking nobody builds above a few floors. Click the name of a neighborhood to read what holds it down there.", MapOf("Neighborhoods", DataView.Hoods));
                Step("move", "Changing it", "Drag a center to resize it, Ctrl and drag for its ring. Towers left outside stay but do not grow."); break;
            case "friends":
                Intro("Several players build in one city at the same time: up to three at home, and as many as the server allows over the server. It is saved on the computer of whoever opens it. Everybody needs the same version of the game.");
                Step("home", "In the same home", "One opens the city with Menu, Play together, Only at home. It then shows up for the others under Join a city on the title screen.", ("Play together", OpenParty));
                Step("people", "Friends elsewhere, with the server's password", "Choose Friends with a code and send them the code, like ABC-DEF. Or Everybody on the server: then your city is in the list under Join a city. You let each of them in.", ("Play together", OpenParty));
                Step("pin", "Friends elsewhere, without the password", "Your computer is the host, and you open one port on your router. You do that only once."); _helpBox.AddChild(B("Show me how", OpenHosting, "pin"));
                Step("money", "One city, one budget", "Everybody spends the same money, and the clock is the same for all. Ctrl+Z only takes back your own work. Enter writes to the others, and a click on a name at the top takes you there. The eye beside it shows you what they see until you move the view."); break;
            case "sources":
                Intro("The real San Diego, as a map and as a finished city, is made from public data. It is simplified for the game, and nobody answers for it being right.");
                Step("road", "Roads, paths, transit and buildings", "\u00a9 OpenStreetMap contributors, openstreetmap.org/copyright. The shoreline, lawns and beaches come from there too. The data is free to use under the Open Database License.");
                Step("homes", "Land use", "Derived from data of SANDAG, the regional planning agency, and changed for the game. Their data uses parcels from SanGIS, www.sangis.org. This is not a product of SANDAG or SanGIS.");
                Step("eye", "Hills and canyons", "Heights from the U.S. Geological Survey, 3D Elevation Program.");
                Step("people", "People from outside the map", "How many come in and go out to work is an estimate, based on figures of the U.S. Census Bureau, SANDAG and Caltrans."); break;
            case "keys":
                var g = new GridContainer { Columns = 4 }; g.AddThemeConstantOverride("h_separation", 18); g.AddThemeConstantOverride("v_separation", 7); _helpBox.AddChild(g);
                foreach (var (k, what) in new[] { ("W A S D", "Move, faster with Shift"), ("R", "Roads"), ("Wheel", "Zoom"), ("T", "Transit"), ("Right drag, Q E", "Turn"), ("Z", "Zones"), ("Middle drag", "Move"), ("U", "Power, water, garbage"), ("Space", "Pause"), ("C", "Services"), ("1 2 3 4", "Speed"), ("P", "Parks"), ("Ctrl+Z", "Undo"), ("K", "Buy land"), ("PgUp PgDn", "Raise or lower a road"), ("L", "Layouts"), ("[ ]", "Turn what you place"), ("O", "Unique buildings"), ("Esc", "Stop, close, menu"), ("G", "Put up buildings"), ("F5, Ctrl+S", "Save"), ("V", "Move a building"), ("F12", "Take a picture"), ("B", "Demolish"), ("H", "Hide the interface"), ("M", "City as a map"), ("` (beside 1)", "Hide the bubbles"), ("N", "Underground"), ("Enter", "Write to the others"), ("F", "Follow who you clicked") })
                { var a = L(k, 14, Theme_.Accent, true); a.CustomMinimumSize = new Vector2(125, 0); g.AddChild(a); var b = L(what, 14); b.CustomMinimumSize = new Vector2(215, 0); g.AddChild(b); }
                Step("eye", "Click anything", "A person, a car, a building, a street, a junction, the name of a neighborhood: a panel says what it is and how it is doing. Rest the pointer on a number there to read what it means."); break;
        }
        _helpLive?.Invoke();
    }

    // ------------------------------------------------------------ what the open city lacks

    /// <summary>What holds the city back at this moment, the worst first, from the same numbers the city runs on.</summary>
    public List<(string icon, string head, string text, bool bad, (string name, Action act)[] ways)> Lacks()
    {
        var l = new List<(string, string, string, bool, (string, Action)[])>(); void Add(string icon, string head, string text, bool bad, params (string, Action)[] ways) => l.Add((icon, head, text, bad, ways));
        if (C.Exits == 0) Add("road", "No road leads out of the city", "Nobody can move in and nothing can be delivered. Draw one to the edge of the map.", true, RoadsAt("Streets"));
        if (C.PowerUsed > C.PowerMade) Add("power", "Too little power", $"The city needs {C.PowerUsed * City.MW:0.0} MW and has {C.PowerMade * City.MW:0.0}. Build another plant beside a road.", true, Tray("Utilities"));
        if (C.WaterUsed > C.WaterMade) Add("water", "Too little water", $"{Units.Water(C.WaterUsed, C.WaterMade)}. Build another tower or pump.", true, Tray("Utilities"));
        if (!C.Free && C.Money < 0) Add("money", "The city is out of money", "If it stays that way the state takes over. The money window says what costs the most.", true, ("Open the money window", OpenBudget));
        else if (!C.Free && C.Net_ < 0 && C.Expense.Count > 0 && C.Money / -C.Net_ < 24) Add("money", "The money is running out", $"{Cash(-C.Net_)} more goes out each month than comes in. That lasts about {Math.Max(1, C.Money / -C.Net_):0} more months.", C.Money / -C.Net_ < 8, ("Open the money window", OpenBudget));
        if (C.GarbageLoad > 0.05f) Add("trash", "Garbage is left in the streets", "Build another landfill, away from homes.", C.GarbageLoad > 0.3f, Tray("Utilities"));
        if (C.Population > 200 && C.Unemployment > 0.12f) Add("office", "Too few jobs", $"{C.Unemployment * 100:0}% of the workers have none. Zone shops, offices or industry, close to where they live.", C.Unemployment > 0.2f, Tray("Zones"), MapOf("Where they live", DataView.Jobs));
        // the worst neighborhood for each kind of trouble, not the same trouble five times
        foreach (var (h, k) in C.Hoods.Where(h => h.People + h.Jobs >= 20).SelectMany(h => C.NeedsShown(h).Select(k => (h, k))).Where(x => x.k is not (NeedKind.Power or NeedKind.Water or NeedKind.Garbage) || l.Count == 0).GroupBy(x => x.k).Select(x => x.OrderByDescending(y => C.NeedOf(y.h, y.k) * MathF.Sqrt(y.h.People + y.h.Jobs)).First()).OrderByDescending(x => C.NeedOf(x.h, x.k) * MathF.Sqrt(x.h.People + x.h.Jobs)).Take(5))
        { var (hood, kind) = (h, k); var (what, _, help) = C.NeedText(h, k); Add(City.NeedIcon[(int)k], $"{City.NeedName[(int)k]} in {h.Name}", $"{what} What helps: {help}", C.NeedOf(h, k) > 0.7f, ("Show me", () => _g.SelectHood(hood, kind, true))); }
        int best = -1; for (int i = 0; i < C.Demand.Length; i++) if (C.Demand[i] > 20 && (best < 0 || C.Demand[i] > C.Demand[best])) best = i; if (best >= 0) Add("up", $"There is room to grow: {Lots.DevName[best].ToLower()}", C.Capped[best] ? "Many would come, but the city is too plain or too hard to reach for them. More parks, landmarks or road links lift that." : $"The city wants {C.Demand[best]:N0} more. Zone some if there are no empty plots for it left.", false, Tray("Zones"));
        return l;
    }
    void NowPage()
    {
        Intro("The worst comes first. This follows your city while the page is open."); var frame = new VBoxContainer(); frame.AddThemeConstantOverride("separation", 10); _helpBox.AddChild(frame); string shown = null; ulong next = 0;
        _helpLive = () =>
        {
            if (Time.GetTicksMsec() < next) return; next = Time.GetTicksMsec() + 2000; var l = Lacks(); string now = string.Join("|", l.Select(x => x.head + x.text)); if (now == shown) return; shown = now; Wipe(frame); var box = _helpBox; _helpBox = frame; try { foreach (var (icon, head, text, bad, ways) in l) Step(icon, head, text, null, ways); if (l.Count == 0) Step("star", "Nothing is missing", "The city runs well. Zone more when the bars at the bottom left stand high."); } finally { _helpBox = box; }
        };
    }
}
