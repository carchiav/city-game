using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Explanations that show beside whatever the mouse is on, never over it: above the tray for its cards, left of the panel for its numbers.</summary>
public partial class Hud
{
    /// <summary>Where the explanation is on the screen now, or nothing.</summary>
    public Rect2 TipRect => _tip.Visible ? _tip.GetGlobalRect() : default;
    static Hud _me; PanelContainer _tip; Label _tipHead, _tipText; Control _tipFor; Func<string> _tipWhat;

    void BuildTip()
    {
        _me = this; _tip = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore, ZIndex = 20 }; AddChild(_tip); var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", 2); _tip.AddChild(v); _tipHead = L("", 14, Theme_.Accent, true); _tipText = L("", 14, null, false, true); v.AddChild(_tipHead); v.AddChild(_tipText);
    }
    /// <summary>Shows a short text next to the panel this control is in, for as long as the mouse is on it.</summary>
    static T Explain<T>(T c, string title, Func<string> what) where T : Control
    {
        c.MouseEntered += () => { if (_me == null || !IsInstanceValid(_me)) return; _me._tipFor = c; _me._tipHead.Text = title; _me._tipWhat = what; _me.PlaceTip(); }; c.MouseExited += () => { if (_me != null && IsInstanceValid(_me) && _me._tipFor == c) { _me._tipFor = null; _me.PlaceTip(); } }; return c;
    }
    /// <summary>Gives a row its explanation, if there is one for this name.</summary>
    static HBoxContainer Told(HBoxContainer row, string key, Func<string> now = null)
    {
        if (!Meaning.TryGetValue(key, out var m)) return row; row.MouseFilter = MouseFilterEnum.Stop; return Explain(row, key, () => now == null ? Units.Fill(m) : Units.Fill(m) + "\n" + now());
    }
    void PlaceTip()
    {
        bool on = _tipFor != null && IsInstanceValid(_tipFor) && _tipFor.IsVisibleInTree(); _tip.Visible = on; if (_hint != null) _hint.Modulate = new Color(1, 1, 1, on && _tray.IsAncestorOf(_tipFor) ? 0 : 1); if (!on) { _tipFor = null; return; }
        _tipText.Text = _tipWhat(); Control panel = _tray.IsAncestorOf(_tipFor) ? _tray : _info.IsAncestorOf(_tipFor) ? _info : _window != null && IsInstanceValid(_window) && _window.IsAncestorOf(_tipFor) ? _window : null; var at = _tipFor.GetGlobalRect(); var r = panel?.GetGlobalRect() ?? at; float w = panel == _tray ? 520 : 300; float left = r.Position.X - 12, right = Size.X - r.End.X - 12; if (panel == _window) { w = Math.Min(300, Math.Max(left, right) - 6); if (w < 170) { _tip.Visible = false; return; } }
        _tipText.CustomMinimumSize = new Vector2(w - 24, 0); _tip.ResetSize(); var s = _tip.GetCombinedMinimumSize(); s.X = Math.Max(s.X, w); _tip.Size = s; Vector2 q = panel == _tray ? new Vector2(at.GetCenter().X - s.X / 2, r.Position.Y - s.Y - 8) : panel == _info || panel == null || panel == _window && left > right ? new Vector2(r.Position.X - s.X - 8, at.Position.Y - 6) : new Vector2(r.End.X + 8, at.Position.Y - 6);
        _tip.Position = new Vector2(Math.Clamp(q.X, 8, Math.Max(8, Size.X - s.X - 8)), Math.Clamp(q.Y, 8, Math.Max(8, Size.Y - s.Y - 8)));
    }

    /// <summary>What every number in the panels means and what moves it.</summary>
    static readonly Dictionary<string, string> Meaning = new()
    {
        ["Zoned for"] = "The zone of the land under this building. It decides what may be built here. If you zone it for something else, this building stays until it is demolished or replaced, and only the new kind comes after it.", ["Residents"] = "People living here now, out of how many fit. A building fills up when its spot is wanted and there is work within reach, and empties when that changes.",
        ["Homes"] = "How many households the lot has room for, and how densely that fills the land.",
        ["Income"] = "What the people here earn. Higher incomes pay more tax, own more cars and expect better land, cleaner air and good schools.",
        ["Trip to work"] = "Average minutes from door to work, one way, however people here travel. Up to about 14 minutes nobody minds, in a big city a few more. At 45 it is one of the main reasons to leave. In a big city, fewer families move in once the average passes 24 minutes.",
        ["Rent, two bedrooms"] = "What a two-bedroom home here costs a month. It follows the land value, who the building is meant for and prices in general.",
        ["Would sell for"] = "The market price of this home, from its kind, the land, its level and the schools nearby. Property tax follows it.",
        ["Each would sell for"] = "The market price of one home here, from its kind, the land, its level and the schools nearby. Property tax follows it.",
        ["Education"] = "0 to 100. Children gain it at schools that are near enough and have free places; libraries help adults. It decides which jobs people can take, and it moves slowly, over years.",
        ["Out of work on this street"] = "People here who want a job and can't get one, because too few are within reach or they ask for more schooling than people have.",
        ["Children in school"] = "How many of the children here have a place. It takes a school in reach that isn't full.",
        ["Children under school age"] = "Children who are too young for school.",
        ["Jobs"] = "People working here now, out of how many could. Jobs stay empty when too few people with the right schooling can get here.",
        ["Jobs it can fill"] = "How many of its jobs people with the right schooling, living close enough, would take.",
        ["Type"] = "The kind of business. Each kind follows its own demand, needs its own workers and wants its own kind of place.",
        ["Cost"] = "What the city pays every month to run this, at the budget you set.",
        ["Students"] = "Pupils against places. Past full, everyone learns less and some get no place at all.",
        ["People in its area"] = "How many people live within its reach, and how many it can look after properly. Past that, the service gets thinner for everyone.",
        ["Level"] = "1 to 5: how well the building is kept and equipped. It rises while the spot is good, services cover it and it has people or staff, and slips back when they go. Higher levels hold a few more people, use less power and water and are worth more. At the top, somebody wealthier may move in.",
        ["Garage below"] = "Places in a garage under the building; its mouth is beside or behind it. Apartments and high-rises have room for one car for every four residents. Middle density gets a garage only in a city center and the ring around it, for two cars in every five residents.", ["Parking on the lot"] = "Places that belong to the building. Everyone else parks in the street or in public lots, up to [400m] away, and walks the rest. When those are full they circle, some walk up to [650m] from the next neighborhood over, and some stop coming.",
        ["Parking places"] = "Places open to everyone. Drivers come from up to about [400m] away, whatever neighborhood they are in.",
        ["In use now"] = "How full it is at this hour.",
        ["Desirability"] = "How much this kind of household or business wants to be exactly here: land, parks, schools, care, safety, clean air, quiet and a short trip, or customers for a shop. New buildings start above 42. Below 26 people give up and leave.",
        ["Land value"] = "Raised by parks, landmarks, water, views and well-off neighbors. Lowered by pollution, crime, noise, garbage and industry next door. Homes for higher incomes and offices depend on it most. Warehouses and factories want it low.",
        ["Air pollution"] = "Comes from cars, trucks, industry and power plants, and drifts over a few blocks. It drives people away, hurts their health and drags land value down.",
        ["Noise"] = "Busy roads, highways, loading docks and stadiums. Only the loudest one nearby counts. Shops hardly mind, homes do.",
        ["Crime"] = "Grows with crowding, low pay, people out of work and empty buildings. A police station in reach takes away up to three quarters of it.",
        ["People boarding a day"] = "Everyone who gets on here in a day.", ["On the platforms now"] = "People waiting for a train down there at this moment. Look below to see them, and click one to see where they are going.",
        ["Only passing by"] = "Cars on this road that cross the map from one edge to another without stopping in the city. The Money window sets how many there are.", ["Stop-and-go waves"] = "Jams without a cause. When a highway is nearly full, one driver brakes a little, the next one more, and a wave of standing cars runs back against the traffic at " + Units.Speed(16) + ". Fewer cars or another lane make them go away.", ["Pass by each day"] = "Cars and trucks that go from one edge of the map to another without stopping here. If this stays at 0 there is only one way off the map, or no road joins the two.", ["Vehicles a day"] = "All cars and trucks that pass in a day, in both directions: to work, home, shopping, errands and visits. The busiest hour is usually about a tenth of this.", ["Trucks a day"] = "Deliveries and freight, part of the vehicles above. A truck takes the room of two cars and wears the road down far more.", ["Bus riders a day"] = "People on buses passing here, who would otherwise mostly be in cars.", ["Streetcar riders a day"] = "People who take this streetcar line in a day.", ["Riders a day"] = "People who take this line in a day.",
        ["Vehicles this hour"] = "Everything that comes along here at this time of day, cars and trucks in both directions, out of what can flow: its lanes, and how many the lights or signs at its ends let through. When more come than can flow, a queue grows. The color is the same as on the traffic map: green, yellow, red, dark red.", ["The drive takes"] = "How long it takes to drive along here now, against the same drive with nobody else on the road, in the slower direction. On a highway it counts stop-and-go waves, for cars that stay on it: whoever waits for an exit stands in the exit lane and needs longer. The cars waiting are those standing in line at the ends of this road.",
        ["Parking in the street"] = "Cars standing at the kerb out of the places there are. Over 95% drivers start to circle.",
        ["People on foot a day"] = "Everyone walking along here, including to stations and parked cars.",
        ["Congestion"] = "How bad it is right now in the worse direction, on the same scale as the traffic map. Past the middle cars slow down noticeably, near the end they stand.",
        ["Length"] = "From junction to junction.", ["Upkeep"] = "What it costs a month to keep in shape. Bridges cost double.", ["Condition"] = "How worn the surface is. Worn roads are slower, cause more crashes and make the homes beside them less wanted.",
        ["Power"] = "What it makes against what the city uses. When there is too little, buildings go dark block by block, and contentment falls with the share that is missing.", ["Water"] = "What it pumps. When there is too little, only small buildings go up, and contentment falls with the share that is missing.",
        ["Repairs put off"] = "What it would cost today to bring every street back to good condition. It grows by itself: a street left too long has to be rebuilt instead of resurfaced.",
        ["Unemployment"] = "Workers without a job. A few percent are always between two jobs.", ["Average trip to work"] = "Over everybody who works, one way. People in a small town don't mind 14 minutes, in a city of 180,000 they don't mind 19. Every minute more costs almost one point of contentment.", ["Most time in traffic is lost at"] = "The road at the front of the longest queues, and its share of all the time lost in traffic. The roads behind it are full because of it, so this is the place to improve. Click to go there.", ["Working or looking for work"] = "Adults of working age who aren't studying.", ["Jobs nobody fills"] = "Vacancies: too far away, or asking for more schooling than people nearby have. Wages there go up until somebody comes.",
        ["Leave the city for work each day"] = "Residents whose job is beyond the map.", ["Come in from outside"] = "Workers who live beyond the map and take jobs the city can't fill.", ["Economy of the region"] = "Booms and slumps beyond your control. They move wages, demand, and how fast businesses build and hire.",
        ["Finished high school"] = "What most office and skilled jobs ask for.", ["Hold a degree"] = "What corporate offices and high tech ask for.", ["Education score"] = "Average over all residents, 0 to 100.",
        ["People living here"] = "Everyone who lives in this neighborhood, and the homes built for them.", ["Jobs here"] = "People who work in this neighborhood, wherever they live.", ["Density"] = "People and jobs together on the land that is built on. Around 40 an acre is a walkable suburb, 100 and more needs transit.",
        ["Out of work"] = "Workers living here who can\u2019t find a job they are trained for within reach.", ["Average pay"] = "What working people here earn in a year. It follows what jobs they can reach and what they learned.", ["Price of a home"] = "The average over all homes here.", ["Fire cover"] = "How well crews can protect it. Under about a fifth, fires burn down whole buildings and nobody builds tall.", ["Health care"] = "How well clinics and hospitals look after it.",
        ["Near a stop"] = "Who can walk to a bus, streetcar, subway or train. People walk further for a subway or a train than for a bus, and borders between neighborhoods don\u2019t matter.", ["No parking found"] = "Drivers who circle and find nothing at all. Shops lose them as customers, and past a third nobody builds much higher than three or four floors.", ["Street wear"] = "How worn the streets are. Worn streets are slower, have more crashes and make homes less wanted.",
        ["Walk, ride, drive"] = "Shares of all trips from here. Every trip weighs three things: whether there is a car at home for it, how long each way takes from door to door, and what people can afford. Looking for parking at the other end is part of the drive.", ["Homes without a car"] = "Fewer cars with lower incomes and in denser homes, and fewer still once a stop is within a walk or there is never a place to park. People without a car ride, walk further, or pay for a lift. A lift costs far more than a bus, so people with little money take one only when nothing else will do.",
        ["Low, middle, high income"] = "Who lives here. Lower incomes take the bus more readily, higher ones want a train or a short trip before they leave the car at home.", ["Door to door, ride or drive"] = "Average minutes for trips both could make. Riding counts the walk to the stop, the wait, changes and being squeezed in; driving counts traffic and looking for a place to park.", ["Parking where they go"] = "Time spent circling for a place at the other end of the trip. It counts as part of the drive, so a full downtown turns drivers into riders, if a line goes there.", ["Their drives take"] = "Trips by car from here in the rush, against the same trips on empty roads. Slow trips put jobs and shops out of reach, and nobody builds tall where they take too long.", ["Most time lost on"] = "The road where trips from here lose the most time. It may lie in another neighborhood: the warning about jammed streets stands there.", ["Fullest at rush hour"] = "Places taken on the fullest vehicle that leaves here in the busiest hour. Over 100% people are left at the stop.",
        ["Mood"] = "How this person feels about living here, from work, the street, the trip and the services around."
    };
}
