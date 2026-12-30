using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum RoadKind : byte { Street, Road, OneWay, Avenue, Highway, Ramp, Path, Road4, OneWay3, Boulevard, HighwayWide, Rail, Subway, Angled, AngledOneWay, RoadWide, AvenueWide, Road4Wide, BoulevardWide, Highway1, Highway2, HighwayNarrow, /* a foot path as wide as a road */ Promenade, /* one-way highways with five and six lanes */ Highway5, Highway6, Count }

/// <summary>What the player has added to a stretch of road. Saved with it, and drawn by the road shader.</summary>
[Flags] public enum RoadOpt : ushort { None = 0, BusLane = 1, Tram = 2, NoParking = 4, TurnA = 8, TurnB = 16, NoTrucks = 32, /* what grows beside the lanes: trees when neither is set, both together are shrubs */ Grass = 64, Paved = 128, Verge = 192, /* streetcar track in one direction only, along the road or against it; with neither there is a track each way */ TramFwd = 256, TramBack = 512, OneRail = 768, /* the outer lane is parking outside rush hour (RushLane.cs) */ RushLane = 1024 }

/// <summary>Cross-section, capacity and cost of a road. All widths in metres from the centre line.</summary>
public sealed class RoadType
{
    public RoadKind Kind; public string Name, Blurb;
    /// <summary>Centre to property line. Always a multiple of 4 so zones line up with the 8 m grid.</summary>
    public float Half;
    /// <summary>Centre to kerb.</summary>
    public float Asphalt;
    public float MedianHalf, LaneW, Parking;
    public int Fwd, Back;
    public float SpeedKmh;
    /// <summary>Vehicles per day each direction carries before it slows down badly.</summary>
    public float Capacity;
    public float CostPerM, UpkeepPerM, MaxGrade, RepavePerM;
    public bool Zonable, HasWalk, Trees; /// <summary>Tightest curve this can take, in metres.</summary>
    public float MinRadius; /// <summary>Bigger roads win corners, greens and the right of way.</summary>
    public int Rank;
    public bool OneWay => Back == 0;
    public bool IsPath => Kind is RoadKind.Path or RoadKind.Promenade;
    public bool Fast => Kind is RoadKind.Highway or RoadKind.Ramp or RoadKind.HighwayWide or RoadKind.HighwayNarrow or RoadKind.Highway1 or RoadKind.Highway2 or RoadKind.Highway5 or RoadKind.Highway6; /// <summary>One-way highways and ramps: traffic joins and leaves in motion, nobody ever stops.</summary>
    public bool Merges => Fast && OneWay; /// <summary>The road this one is a repainted version of. Same width, same kerbs, one more lane each way instead of parking.</summary>
    public RoadKind Shape => Kind switch { RoadKind.RoadWide => RoadKind.Road, RoadKind.AvenueWide => RoadKind.Avenue, RoadKind.Road4Wide => RoadKind.Road4, RoadKind.BoulevardWide => RoadKind.Boulevard, _ => Kind };
    /// <summary>The version with an extra lane each way where cars used to park, or null when there is no room for one.</summary>
    public RoadKind? Wider => Kind switch { RoadKind.Road => RoadKind.RoadWide, RoadKind.Avenue => RoadKind.AvenueWide, RoadKind.Road4 => RoadKind.Road4Wide, RoadKind.Boulevard => RoadKind.BoulevardWide, RoadKind.OneWay => RoadKind.OneWay3, _ => null };
    public bool IsWide => Shape != Kind;
    public bool IsRail => Kind is RoadKind.Rail or RoadKind.Subway; /// <summary>Runs in a tunnel far below everything else: nothing on the surface is ever in its way, or notices it.</summary>
    public bool IsSubway => Kind == RoadKind.Subway;
    public bool Divided => MedianHalf > 0;
    public int Lanes(int way) => way == 0 ? Fwd : Back; /// <summary>Highways can carry an extra lane beside a ramp (see MergeLane), and get this much wider on that side for it.</summary>
    public bool TakesMergeLane => Fast && !IsRamp;
    public bool IsRamp => Kind == RoadKind.Ramp;
    public float MergeW => (OneWay ? Fwd * LaneW * 0.5f : MedianHalf + Fwd * LaneW) + LaneW + 0.7f - Asphalt;
    /// <summary>Whether there is room for a turn pocket at a junction: it takes the place of the parking lane.</summary>
    public bool CanPocket => HasWalk && !IsPath && Parking > 0;
    /// <summary>Cars park at 60 degrees to the kerb: twice as many places, in twice the width.</summary>
    public bool Slant => Kind is RoadKind.Angled or RoadKind.AngledOneWay;
    /// <summary>Metres of kerb for each parked car.</summary>
    public float Stall => Slant ? 3.0f : 6.2f;
    public float WalkW => Half - Asphalt;
    /// <summary>Middle of the walkway, measured from the centre line.</summary>
    public float WalkOffset => IsPath ? Asphalt * 0.41f : Asphalt + (Shape is RoadKind.Avenue or RoadKind.Boulevard ? 3.2f : Shape == RoadKind.Road4 ? 2.4f : 1.95f);

    /// <summary>Lateral offset (right positive, seen along the travel direction) of a lane. Lane 0 is the innermost.</summary>
    public float LaneOffset(int lane)
    {
        if (OneWay) return (lane - (Fwd - 1) * 0.5f) * LaneW;
        return MedianHalf + (lane + 0.5f) * LaneW;
    }

    public static readonly RoadType[] All =
    {
        new() { Kind = RoadKind.Street, Name = "Street", Blurb = "Quiet two-lane street with trees and parking. Cheap, slow and low capacity. People can cross it anywhere, not only at the corners.",
            Half = 8, Asphalt = 4.8f, LaneW = 2.9f, Parking = 1.9f, Fwd = 1, Back = 1, SpeedKmh = 40, Capacity = 1500, CostPerM = 1.1f, UpkeepPerM = 0.010f, MaxGrade = 0.20f, Zonable = true, HasWalk = true, Trees = true, Rank = 1 },
        new() { Kind = RoadKind.Road, Name = "Road", Blurb = "Two wider lanes with parking. The workhorse of the city. Lanes, in the road tray, gives it more lanes in place of the parking.",
            Half = 8, Asphalt = 5.6f, LaneW = 3.4f, Parking = 2.2f, Fwd = 1, Back = 1, SpeedKmh = 55, Capacity = 3400, CostPerM = 2.2f, UpkeepPerM = 0.020f, MaxGrade = 0.16f, Zonable = true, HasWalk = true, Rank = 2 },
        new() { Kind = RoadKind.OneWay, Name = "One-way road", Blurb = "Two lanes in one direction. Good for grids and roundabouts.",
            Half = 8, Asphalt = 5.6f, LaneW = 3.4f, Parking = 2.2f, Fwd = 2, Back = 0, SpeedKmh = 55, Capacity = 7000, CostPerM = 2.4f, UpkeepPerM = 0.020f, MaxGrade = 0.16f, Zonable = true, HasWalk = true, Rank = 2 },
        new() { Kind = RoadKind.Avenue, Name = "Avenue", Blurb = "Four lanes with a planted median. Carries heavy traffic through the city.",
            Half = 16, Asphalt = 11f, MedianHalf = 2f, LaneW = 3.3f, Parking = 2.4f, Fwd = 2, Back = 2, SpeedKmh = 65, Capacity = 8200, CostPerM = 5.0f, UpkeepPerM = 0.045f, MaxGrade = 0.12f, Zonable = true, HasWalk = true, Trees = true, Rank = 4 },
        new() { Kind = RoadKind.Highway, Name = "Highway, 3 lanes", Blurb = "Three fast one-way lanes. No zoning or walking alongside. Build one each way.",
            Half = 8, Asphalt = 7.3f, LaneW = 3.6f, Fwd = 3, Back = 0, SpeedKmh = 110, Capacity = 21000, CostPerM = 9.0f, UpkeepPerM = 0.080f, MaxGrade = 0.09f, Rank = 6 },
        new() { Kind = RoadKind.Ramp, Name = "Ramp, 1 lane", Blurb = "One one-way lane between a highway and city roads.",
            Half = 4, Asphalt = 3.3f, LaneW = 3.8f, Fwd = 1, Back = 0, SpeedKmh = 60, Capacity = 6000, CostPerM = 5.0f, UpkeepPerM = 0.040f, MaxGrade = 0.15f, Rank = 5 },
        new() { Kind = RoadKind.Path, Name = "Foot path", Blurb = "For walking only. A short cut between streets gets people out of their cars, and parks can sit along it.",
            Half = 2, Asphalt = 1.5f, LaneW = 1.5f, Fwd = 1, Back = 1, SpeedKmh = 5, Capacity = 1e6f, CostPerM = 0.35f, UpkeepPerM = 0.002f, MaxGrade = 0.25f, HasWalk = true },
        new() { Kind = RoadKind.Road4, Name = "Four-lane road", Blurb = "Two lanes each way with parking. Twice the road in half the width of an avenue.",
            Half = 12, Asphalt = 8.4f, LaneW = 3.2f, Parking = 2.0f, Fwd = 2, Back = 2, SpeedKmh = 55, Capacity = 6800, MaxGrade = 0.14f, Zonable = true, HasWalk = true, Trees = true, Rank = 3 },
        new() { Kind = RoadKind.OneWay3, Name = "Wide one-way", Blurb = "Three lanes in one direction, no parking. Works in pairs through a busy center.",
            Half = 8, Asphalt = 5.2f, LaneW = 3.3f, Fwd = 3, Back = 0, SpeedKmh = 60, Capacity = 10400, MaxGrade = 0.14f, Zonable = true, HasWalk = true, Rank = 3 },
        new() { Kind = RoadKind.Boulevard, Name = "Boulevard", Blurb = "Three lanes each way around a planted median. For the heaviest traffic short of a highway.",
            Half = 20, Asphalt = 14.2f, MedianHalf = 2f, LaneW = 3.3f, Parking = 2.3f, Fwd = 3, Back = 3, SpeedKmh = 70, Capacity = 12400, MaxGrade = 0.10f, Zonable = true, HasWalk = true, Trees = true, Rank = 5 },
        new() { Kind = RoadKind.HighwayWide, Name = "Highway, 4 lanes", Blurb = "Four fast one-way lanes, for when three are full. It can split into two highways with two lanes each.",
            Half = 10, Asphalt = 9.1f, LaneW = 3.6f, Fwd = 4, Back = 0, SpeedKmh = 110, Capacity = 28000, MaxGrade = 0.09f, Rank = 7 },
        new() { Kind = RoadKind.Rail, Name = "Railway", Blurb = "Double track. Carries the train lines you draw between the stations it joins. Where it reaches the map edge, freight goes by train too.",
            Half = 6, Asphalt = 4.6f, LaneW = 4.4f, Fwd = 1, Back = 1, SpeedKmh = 110, Capacity = 1e6f, MaxGrade = 0.045f, MinRadius = 70 },
        new() { Kind = RoadKind.Subway, Name = "Subway tunnel", Blurb = "Two tracks deep under the city. Goes under streets, buildings, hills and water without touching them. Quick and quiet, but dear to dig.",
            Half = 4, Asphalt = 3.4f, LaneW = 3.6f, Fwd = 1, Back = 1, SpeedKmh = 80, Capacity = 1e6f, MaxGrade = 0.08f, MinRadius = 40 },
        new() { Kind = RoadKind.Angled, Name = "Angled parking", Blurb = "Two lanes between rows of angled parking. Room for twice the cars of an ordinary street, and shoppers love it. Slower to drive.",
            Half = 12, Asphalt = 8.9f, LaneW = 3.6f, Parking = 5.3f, Fwd = 1, Back = 1, SpeedKmh = 40, Capacity = 2900, MaxGrade = 0.10f, Zonable = true, HasWalk = true, Trees = true, Rank = 2 },
        new() { Kind = RoadKind.AngledOneWay, Name = "Angled one-way", Blurb = "Two lanes one way with angled parking on both sides.",
            Half = 12, Asphalt = 8.8f, LaneW = 3.5f, Parking = 5.3f, Fwd = 2, Back = 0, SpeedKmh = 40, Capacity = 6000, MaxGrade = 0.10f, Zonable = true, HasWalk = true, Trees = true, Rank = 2 },
        new() { Kind = RoadKind.RoadWide, Name = "Road, extra lanes", Blurb = "A road repainted with two narrow lanes each way instead of parking.",
            Half = 8, Asphalt = 5.6f, LaneW = 2.8f, Fwd = 2, Back = 2, SpeedKmh = 50, Capacity = 6000, MaxGrade = 0.16f, Zonable = true, HasWalk = true, Rank = 3 },
        new() { Kind = RoadKind.AvenueWide, Name = "Avenue, extra lanes", Blurb = "An avenue repainted with three lanes each way instead of parking.",
            Half = 16, Asphalt = 11f, MedianHalf = 2f, LaneW = 3.0f, Fwd = 3, Back = 3, SpeedKmh = 65, Capacity = 11400, MaxGrade = 0.12f, Zonable = true, HasWalk = true, Trees = true, Rank = 5 },
        new() { Kind = RoadKind.Road4Wide, Name = "Four-lane road, extra lanes", Blurb = "Three narrow lanes each way instead of two and parking.",
            Half = 12, Asphalt = 8.4f, LaneW = 2.8f, Fwd = 3, Back = 3, SpeedKmh = 55, Capacity = 9600, MaxGrade = 0.14f, Zonable = true, HasWalk = true, Trees = true, Rank = 4 },
        new() { Kind = RoadKind.BoulevardWide, Name = "Boulevard, extra lanes", Blurb = "Four lanes each way instead of three and parking.",
            Half = 20, Asphalt = 14.2f, MedianHalf = 2f, LaneW = 3.05f, Fwd = 4, Back = 4, SpeedKmh = 70, Capacity = 15600, MaxGrade = 0.10f, Zonable = true, HasWalk = true, Trees = true, Rank = 6 },
        new() { Kind = RoadKind.Highway1, Name = "Two-way, 2 lanes", Blurb = "One fast lane each way on a single road, with shoulders. For long links through open country. Side roads meet it at a stop sign or lights, ramps join on the right.",
            Half = 8, Asphalt = 6.3f, LaneW = 3.7f, Fwd = 1, Back = 1, SpeedKmh = 90, Capacity = 7600, MaxGrade = 0.10f, Rank = 6 },
        new() { Kind = RoadKind.Highway2, Name = "Two-way, 4 lanes", Blurb = "Two fast lanes each way with a barrier between them, built as one road. Ramps join on the right, bigger roads can cross it at lights.",
            Half = 12, Asphalt = 10.8f, MedianHalf = 1.2f, LaneW = 3.6f, Fwd = 2, Back = 2, SpeedKmh = 105, Capacity = 16500, MaxGrade = 0.09f, Rank = 7 },
        new() { Kind = RoadKind.HighwayNarrow, Name = "Highway, 2 lanes", Blurb = "Two fast one-way lanes. For quieter links and busy ramps.",
            Half = 6.2f, Asphalt = 5.5f, LaneW = 3.6f, Fwd = 2, Back = 0, SpeedKmh = 100, Capacity = 14000, MaxGrade = 0.09f, Rank = 6 },
        new() { Kind = RoadKind.Promenade, Name = "Promenade", Blurb = "A paved walk as wide as a street, with benches and lamps. For the middle of a campus, a park or a waterfront, where crowds go on foot.",
            Half = 8, Asphalt = 6.5f, LaneW = 6.5f, Fwd = 1, Back = 1, SpeedKmh = 5, Capacity = 1e6f, MaxGrade = 0.16f, MinRadius = 14, HasWalk = true },
        new() { Kind = RoadKind.Highway5, Name = "Highway, 5 lanes", Blurb = "Five fast one-way lanes, for the busiest stretches.",
            Half = 11.8f, Asphalt = 10.9f, LaneW = 3.6f, Fwd = 5, Back = 0, SpeedKmh = 110, Capacity = 35000, MaxGrade = 0.09f, Rank = 7 },
        new() { Kind = RoadKind.Highway6, Name = "Highway, 6 lanes", Blurb = "Six fast one-way lanes. As wide as a highway gets.",
            Half = 13.6f, Asphalt = 12.7f, LaneW = 3.6f, Fwd = 6, Back = 0, SpeedKmh = 110, Capacity = 42000, MaxGrade = 0.09f, Rank = 7 },
    };
    public static RoadType Of(RoadKind k) => All[(int)k];
}

public enum NodeControl : byte { None, Stop, Signals, AllStop, /* the main road runs through, the others may only turn right in and right out */ RightOnly }

public sealed class RoadNode
{
    public int Id; /* what is saved notes itself for undo before it changes, see RoadNotes.cs */ internal RoadNetwork Net; internal int Noted; Vector2 _p; float _y; byte _set; LaneLink[] _links = Array.Empty<LaneLink>(); public Vector2 P { get => _p; set { Net?.Note(this); _p = value; } } public float Y { get => _y; set { Net?.Note(this); _y = value; } } /// <summary>The roads this junction was last levelled for, see RoadNetwork.FlattenAt.</summary>
    public HashSet<(int, int, int)> Flat;
    public readonly List<RoadEdge> Edges = new();
    public Vector3 Pos => new(P.X, Y, P.Y);
    /// <summary>Road leaves the map here.</summary>
    public bool Outside => !W.Inside(P.X, P.Y, 6f);
    // Junction layout, rebuilt by RoadNetwork.Layout. Legs are sorted by angle; corner i lies between leg i and leg i+1.
    public Leg[] Legs = Array.Empty<Leg>();
    /// <summary>Foot paths that end here. Kept apart so they never change how a road junction works.</summary>
    public Leg[] PathLegs = Array.Empty<Leg>();
    public Leg[] AnyLegs => Legs.Length > 0 ? Legs : PathLegs;
    /// <summary>A path meets the middle of a road here: zebra crossing, and cars give way.</summary>
    public bool Zebra;
    public JunctionShape Shape; /// <summary>Two roads of different width meet at an angle where the inner corner has no room for a round kerb: one soft bend carries the lanes and both walkways over (RoadBlend). Parted is where the two carriageways would come apart; the plots beside them begin there. 0 anywhere else.</summary>
    public float Parted; public bool Soft => Parted > 0;
    public NodeControl Control;
    /// <summary>The player's own choice of control: 0 automatic, otherwise 1 + NodeControl.</summary>
    public byte Set { get => _set; set { Net?.Note(this); _set = value; } }
    /// <summary>The two arms of the road that runs through, where the others may only turn right, and which of its two directions every other arm belongs to.</summary>
    public int MainA = -1, MainB = -1; public byte[] SideOf = Array.Empty<byte>();
    /// <summary>Such a junction is really two that never meet, one for each direction of the main road. Which of the two a vehicle is in.</summary>
    public int Half(int leg, bool leaving) => Control != NodeControl.RightOnly || leg < 0 || leg >= SideOf.Length ? 0 : leg == MainA ? leaving ? 1 : 0 : leg == MainB ? leaving ? 0 : 1 : SideOf[leg];
    public int Half(RoadEdge e, bool atStart, bool leaving) => Control != NodeControl.RightOnly ? 0 : Half(Array.FindIndex(Legs, l => l.E == e && l.AtStart == atStart), leaving);
    /// <summary>Whether traffic may go from one arm to another.</summary>
    public bool May(int from, int to) => MayCross(from, to) && (!Linked(from) || (Exits[from] >> to & 1) != 0);
    /// <summary>The same before the lanes that the player joined by hand have their say.</summary>
    public bool MayCross(int from, int to) => from != to && (Control != NodeControl.RightOnly || Half(from, false) == Half(to, true));
    /// <summary>Lanes the player joined by hand (see LaneRules). A road without any works by itself.</summary>
    public LaneLink[] Links { get => _links; set { Net?.Note(this); _links = value; } } /// <summary>Which arms each arm set by hand may go to, as bits; 0 for the others, and empty when nothing is set here. Worked out again after every edit.</summary>
    public uint[] Exits = Array.Empty<uint>(); /// <summary>The roads that met here when the lanes were last looked at.</summary>
    public HashSet<int> Known; /// <summary>Arriving roads whose lanes the city joined itself, because the usual rules would leave one without a use (LaneRules.Shared).</summary>
    public HashSet<int> Own; /// <summary>How many lanes each arriving road had then, its merge lane included (LaneRules.Settle).</summary>
    public Dictionary<int, int> Wide;
    public bool Linked(int leg) => Exits.Length > 0 && leg >= 0 && leg < Exits.Length && Exits[leg] != 0;
    /// <summary>Seconds in a full round of the lights, seconds of left arrow before each of the two greens, and when the round starts.</summary>
    public float Cycle = 40, Left0, Left1, Offset; /// <summary>Which of the two roads lets its directions go one after the other, remembered for these arms (SignalPhase.Splits).</summary>
    internal byte SplitBits, SplitSet; internal Leg[] SplitLegs; internal SignalPhase.RightTurns Rights; /* which arms can have a right arrow, remembered the same way */
    /// <summary>Share of the green time that goes to the main road. Follows the traffic.</summary>
    public float Green = 0.5f, GreenWant = 0.5f; /// <summary>How long the signs here have been overwhelmed.</summary>
    /// <summary>How full the junction gets in the day that drivers plan by; Factor is this very moment.</summary>
    public float PlanFactor; public int Hot; public double HotAt; /* the last date it was swamped */
    /// <summary>How full the junction is: 1 is all it can take, above that queues grow. Worst arm, updated through the day.</summary>
    public float Factor;
    /// <summary>Vehicles a day from each arm (row) to each arm (column).</summary>
    public float[] Turn = Array.Empty<float>();
    public int Index; // scratch for the traffic solver
    /// <summary>Which roads streetcar lines go on to here: from road, to road. Set by the lines (City.MarkTurns), never saved.</summary>
    public (int from, int to)[] Rails = Array.Empty<(int, int)>();
}

public enum JunctionShape : byte { DeadEnd, Through, Bend, Taper, Junction, Merge }

/// <summary>One road leaving a node, looking outwards from the node.</summary>
public struct Leg
{
    public RoadEdge E; public bool AtStart; public float Angle, Cut; /// <summary>The cut this junction would like. Cut is smaller where the next junction is too close for both.</summary>
    public float Want;
    /// <summary>Corner to the right of this leg (between it and the next leg): turning angle in radians and kerb fillet radius.</summary>
    public float Gap, Radius;
    public Vector2 Fillet; public float FilletSi, FilletSj; public bool HasFillet; /// <summary>A blunt corner between streets of different width, where no round kerb fits: kerb and walkway go over from one to the other in a soft bend.</summary>
    public bool Blunt;
    /// <summary>Where the walkways of this leg (right side) and the next leg (left side) meet.</summary>
    public Vector2 WalkCorner;
    /// <summary>Distance from the node where people cross this leg, and whether arriving traffic must stop here.</summary>
    public float CrossS; public bool Stop, Crosswalk;
    public Vector2 At(float s) => E.C.At(AtStart ? s : E.Length - s);
    public Vector2 Dir(float s) => AtStart ? E.C.Dir(s) : -E.C.Dir(E.Length - s);
    public Vector2 Right(float s) => Curve2.RightOf(Dir(s));
    public float Y(float s) => E.HeightAt(AtStart ? s : E.Length - s);
    public Vector2 Off(float s, float right) => At(s) + Right(s) * right;
    public int Way => AtStart ? 1 : 0; /// <summary>Direction of travel along the road when arriving at this junction.</summary>
    public bool CanLeave => AtStart || !E.T.OneWay;
    public bool CanArrive => !AtStart || !E.T.OneWay;
}

public sealed class RoadEdge
{
    public int Id; public RoadNode A, B; public RoadType T; public Curve2 C; /* see RoadNotes.cs */ internal RoadNetwork Net; internal int Noted; RoadOpt _opt; float[] _y; bool[] _bridge; string _name = ""; float[] _cross = Array.Empty<float>(); public RoadOpt Opt { get => _opt; set { Net?.Note(this); _opt = value; } } /// <summary>To be called before heights are changed inside Y itself: notes how they were, for undo.</summary>
    public void Keep() => Net?.Note(this);
    /// <summary>Heights at evenly spaced points from A to B.</summary>
    public float[] Y { get => _y; set { Net?.Note(this); _y = value; } } public bool[] Bridge { get => _bridge; set { Net?.Note(this); _bridge = value; } }
    public float CutA, CutB;
    public string Name { get => _name; set { if (Net != null) { Net.Note(this); Net.Named(_name, -1); Net.Named(value, 1); } _name = value; } } /// <summary>How streetcars turn back here: 1 a loop at the start, 2 at the end, 4 and 8 points over to the other track instead. Set by the lines (City.MarkTurns), never saved.</summary>
    public byte Turns; /// <summary>Crosswalks the player put between two junctions, in metres from the start. They belong to the road and never cut it, so queues, turn lanes and lane changes stay as they are.</summary>
    public float[] Cross { get => _cross; set { Net?.Note(this); _cross = value; } } /* metres without parking on either side */ public const float CrossClear = 4.4f; /* from a real intersection */ public const float CrossAway = 40; public bool CrossNear(float s, float room) { foreach (float c in Cross) if (MathF.Abs(c - s) < room) return true; return false; } /// <summary>Signs over this road (Core/StreetSigns.cs). Like crosswalks they are places on it and never cut it.</summary>
    public RoadSign[] Signs { get => _signs; set { Net?.Note(this); _signs = value; } } RoadSign[] _signs = Array.Empty<RoadSign>(); public bool SignNear(float s, float room) { foreach (var q in Signs) if (MathF.Abs(q.S - s) < room) return true; return false; }
    public float Length => C.Length;
    public int Slot; internal int Place; /* where it stands in City._line, see HoodShapes.cs */
    // Traffic results: index 0 is A to B, 1 is B to A.
    public readonly float[] Cars = new float[2], Trucks = new float[2], Walkers = new float[2], Time = new float[2];
    public float BusRiders;
    /// <summary>Cars a day by direction and by why they drive: 0-1 out to work, 2-3 home from work, 4-5 everything else.</summary>
    public readonly float[] Why = new float[6];
    /// <summary>What happens where each direction ends: on the streets right now, and in the day that drivers plan by (City.PlanHour).</summary>
    public readonly Jam Now = new(), Plan = new(); public float[] Queue => Now.Queue; public float[] Fill => Now.Fill; public float[] Inflow => Now.Inflow; public float[] Out => Now.Out; /// <summary>Share of the peak hour that the road ahead was too full to let anyone out.</summary>
    public readonly float[] Blocked = new float[2], Held = new float[2]; /* the same, evened out over about an hour, and the road ahead that was too full */ public readonly float[] Shut = new float[2]; public readonly int[] Ahead = new int[2];
    /// <summary>Kerbside places, how many are taken at the busiest and at the quietest, and seconds spent looking for one.</summary>
    public float Bays, ParkDay, ParkNight, ParkSearch, Drives; /// <summary>Clock hours until a crash here is cleared.</summary>
    public float Crash;
    public bool Has(RoadOpt o) => (Opt & o) != 0; /// <summary>Whether streetcars can run this way here: 0 along the road, 1 against it.</summary>
    public bool Rails(int way) => (Opt & RoadOpt.Tram) != 0 && (way == 0 ? (Opt & RoadOpt.TramBack) == 0 : !T.OneWay && (Opt & RoadOpt.TramFwd) == 0);
    /// <summary>A merge lane on the outside, for traffic in this direction. It counts as one more lane, the outermost.</summary>
    public bool Merge(int way) => (Opt & (way == 0 ? RoadOpt.TurnB : RoadOpt.TurnA)) != 0 && T.TakesMergeLane && T.Lanes(way) > 0; public byte Tapers;
    public int Lanes(int way) => T.Lanes(way) + (Merge(way) ? 1 : 0); public bool TaperIn(int way) => (Tapers >> (way * 2) & 1) != 0; public bool TaperOut(int way) => (Tapers >> (way * 2 + 1) & 1) != 0;
    public float TaperLength => Math.Min(MergeLane.Taper, Math.Max(1, Length - CutA - CutB) * 0.45f);
    /// <summary>How far the merge lane has opened (0 to 1) for traffic that has come d metres along this road.</summary>
    public float MergeOpen(int way, float d)
    {
        if (!Merge(way)) return 0; float from = way == 0 ? CutA : CutB, to = Length - (way == 0 ? CutB : CutA), t = TaperLength, k = 1; if (TaperIn(way)) k = Mathf.SmoothStep(from, from + t, d); if (TaperOut(way)) k *= 1 - Mathf.SmoothStep(to - t, to, d); return k;
    }
    /// <summary>How much wider than usual the pavement is s metres from the start, to the right of the road (1) or to the left (-1).</summary>
    public float Extra(float s, int side) => (Opt & (RoadOpt.TurnA | RoadOpt.TurnB)) == 0 ? 0 : T.TakesMergeLane ? T.MergeW * MergeOpen(side > 0 ? 0 : 1, side > 0 ? s : Length - s) : 0;
    /// <summary>Centre to the outer foot of the road at its widest.</summary>
    public float Side => T.Half + (Merge(0) || Merge(1) ? T.MergeW : 0);
    /// <summary>Lanes open to ordinary traffic.</summary>
    public int CarLanes(int way) { int n = Open(way); return Has(RoadOpt.BusLane) && n > 1 ? n - 1 : n; } /// <summary>The same in rush hour, whatever the clock says: what the paint and the lane connections go by.</summary>
    public int MostLanes(int way) { int n = T.Lanes(way); return Has(RoadOpt.BusLane) && n > 1 ? n - 1 : n; }
    /// <summary>The outer lane is for traffic in rush hour and for parked cars the rest of the time.</summary>
    public bool Flex => (Opt & RoadOpt.RushLane) != 0 && RushLane.Fits(T) /* ramps keep something else in this bit */; /// <summary>By the clock cars may stand in that lane now. The city keeps this up to date (RushLane.cs).</summary>
    public bool Parks; /// <summary>For sums about another hour than the one on the clock: 1 in rush hour, 2 outside it, 0 the clock.</summary>
    [ThreadStatic] public static sbyte AtHour; public bool LaneShut => Flex && (AtHour == 0 ? Parks : AtHour == 2);
    /// <summary>Lanes that anybody at all can drive in now, bus lanes included.</summary>
    public int Open(int way) { int n = T.Lanes(way); return n > 1 && LaneShut ? n - 1 : n; } /// <summary>Whether cars may ever stand at the kerb here.</summary>
    public bool Kerb => (T.Parking > 0 || Flex) && !Has(RoadOpt.NoParking); /// <summary>Kerbs with places: a one-way street with a rush-hour lane has them only on the right.</summary>
    public int KerbSides => Flex && T.OneWay ? 1 : 2;
    /// <summary>Average commute from here (minutes), customers passing (0..1), minutes to ship goods off the map, and connected-network id.</summary>
    public float CommuteMin = 10, Customers, FreightMin = 25, Jobless, JobsNear, Wear; public Hood Hood; /* homes, jobs and metres of frontage builders have already paid fees for */ public float PaidHomes, PaidJobs, PaidFront; public int Comp; /* a street of closed ground, see Bases.cs; worked out, not saved */ public bool Closed; public bool Bus; /* dates until a road that a disaster shut is open again, and whether its bridge is broken */ public float ShutFor; public bool Broken;
    public float TotalCars => Cars[0] + Cars[1] + Trucks[0] + Trucks[1];
    public float Load(int d) => (Cars[d] + Trucks[d] * 2f) / T.Capacity;
    public float Congestion => Math.Max(Load(0), T.OneWay ? 0 : Load(1));

    public float HeightAt(float s)
    {
        int n = Y.Length - 1;
        float f = Math.Clamp(s / Math.Max(Length, 0.01f), 0, 1) * n;
        int i = Math.Min((int)f, n - 1); f -= i;
        float p1 = Y[i], p2 = Y[i + 1], p0 = i > 0 ? Y[i - 1] : 2 * p1 - p2, p3 = i + 2 <= n ? Y[i + 2] : 2 * p2 - p1;
        // Catmull-Rom keeps slopes smooth between samples.
        return p1 + 0.5f * f * (p2 - p0 + f * (2 * p0 - 5 * p1 + 4 * p2 - p3 + f * (3 * (p1 - p2) + p3 - p0)));
    }
    public bool BridgeAt(float s)
    {
        int n = Bridge.Length - 1;
        return Bridge[Math.Clamp((int)MathF.Round(s / Math.Max(Length, 0.01f) * n), 0, n)];
    }
    public Vector3 Pos(float s, float right = 0)
    {
        var p = C.Offset(s, right);
        return new Vector3(p.X, HeightAt(s), p.Y);
    }
    public float Grade(float s) => (HeightAt(Math.Min(s + 2, Length)) - HeightAt(Math.Max(s - 2, 0))) / Math.Max(0.1f, Math.Min(s + 2, Length) - Math.Max(s - 2, 0));
    public RoadNode Other(RoadNode n) => n == A ? B : A;
    /// <summary>Free-flow travel time in seconds including a small delay at junctions.</summary>
    public float FreeTime => Length / (T.SpeedKmh / 3.6f);
    public bool AnyBridge { get { foreach (var b in Bridge) if (b) return true; return false; } }
}

/// <summary>The road graph: nodes joined by straight or arc edges with their own height profiles.</summary>
public sealed partial class RoadNetwork
{
    public readonly Dictionary<int, RoadNode> Nodes = new();
    public readonly Dictionary<int, RoadEdge> Edges = new();
    int _nextNode = 1, _nextEdge = 1;
    readonly Stack<int> _freeSlots = new(); int _slotTop = FirstSlot;
    /// <summary>How many slots the pictures behind the shaders need (SlotTexture): all that were ever in use at once.</summary>
    public int Slots => _slotTop; /// <summary>For tests: a small city that numbers its roads like a huge one.</summary>
    public static int FirstSlot;
    public int Version { get; private set; } /// <summary>Whether lanes were joined by hand at any junction.</summary>
    public bool ByHand { get; private set; }

    // Buckets of 128 m for quick lookups.
    const float BucketSize = 128f; static int BN => W.Tiles * 32;
    readonly List<RoadEdge>[] _buckets = new List<RoadEdge>[W.Tiles * 32 * W.Tiles * 32];

    /// <summary>Raised after an edit is complete with everything whose shape changed.</summary>
    public event Action<HashSet<RoadEdge>, HashSet<RoadNode>, HashSet<int>, Rect2> Changed; /// <summary>Only the looks of these roads changed.</summary>
    public event Action<IEnumerable<RoadEdge>, IEnumerable<RoadNode>> Repainted; public void Repaint(IEnumerable<RoadEdge> l, IEnumerable<RoadNode> n) => Repainted?.Invoke(l, n);
    readonly HashSet<RoadEdge> _dirtyE = new(); readonly HashSet<RoadNode> _dirtyN = new(); readonly HashSet<int> _removed = new(); /// <summary>Junctions where a road was built or taken away. Only these are levelled again: doing it after every new sign or painted lane would pull the road down a little each time, until it lay under the ground.</summary>
    readonly HashSet<RoadNode> _reshaped = new();
    Rect2? _dirtyRect; readonly List<Rect2> _dirtyRects = new();
    /// <summary>The places of the last edit, those near each other as one. Two players can build at the same moment at two ends of the city, and what lies between has nothing to do with it.</summary>
    public Rect2[] Places { get; private set; } = Array.Empty<Rect2>();
    static Rect2[] Together(List<Rect2> l) { var a = new List<Rect2>(); foreach (var one in l) { var r = one; for (int i = 0; i < a.Count; i++) if (a[i].Grow(130).Intersects(r, true)) { r = r.Merge(a[i]); a.RemoveAt(i); i = -1; } a.Add(r); } return a.ToArray(); }

    public RoadNetwork() { for (int i = 0; i < _buckets.Length; i++) _buckets[i] = new(); }

    // ------------------------------------------------------------ building blocks

    public RoadNode AddNode(Vector2 p, float y, int id = 0)
    {
        var n = new RoadNode { Id = id > 0 ? id : Fresh(_nextNode), P = p, Y = y };
        _nextNode = Math.Max(_nextNode, n.Id + 1);
        NoteNew(n); Nodes[n.Id] = n; _dirtyN.Add(n); _reshaped.Add(n);
        return n;
    }

    public RoadEdge AddEdge(RoadNode a, RoadNode b, RoadType t, Curve2 c, float[] y, bool[] bridge, string name, int id = 0, RoadOpt opt = 0)
    {
        var e = new RoadEdge { Id = id > 0 ? id : Fresh(_nextEdge), A = a, B = b, T = t, C = c, Y = y, Bridge = bridge, Name = name, Opt = opt };
        _nextEdge = Math.Max(_nextEdge, e.Id + 1);
        e.Slot = _freeSlots.Count > 0 ? _freeSlots.Pop() : _slotTop++;
        e.Time[0] = e.Time[1] = e.FreeTime;
        NoteNew(e); Named(e.Name, 1); Edges[e.Id] = e; a.Edges.Add(e); b.Edges.Add(e);
        if (c.Links != null) Along(c.Links, t.Half, l => l.Add(e)); else ForBuckets(c.Bounds(t.Half), l => l.Add(e));
        Touch(e); _reshaped.Add(a); _reshaped.Add(b);
        return e;
    }

    /// <summary>Gives a road new heights. Its ground has to be shaped again afterwards.</summary>
    public void Reheight(RoadEdge e, float[] y) { e.Y = y; Touch(e); }
    void Touch(RoadEdge e)
    {
        _dirtyE.Add(e); _dirtyN.Add(e.A); _dirtyN.Add(e.B);
        var r = e.C.Bounds(e.T.Half + 60);
        _dirtyRect = _dirtyRect is { } d ? d.Merge(r) : r; _dirtyRects.Add(r);
    }

    void Drop(RoadEdge e)
    {
        Touch(e); _reshaped.Add(e.A); _reshaped.Add(e.B);
        Note(e); Named(e.Name, -1); _gone.Add(e); e.Net = null; Edges.Remove(e.Id); e.A.Edges.Remove(e); e.B.Edges.Remove(e);
        if (e.C.Links != null) Along(e.C.Links, e.T.Half, l => l.Remove(e)); else ForBuckets(e.C.Bounds(e.T.Half), l => l.Remove(e));
        _dirtyE.Remove(e); _removed.Add(e.Id); _freeSlots.Push(e.Slot);
    }

    void DropNode(RoadNode n) { Note(n); n.Net = null; Nodes.Remove(n.Id); _dirtyN.Remove(n); }
    /// <summary>Takes pieces of a ramp out because new ones come in their place at once: its merge lane stays.</summary>
    public void Swap(List<RoadEdge> l) { foreach (var e in l) Drop(e); foreach (var e in l) foreach (var n in new[] { e.A, e.B }) if (n.Edges.Count == 0) DropNode(n); }

    static void ForBucketRange(Rect2 r, Action<int> f)
    {
        int x0 = Math.Clamp((int)(r.Position.X / BucketSize), 0, BN - 1), x1 = Math.Clamp((int)(r.End.X / BucketSize), 0, BN - 1);
        int z0 = Math.Clamp((int)(r.Position.Y / BucketSize), 0, BN - 1), z1 = Math.Clamp((int)(r.End.Y / BucketSize), 0, BN - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) f(z * BN + x);
    }
    void ForBuckets(Rect2 r, Action<List<RoadEdge>> f) => ForBucketRange(r, i => f(_buckets[i]));
    /// <summary>A road that winds is only in the buckets that it comes through.</summary>
    void Along(Chain c, float half, Action<List<RoadEdge>> f) { var got = new HashSet<int>(); foreach (var b in c.Boxes) ForBucketRange(b.Grow(half), i => { if (got.Add(i)) f(_buckets[i]); }); }

    public HashSet<RoadEdge> EdgesIn(Rect2 r)
    {
        var set = new HashSet<RoadEdge>();
        ForBuckets(r, l => { foreach (var e in l) if (!set.Contains(e) && (e.C.Links is { } l0 ? l0.Meets(r, e.T.Half) : e.C.Bounds(e.T.Half).Intersects(r))) set.Add(e); });
        return set;
    }

    public RoadEdge Nearest(Vector2 p, float maxDist, out float s, Func<RoadEdge, bool> filter = null)
    {
        RoadEdge best = null; float bestD = maxDist; s = 0;
        foreach (var e in EdgesIn(new Rect2(p - Vector2.One * maxDist, Vector2.One * maxDist * 2)))
        {
            if (filter != null && !filter(e)) continue;
            float t = e.C.Closest(p, out float d);
            if (d < bestD) { bestD = d; best = e; s = t; }
        }
        return best;
    }

    /// <summary>The height of the lowest deck that passes over a spot, or a very big number where there is only sky. Room is how far beyond the edge of the deck still counts.</summary>
    public float DeckOver(Vector2 p, float y, float room, RoadEdge self = null)
    {
        float low = float.MaxValue; foreach (var e in EdgesIn(new Rect2(p, Vector2.Zero).Grow(room + 1))) { if (e == self || e.T.IsSubway || !e.AnyBridge) continue; float s = e.C.Closest(p, out float d); if (d > e.Side + room || !e.BridgeAt(s)) continue; float h = e.HeightAt(s); if (h > y + 3) low = Math.Min(low, h); }
        return low;
    }

    public RoadNode NearestNode(Vector2 p, float maxDist, Func<RoadNode, bool> filter = null)
    {
        RoadNode best = null; float bd = maxDist;
        foreach (var e in EdgesIn(new Rect2(p - Vector2.One * maxDist, Vector2.One * maxDist * 2)))
            foreach (var n in new[] { e.A, e.B })
            {
                float d = n.P.DistanceTo(p);
                if (d < bd && (filter == null || filter(n))) { bd = d; best = n; }
            }
        return best;
    }

    // ------------------------------------------------------------ edits

    internal static (float[] y, bool[] b) SliceProfile(RoadEdge e, float s0, float s1)
    {
        float len = s1 - s0; int n = ProfileCount(len);
        var y = new float[n]; var b = new bool[n];
        for (int i = 0; i < n; i++) { float s = s0 + len * i / (n - 1); y[i] = e.HeightAt(s); b[i] = e.BridgeAt(s); }
        return (y, b);
    }
    public static int ProfileCount(float len) => Math.Max(2, (int)MathF.Ceiling(len / 6f) + 1);

    public RoadNode Split(RoadEdge e, float s)
    {
        if (s < 0.5f) return e.A;
        if (s > e.Length - 0.5f) return e.B;
        var (ya, ba) = SliceProfile(e, 0, s); var (yb, bb) = SliceProfile(e, s, e.Length);
        var n = AddNode(e.C.At(s), e.HeightAt(s));
        Drop(e);
        // Turn pockets stay at the ends they were built for, merge lanes run on.
        var (keepA, keepB) = e.T.TakesMergeLane ? (e.Opt, e.Opt) : (e.Opt & ~RoadOpt.TurnB, e.Opt & ~RoadOpt.TurnA);
        var e1 = AddEdge(e.A, n, e.T, e.C.Sub(0, s), ya, ba, e.Name, 0, keepA);
        var e2 = AddEdge(n, e.B, e.T, e.C.Sub(s, e.Length), yb, bb, e.Name, 0, keepB);
        e1.Cross = e.Cross.Where(c => c < s - RoadEdge.CrossAway).ToArray(); e2.Cross = e.Cross.Where(c => c > s + RoadEdge.CrossAway).Select(c => c - s).ToArray(); e1.Signs = e.Signs.Where(q => q.S <= s).ToArray(); e2.Signs = e.Signs.Where(q => q.S > s).Select(q => q with { S = q.S - s }).ToArray(); /* Commit moves them clear of the new junction */
        for (int d = 0; d < 2; d++)
        {
            e1.Cars[d] = e2.Cars[d] = e.Cars[d]; e1.Trucks[d] = e2.Trucks[d] = e.Trucks[d]; e1.Walkers[d] = e2.Walkers[d] = e.Walkers[d];
            if (d == 0) { Rename(e.A, e.Id, e1.Id); Rename(e.B, e.Id, e2.Id); }
            foreach (var x in new[] { e1, e2 }) { x.CommuteMin = e.CommuteMin; x.Customers = e.Customers; x.FreightMin = e.FreightMin; x.Jobless = e.Jobless; x.JobsNear = e.JobsNear; x.Wear = e.Wear; x.Hood = e.Hood; { float k = Math.Clamp(x.Length / Math.Max(1, e.Length), 0, 1); x.PaidHomes = e.PaidHomes * k; x.PaidJobs = e.PaidJobs * k; x.PaidFront = e.PaidFront * k; } x.Comp = e.Comp; x.Bus = e.Bus; }
            e1.Time[d] = e.Time[d] * s / e.Length; e2.Time[d] = e.Time[d] * (1 - s / e.Length);
        }
        return n;
    }

    public void Remove(RoadEdge e, bool merge = true)
    {
        if (!Edges.ContainsKey(e.Id)) return;
        Drop(e);
        foreach (var n in new[] { e.A, e.B })
        {
            if (n.Edges.Count == 0) DropNode(n); else if (n.Edges.Count == 1 && n.Edges[0] is { T.Kind: RoadKind.Ramp } left) n.P = left.A == n ? left.C.A : left.C.B; /* a ramp whose highway is gone ends where it ends */
            else if (merge) TryMerge(n);
        }
        if (e.T.Kind == RoadKind.Ramp) MergeLane.Tidy(this, e.C.Bounds(450)); /* its merge lane goes with it */
    }

    /// <summary>Joins two edges into one where a node no longer does anything.</summary>
    public bool TryMerge(RoadNode n)
    {
        if (n.Edges.Count != 2) return false;
        var e = n.Edges[0]; var f = n.Edges[1];
        const RoadOpt ends = RoadOpt.TurnA | RoadOpt.TurnB; if (e == f || e.T != f.T || (e.Opt & ~ends) != (((e.B == n) == (f.B == n) ? Turned(f.Opt) : f.Opt) & ~ends) || e.C.IsArc != f.C.IsArc && e.C.Links == null && f.C.Links == null || e.Length + f.Length > (Math.Min(e.Length, f.Length) < 60 ? 9000 : 420)) return false; /* a tiny piece joins even a long neighbour */
        // Put them in order so that e ends at n and f starts there.
        if (e.B != n) (e, f) = (f, e);
        bool flipE = e.B != n, flipF = f.A != n;
        if (e.T.OneWay && (flipE || flipF)) return false;
        if (e.Other(n) == f.Other(n)) return false; if (e.T.TakesMergeLane) for (int w = 0; w < 2; w++) if (e.Merge(flipE ? 1 - w : w) != f.Merge(flipF ? 1 - w : w)) return false;
        var ce = flipE ? e.C.Reversed() : e.C; var cf = flipF ? f.C.Reversed() : f.C;
        if (ce.Dir(ce.Length).Dot(cf.Dir(0)) < 0.9999f) return false;
        Curve2 c;
        if (ce.Links != null || cf.Links != null) c = Chain.Of(new[] { ce, cf });
        else if (ce.IsArc)
        {
            if (ce.C.DistanceTo(cf.C) > 0.1f || MathF.Abs(ce.Sweep + cf.Sweep) > MathF.PI * 0.51f) return false;
            c = Curve2.Arc(ce.C, ce.R, ce.A0, ce.Sweep + cf.Sweep);
        }
        else c = Curve2.Line(ce.A, cf.B);
        int cnt = ProfileCount(c.Length); var y = new float[cnt]; var b = new bool[cnt];
        for (int i = 0; i < cnt; i++)
        {
            float s = c.Length * i / (cnt - 1);
            bool first = s <= e.Length; var g = first ? e : f; float t = first ? s : Math.Min(s - e.Length, f.Length);
            if (first ? flipE : flipF) t = g.Length - t;
            y[i] = g.HeightAt(t); b[i] = g.BridgeAt(t);
        }
        var a = e.Other(n); var z = f.Other(n); string name = e.Name;
        var (cars0, cars1) = (e.Cars[flipE ? 1 : 0], e.Cars[flipE ? 0 : 1]);
        var opt = (flipE ? Turned(e.Opt) : e.Opt) & ~ends; if (e.Has(flipE ? RoadOpt.TurnB : RoadOpt.TurnA)) opt |= RoadOpt.TurnA; if (f.Has(flipF ? RoadOpt.TurnA : RoadOpt.TurnB)) opt |= RoadOpt.TurnB;
        Drop(e); Drop(f); DropNode(n);
        var m = AddEdge(a, z, e.T, c, y, b, name, 0, opt); m.Cross = e.Cross.Select(q => flipE ? e.Length - q : q).Concat(f.Cross.Select(q => e.Length + (flipF ? f.Length - q : q))).OrderBy(q => q).ToArray(); m.Signs = e.Signs.Select(q => q with { S = flipE ? e.Length - q.S : q.S }).Concat(f.Signs.Select(q => q with { S = e.Length + (flipF ? f.Length - q.S : q.S) })).ToArray();
        m.Cars[0] = cars0; m.Cars[1] = cars1; Rename(a, e.Id, m.Id); Rename(z, f.Id, m.Id); Rename(z, e.Id, m.Id); Rename(a, f.Id, m.Id);
        return true;
    }

    public void ChangeType(RoadEdge e, RoadType t, bool flip)
    {
        var (y, b) = (e.Y, e.Bridge); var c = e.C; var a = e.A; var z = e.B;
        var opt = Allowed(t, e.Opt); if (t.TakesMergeLane != e.T.TakesMergeLane || flip && t.TakesMergeLane) opt &= ~(RoadOpt.TurnA | RoadOpt.TurnB); if (t.IsRamp != e.T.IsRamp || flip && t.IsRamp) opt &= ~MergeLane.Notes; /* turn lanes and merge lanes share their switches */
        if (flip) { opt = Turned(opt); c = c.Reversed(); (a, z) = (z, a); y = y.Reverse().ToArray(); b = b.Reverse().ToArray(); bool ta = (opt & RoadOpt.TurnA) != 0, tb = (opt & RoadOpt.TurnB) != 0; opt &= ~(RoadOpt.TurnA | RoadOpt.TurnB); if (ta) opt |= RoadOpt.TurnB; if (tb) opt |= RoadOpt.TurnA; }
        Drop(e);
        var m = AddEdge(a, z, t, c, y, b, e.Name, 0, opt); if (t.HasWalk && !t.IsPath) m.Cross = flip ? e.Cross.Select(q => e.Length - q).Reverse().ToArray() : e.Cross; m.Signs = flip ? e.Signs.Select(q => q with { S = e.Length - q.S }).ToArray() : e.Signs; if (flip || t.Fwd != e.T.Fwd || t.Back != e.T.Back) { Forget(a, e.Id); Forget(z, e.Id); } else { Rename(a, e.Id, m.Id); Rename(z, e.Id, m.Id); }
    }
    /// <summary>The same road under a new number: lanes joined to it by hand stay joined.</summary>
    public static void Rename(RoadNode n, int was, int now)
    {
        if (n.Links.Length == 0) return; n.Links = n.Links.Select(k => new LaneLink(k.From == was ? now : k.From, k.Lane, k.To == was ? now : k.To, k.Into)).ToArray(); if (n.Known != null && n.Known.Remove(was)) n.Known.Add(now); if (n.Wide != null && n.Wide.Remove(was, out int lanes)) n.Wide[now] = lanes; if (n.Own != null && n.Own.Remove(was)) n.Own.Add(now); /* or what the city joined itself would count as joined by hand from then on */
    }
    /// <summary>This road has other lanes now: what was joined to them starts over.</summary>
    static void Forget(RoadNode n, int id) { if (n.Links.Length > 0) n.Links = n.Links.Where(k => k.From != id && k.To != id).ToArray(); }
    public void SetLinks(RoadNode n, LaneLink[] links) { n.Links = links; n.Known = null; n.Own = null; _dirtyN.Add(n); foreach (var e in n.Edges) Touch(e); }
    /// <summary>Extras this kind of road can carry.</summary>
    public static RoadOpt Allowed(RoadType t, RoadOpt o)
    {
        if (t.IsRamp) return o & (RoadOpt.NoTrucks | MergeLane.Notes); if (!t.HasWalk || t.IsPath) return o & (t.TakesMergeLane ? RoadOpt.NoTrucks | RoadOpt.TurnA | RoadOpt.TurnB : RoadOpt.NoTrucks); if (t.Parking <= 0) o &= ~RoadOpt.NoParking; if (Math.Max(t.Fwd, t.Back) < 2) o &= ~RoadOpt.BusLane; if (!RushLane.Fits(t) || (o & RoadOpt.BusLane) != 0) o &= ~RoadOpt.RushLane; if (!t.CanPocket) o &= ~(RoadOpt.TurnA | RoadOpt.TurnB); if (t.OneWay || (o & RoadOpt.Tram) == 0 || (o & RoadOpt.OneRail) == RoadOpt.OneRail) o &= ~RoadOpt.OneRail; return o;
    }
    /// <summary>The same extras on a road that runs the other way round.</summary>
    public static RoadOpt Turned(RoadOpt o) => o & ~RoadOpt.OneRail | ((o & RoadOpt.TramFwd) != 0 ? RoadOpt.TramBack : 0) | ((o & RoadOpt.TramBack) != 0 ? RoadOpt.TramFwd : 0);
    public void SetCross(RoadEdge e, float[] at) { e.Cross = at; Touch(e); } public void SetSigns(RoadEdge e, RoadSign[] at) { e.Signs = at; Touch(e); }
    public void SetOpt(RoadEdge e, RoadOpt o) { e.Opt = Allowed(e.T, o); Touch(e); }
    /// <summary>Lights the city put up by itself, because the signs there could no longer cope.</summary>
    public const byte AutoLights = 10, SharedLights = 14 /* lights where opposite directions of a wide road have green together */;
    public void SetControl(RoadNode n, byte set) { n.Set = set; _dirtyN.Add(n); foreach (var e in n.Edges) Touch(e); }

    /// <summary>
    /// Lays out junctions for everything touched and tells listeners. Call once at the end of an edit.
    /// </summary>
    public void Commit()
    {
        if (_dirtyE.Count == 0 && _dirtyN.Count == 0 && _removed.Count == 0) return;
        using var _lapse = City.Lapse("edit commit, all"); Version++;
        var nodes = new HashSet<RoadNode>(_dirtyN);
        var level = new HashSet<RoadEdge>(); foreach (var n in nodes) if (_reshaped.Contains(n) && FlattenAt(n)) level.UnionWith(n.Edges); foreach (var e in level) Ease(e); _reshaped.Clear();
        foreach (var n in nodes) Layout(n);
        var edges = new HashSet<RoadEdge>(_dirtyE);
        foreach (var n in nodes) foreach (var e in n.Edges) edges.Add(e);
        foreach (var e in edges) { var (a, b) = (e.CutA, e.CutB); FixCuts(e); /* the far end may have got more or less room: it is drawn anew as well */ if (MathF.Abs(e.CutA - a) > 0.01f) nodes.Add(e.A); if (MathF.Abs(e.CutB - b) > 0.01f) nodes.Add(e.B); } foreach (var e in edges) { e.Tapers = MergeLane.Tapers(e); if (e.Signs.Length > 0) SettleSigns(e); } foreach (var n in nodes.Concat(edges.SelectMany(e => new[] { e.A, e.B })).Distinct()) if (n.Links.Length > 0 || n.Exits.Length > 0 || LaneRules.Spare(n) || !Parting.Old && Parting.At(n) is { Tells: true }) LaneRules.Settle(n); ByHand = nodes.Any(n => n.Exits.Length > 0) || ByHand && Nodes.Values.Any(n => n.Exits.Length > 0);
        var rect = _dirtyRect ?? new Rect2(); var removed = new HashSet<int>(_removed);
        LastGone = _gone.ToArray(); _gone.Clear(); _dirtyE.Clear(); _dirtyN.Clear(); _removed.Clear(); _dirtyRect = null; Places = _dirtyRects.Count == 0 ? new[] { rect } : Together(_dirtyRects); _dirtyRects.Clear();
        if (!_quiet) using (City.Lapse("edit all told")) Changed?.Invoke(edges, nodes, removed, rect);
    }

    static HashSet<(int, int, int)> Meets(RoadNode n) { var l = new HashSet<(int, int, int)>(); foreach (var e in n.Edges) { var d = e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length); l.Add(((int)MathF.Round(Mathf.RadToDeg(MathF.Atan2(d.Y, d.X)) / 2 + 180) % 180, (int)(e.T.Half * 10), (int)MathF.Round(n.Y * 50))); } return l; }
    /// <summary>Keeps the road level through a junction so its surface is flat. False when nothing had to change.</summary>
    static bool FlattenAt(RoadNode n)
    {
        if (n.Edges.Count == 0) return false;
        // Once is enough. A road that was only cut in two somewhere else, joined up again or painted differently still comes in as it did, and levelling
        // it once more would press it down a little each time, below the ground that was shaped to it. The same when one of the roads is gone.
        var now = Meets(n); bool same = n.Flat != null && now.IsSubsetOf(n.Flat); n.Flat = now; if (same) return false;
        int roads = n.Edges.Count(e => !e.T.IsPath);
        float wide = n.Edges.Max(e => e.T.Half) + 5f;
        // Where a ramp slips off a highway or on to it both simply follow the slope: a level spot there would be a bump, and each would have its own.
        // The same for two lanes that join (TwinLane): the highway gets wider there, was levelled a second time, and then too steep for the two lanes to stay beside it.
        Vector2 Out(RoadEdge e) => e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length); if (roads > 2 && n.Edges.All(e => !e.T.IsPath) && n.Edges.Any(e => e.T.Kind == RoadKind.Ramp || TwinLane.Is(n, e) || Parting.Aside(n, e)) && (n.Edges.Count(e => e.T.Kind != RoadKind.Ramp) == 2 || n.Edges.All(e => e.T.Merges)) && n.Edges.All(e => MathF.Abs(Out(e).Dot(Out(n.Edges[0]))) > 0.97f)) roads = 2;
        foreach (var e in n.Edges)
        {
            // A path joining a road never flattens the road, only itself.
            bool junction = roads == 0 ? n.Edges.Count > 2 : e.T.IsPath || roads > 2;
            bool atA = e.A == n; int cnt = e.Y.Length; e.Keep();
            float reach = Math.Min(wide, e.Length * 0.35f), fade = Math.Min(26f, e.Length * 0.3f);
            for (int i = 0; i < cnt; i++)
            {
                float s = e.Length * i / (cnt - 1); if (!atA) s = e.Length - s;
                float k = junction ? 1 - Mathf.SmoothStep(reach, reach + fade, s) : s < 0.01f ? 1 : 0;
                if (k > 0) e.Y[i] = Mathf.Lerp(e.Y[i], n.Y, k);
            }
        }
        return true;
    }
    /// <summary>
    /// Levelling a junction leaves the height it takes away to the few metres behind it, and those get as steep as a wall. This spreads it along the road, no further than it
    /// has to: both ends stay where they are, what is gentle enough already is left alone. False when the road was fine.
    /// </summary>
    public static bool Ease(RoadEdge e)
    {
        if (e.T.IsPath || e.T.IsRail || e.T.IsSubway || e.T.Fast) return false; var y = e.Y; int n = y.Length; float ds = e.Length / (n - 1), g = e.T.MaxGrade * 1.1f, most = 0; for (int i = 1; i < n; i++) most = Math.Max(most, MathF.Abs(y[i] - y[i - 1]) / ds); if (most < e.T.MaxGrade * 1.3f) return false;
        float Flat(RoadNode q) => q.Edges.Count(x => !x.T.IsPath) > 2 ? Math.Min(q.Edges.Max(x => x.T.Half) + 2, e.Length * 0.35f) : 0; float ra = Flat(e.A), rb = Flat(e.B), ya = y[0], yb = y[n - 1]; /* between two junctions of very different height the level part gives way first */ float need = MathF.Abs(yb - ya) / g; if (ra + rb > 0 && e.Length - ra - rb < need) { float k = Math.Clamp((e.Length - need) / (ra + rb), 0.35f, 1); ra *= k; rb *= k; } g = Math.Max(g, MathF.Abs(yb - ya) / Math.Max(1, e.Length - ra - rb) * 1.03f); if (g > most * 0.95f) return false;
        var o = new float[n]; for (int i = 0; i < n; i++) { float a = Math.Max(0, i * ds - ra) * g, b = Math.Max(0, e.Length - i * ds - rb) * g; o[i] = Math.Clamp(y[i], Math.Max(ya - a, yb - b), Math.Min(ya + a, yb + b)); }
        var up = (float[])o.Clone(); var down = (float[])o.Clone(); float lim = g * ds; for (int i = 1; i < n; i++) { up[i] = Math.Max(up[i], up[i - 1] - lim); down[i] = Math.Min(down[i], down[i - 1] + lim); } for (int i = n - 2; i >= 0; i--) { up[i] = Math.Max(up[i], up[i + 1] - lim); down[i] = Math.Min(down[i], down[i + 1] + lim); }
        for (int i = 0; i < n; i++) o[i] = (up[i] + down[i]) * 0.5f; for (int pass = 0; pass < 3; pass++) for (int i = 1; i < n - 1; i++) if (i * ds > ra && e.Length - i * ds > rb) o[i] = o[i] * 0.5f + (o[i - 1] + o[i + 1]) * 0.25f; o[0] = ya; o[n - 1] = yb; e.Keep(); Array.Copy(o, y, n); return true;
    }

    /// <summary>Eases every road that was left with a wall beside a junction, for cities from before that was looked after. fits: whether the road is still fine that way; if not it stays as it was.</summary>
    public List<RoadEdge> EaseAll(Func<RoadEdge, float[], bool> fits)
    {
        var l = new List<RoadEdge>(); foreach (var e in Edges.Values.ToArray()) { var was = (float[])e.Y.Clone(); if (!Ease(e)) continue; if (fits(e, was)) { Touch(e); l.Add(e); } else e.Y = was; } return l;
    }

    static void FixCuts(RoadEdge e)
    {
        var la = e.T.IsPath ? e.A.PathLegs : e.A.Legs; var lb = e.T.IsPath ? e.B.PathLegs : e.B.Legs;
        // Always from what both ends would like, never from what is left of an earlier squeeze: else the result would depend on the order of the steps, and undo or opening a city would change it.
        foreach (var l in la) if (l.E == e && l.AtStart) e.CutA = l.Want;
        foreach (var l in lb) if (l.E == e && !l.AtStart) e.CutB = l.Want;
        float sum = e.CutA + e.CutB, max = e.Length - 0.6f; if (sum > max) { float k = Math.Max(0, max) / sum; e.CutA *= k; e.CutB *= k; }
        for (int i = 0; i < la.Length; i++) if (la[i].E == e && la[i].AtStart) la[i].Cut = e.CutA;
        for (int i = 0; i < lb.Length; i++) if (lb[i].E == e && !lb[i].AtStart) lb[i].Cut = e.CutB;
    }

    /// <summary>Metres a junction takes from a road, from its middle: as far as the kerbs of the road that crosses it reach. cos: how slanted they cross, 0 at a right angle.</summary>
    public static float Takes(RoadType along, RoadType across, float cos)
    {
        float r = along.Fast || across.Fast ? 5 : Math.Max(along.WalkW, across.WalkW) + 1.5f; cos = Math.Min(MathF.Abs(cos), 0.85f); return (across.Asphalt + r + (along.Asphalt + r) * cos) / MathF.Sqrt(1 - cos * cos);
    }
    /// <summary>Metres a junction takes from this road of it, or 0 where the road just runs on or ends.</summary>
    public static float Takes(RoadNode n, RoadEdge e) { if (n.Legs.Length > 2) foreach (var l in n.Legs) if (l.E == e && l.AtStart == (e.A == n)) return l.Want; return 0; }
    /// <summary>Road that has to be left between two junctions, or they would lie in each other.</summary>
    public const float Apart = 1.5f;

    // ------------------------------------------------------------ junction layout

    public static void Layout(RoadNode n) { Arrange(n); for (int i = 0; i < n.Legs.Length; i++) n.Legs[i].Want = n.Legs[i].Cut; for (int i = 0; i < n.PathLegs.Length; i++) n.PathLegs[i].Want = n.PathLegs[i].Cut; }
    static void Arrange(RoadNode n)
    {
        var legs = new List<Leg>(); var paths = new List<Leg>();
        foreach (var e in n.Edges)
        {
            if (e.A == n) (e.T.IsPath ? paths : legs).Add(MakeLeg(e, true));
            if (e.B == n) (e.T.IsPath ? paths : legs).Add(MakeLeg(e, false));
        }
        if (legs.Count > 0 && legs[0].E.T.IsRail) { LayoutRails(n, legs); return; }
        paths.Sort((a, b) => a.Angle.CompareTo(b.Angle)); var P = paths.ToArray(); n.PathLegs = P;
        LayoutRoads(n, legs); n.Zebra = false;
        if (P.Length == 0) return;
        if (n.Legs.Length == 0) { LayoutPaths(n, P); return; }
        for (int i = 0; i < P.Length; i++) P[i].Cut = Clear(n, P[i]);
        n.Zebra = n.Legs.Length == 2 && !n.Legs.Any(l => l.E.T.Fast); 
    }

    /// <summary>How far along a path it leaves the footprint of the road it joins.</summary>
    static float Clear(RoadNode n, in Leg p)
    {
        float s = 0;
        for (; s < p.E.Length - 0.5f; s += 0.25f)
        {
            var q = p.At(s); bool inside = false;
            foreach (var l in n.Legs)
            {
                float es = l.E.C.Closest(q, out float d); bool end = l.AtStart ? es < 0.01f : es > l.E.Length - 0.01f;
                if (n.Shape == JunctionShape.DeadEnd && end)
                {
                    // Rounded end of a dead-end street.
                    var v = q - n.P; var od = -l.Dir(0); float a = v.Dot(od), b = v.Dot(Curve2.RightOf(od)), deep = Math.Min(4.2f, l.E.T.Asphalt * 0.7f) + l.E.T.WalkW, half = l.E.T.Half;
                    if (a * a / (deep * deep) + b * b / (half * half) < 1) inside = true;
                }
                else if (d < l.E.T.Half - 0.02f) inside = true;
            }
            if (!inside) break;
        }
        return s;
    }

    static void LayoutPaths(RoadNode n, Leg[] P)
    {
        int k = P.Length; n.Shape = k == 1 ? JunctionShape.DeadEnd : k == 2 ? JunctionShape.Through : JunctionShape.Junction;
        for (int i = 0; i < k; i++) { P[i].Gap = Mathf.PosMod(P[(i + 1) % k].Angle - P[i].Angle, MathF.Tau); if (k == 2 && i == 1) P[1].Gap = MathF.Tau - P[0].Gap; }
        if (k == 1 || (k == 2 && MathF.Abs(P[0].Gap - MathF.PI) < 0.05f)) return;
        n.Shape = JunctionShape.Junction;
        for (int i = 0; i < k; i++)
        {
            int j = (i + 1) % k; if (P[i].Gap > 2.85f) continue; float hi = P[i].E.T.Half, hj = P[j].E.T.Half;
            float si = 3, sj = 3; if (SolveCorner(P[i], P[j], hi, hj, out float a, out float b, out var f)) { si = Math.Min(a, 9); sj = Math.Min(b, 9); P[i].Fillet = f; P[i].HasFillet = true; }
            P[i].Cut = Math.Max(P[i].Cut, si); P[j].Cut = Math.Max(P[j].Cut, sj);
        }
    }

    /// <summary>Tracks run right up to the point where they meet, so switches need no surface of their own.</summary>
    static void LayoutRails(RoadNode n, List<Leg> legs) { legs.Sort((a, b) => a.Angle.CompareTo(b.Angle)); n.Legs = legs.ToArray(); n.PathLegs = Array.Empty<Leg>(); n.Zebra = false; n.Control = NodeControl.None; n.Shape = legs.Count == 1 ? JunctionShape.DeadEnd : JunctionShape.Through; }

    static void LayoutRoads(RoadNode n, List<Leg> legs)
    {
        if (legs.Count > 2)
            for (int i = 0; i < legs.Count; i++)
            {
                // Roads that leave in the same direction (ramps) sort by which way they curve away.
                var l = legs[i]; float s = Math.Min(20, l.E.Length * 0.5f);
                l.Angle += 0.05f * MathF.Atan2((l.At(s) - n.P).Dot(l.Right(0)), s); if (MathF.Abs(l.Angle) > MathF.PI) for (int j = 0; j < legs.Count; j++) if (j != i && MathF.Cos(legs[j].Angle - l.Angle) > 0.95f) { l.Angle -= MathF.CopySign(MathF.Tau, l.Angle); break; } /* two that come in from due west side by side lie on either side of the seam. One alone stays the first or last arm it always was: the signals go by that. */ legs[i] = l;
            }
        legs.Sort((a, b) => a.Angle.CompareTo(b.Angle));
        var L = legs.ToArray(); int k = L.Length;
        n.Legs = L;
        n.Shape = k switch { 0 or 1 => JunctionShape.DeadEnd, 2 => JunctionShape.Through, _ => JunctionShape.Junction };
        n.Control = NodeControl.None; n.Parted = 0;
        if (k == 1) { L[0].WalkCorner = n.P; return; }
        if (k == 0) return;

        for (int i = 0; i < k; i++)
        {
            int j = (i + 1) % k;
            float gap = Mathf.PosMod(L[j].Angle - L[i].Angle, MathF.Tau);
            if (k == 2 && i == 1) gap = MathF.Tau - L[0].Gap;
            L[i].Gap = gap;
        }

        if (k == 2)
        {
            float bend = MathF.Abs(L[0].Gap - MathF.PI);
            bool same = L[0].E.T == L[1].E.T;
            if (bend < 0.035f && same) { SetWalkCorners(n, L); return; }
            if (same)
            {
                n.Shape = JunctionShape.Bend;
                float apart = Math.Max(0.35f, MathF.PI - bend); /* a hairpin: the bend has to reach as far as the two arms lie in each other */
                float cut = Math.Min(Math.Max(L[0].E.T.Half * 2.2f + 6f, apart < 1.2f ? L[0].E.T.Half / MathF.Tan(apart / 2) + 1 : 0), Math.Min(L[0].E.Length, L[1].E.Length) * 0.45f);
                L[0].Cut = L[1].Cut = cut;
                SetWalkCorners(n, L); return;
            }
            n.Shape = JunctionShape.Taper;
            if (bend < 0.3f) { float ease = L[0].E.T.Fast || L[1].E.T.Fast ? 16 : 9; if (L[0].E.T.Merges && L[1].E.T.Merges) ease += 12 * Math.Abs(L[0].E.T.Fwd - L[1].E.T.Fwd); /* lanes of a freeway end slowly */ L[0].Cut = Math.Min(ease, L[0].E.Length * 0.4f); L[1].Cut = Math.Min(ease, L[1].E.Length * 0.4f); SetWalkCorners(n, L); return; }
        }

        for (int i = 0; i < k; i++)
        {
            int j = (i + 1) % k; float gap = L[i].Gap;
            if (gap > 2.85f) continue;
            var ti = L[i].E.T; var tj = L[j].E.T;
            float r = Math.Max(ti.WalkW, tj.WalkW) + 1.5f;
            if (ti.Fast || tj.Fast) r = 5f;
            L[i].Radius = r;
            bool ok = false; float si = 0, sj = 0;
            if (gap > 0.55f)
            {
                ok = SolveCorner(L[i], L[j], ti.Asphalt + r, tj.Asphalt + r, out si, out sj, out var f);
                if (ok) { L[i].Fillet = f; L[i].FilletSi = si; L[i].FilletSj = sj; L[i].HasFillet = true; }
            }
            if (!ok)
            {
                // Shallow angle: walk outwards until the two carriageways separate.
                n.Shape = JunctionShape.Merge;
                float max = Math.Min(L[i].E.Length, L[j].E.Length) * 0.92f, s = 6;
                for (; s < max; s += 1f)
                {
                    var p = L[i].Off(s, ti.Asphalt);
                    L[j].E.C.Closest(p, out float d);
                    float side = (p - L[j].At(s)).Dot(L[j].Right(s));
                    if (d > tj.Asphalt + 0.6f && side < 0) break;
                }
                // A street that leaves the end of a wider one at a slight angle does not part from it: the walkway goes on around that corner. The bend has to begin far enough back to go around the end of the wide one.
                L[i].Blunt = k > 2 && gap >= MathF.PI / 2 && ti.HasWalk && tj.HasWalk; if (L[i].Blunt) s = Math.Max(s, Math.Min(max, Math.Max(9, Math.Max(ti.Half, tj.Half) * 1.6f * MathF.Tan((MathF.PI - gap) / 2))));
                si = sj = s; L[i].HasFillet = false;
            }
            L[i].Cut = Math.Max(L[i].Cut, si); L[j].Cut = Math.Max(L[j].Cut, sj);
        }
        for (int i = 0; i < k; i++) L[i].Cut = Math.Max(L[i].Cut, 1.5f); if (k == 3 && n.Shape == JunctionShape.Merge) for (int i = 0; i < k; i++) if (Narrows(L, i) is > 0.5f and var less) L[i].Cut = Math.Max(L[i].Cut, Math.Min(16 + 4 * less, L[i].E.Length * 0.4f));
        // A wide road that goes on as a narrow one at a blunt angle: the kerbs on the inside meet behind the end of the wide one, so no round corner fits. Those two don't part, they are one road that narrows in a bend. (Ramps and one-way highways keep their own rules.)
        float blunt = k == 2 ? Math.Min(L[0].Gap, L[1].Gap) : 0; bool soft = n.Shape == JunctionShape.Merge && blunt >= MathF.PI / 2 && !L[0].E.T.Merges && !L[1].E.T.Merges;
        if (soft) { n.Shape = JunctionShape.Taper; n.Parted = Math.Max(L[0].Cut, L[1].Cut); /* long enough that the inner edge never folds over */ float ease = Math.Max(L[0].E.T.Fast || L[1].E.T.Fast ? 16 : 9, Math.Max(L[0].E.T.Half, L[1].E.T.Half) * 1.25f * MathF.Tan((MathF.PI - blunt) / 2)); for (int i = 0; i < 2; i++) L[i].Cut = Math.Min(ease, L[i].E.Length * 0.4f); }
        SetWalkCorners(n, L);
        if (soft && RoadBlend.Of(n) is { } over) { float w = (L[0].E.T.WalkOffset + L[1].E.T.WalkOffset) * 0.5f; L[0].WalkCorner = over.At(0.5f, -w).p; L[1].WalkCorner = over.At(0.5f, w).p; }

        n.MainA = n.MainB = -1; if (k >= 3) (n.MainA, n.MainB) = Through(L);
        if (k >= 3 && n.MainA >= 0)
        {
            // Which direction of the main road each of the others lies beside: 0 for the one from A to B.
            var d = L[n.MainB].Dir(0); n.SideOf = new byte[k]; for (int i = 0; i < k; i++) n.SideOf[i] = (byte)(d.Cross(L[i].Dir(Math.Min(6, L[i].E.Length * 0.5f))) > 0 ? 0 : 1);
            // Ramps can only ever join a two-way road on its right-hand side.
            bool two = !L[n.MainA].E.T.OneWay, ramps = false, all = true; for (int i = 0; i < k; i++) if (i != n.MainA && i != n.MainB) { ramps |= L[i].E.T.Merges; all &= L[i].E.T.Merges; }
            if (two && (ramps && all || n.Set == 1 + (int)NodeControl.RightOnly && !ramps)) { n.Control = NodeControl.RightOnly; SetCrossings(n, L); return; }
        }
        if (k >= 3 && n.Shape == JunctionShape.Junction)
        {
            int big = 0, med = 0;
            foreach (var l in L) { if (l.E.T.Rank >= 3) big++; else if (l.E.T.Rank == 2) med++; }
            bool ring = false; for (int i = 0; i < k; i++) for (int j = i + 1; j < k; j++) ring |= L[i].E.T.OneWay && L[j].E.T.OneWay && L[i].E.C.IsArc && L[j].E.C.IsArc && L[i].E.C.C.DistanceTo(L[j].E.C.C) < 0.6f;
            // A street across a freeway on the level: nobody could tell who goes first, so there are signals.
            bool level = L.Any(l => l.E.T.Merges && l.E.T.TakesMergeLane) && L.Any(l => !l.E.T.Fast && !l.E.T.IsPath); if (level) n.Control = n.Set is > 0 and <= 1 + (int)NodeControl.AllStop ? (NodeControl)(n.Set - 1) : NodeControl.Signals;
            else if (!L.Any(l => l.E.T.Merges) && !ring) n.Control = n.Set is AutoLights or SharedLights ? NodeControl.Signals : n.Set is > 0 and <= 1 + (int)NodeControl.AllStop ? (NodeControl)(n.Set - 1) : big > 0 && !(L.Any(l => l.E.T.Kind == RoadKind.Highway1) && big <= 2) || med >= 3 ? NodeControl.Signals : NodeControl.Stop;
        }
        SetCrossings(n, L);
    }

    /// <summary>A two-way highway that goes on as two one-way roads side by side, each in its own half (Halves.cs): by how much it is wider than the two of them, on either side. 0 for every other arm.</summary>
    public static float Narrows(Leg[] L, int i)
    {
        if (L.Length != 3 || L[i].E.T.OneWay || !L[i].E.T.Fast) return 0; float w = 0; for (int j = 0; j < 3; j++) { if (j == i) continue; var o = L[j]; if (!o.E.T.OneWay || !o.E.T.Fast) return 0; float off = MathF.Abs((o.At(0) - L[i].At(0)).Dot(L[i].Right(0))); if (off < 1) return 0; w = Math.Max(w, off + o.E.T.Asphalt); } return L[i].E.T.Asphalt - w;
    }
    /// <summary>The two arms that make one straight road of a single kind, the biggest if there are several.</summary>
    static (int a, int b) Through(Leg[] L)
    {
        int ba = -1, bb = -1; float best = 0; for (int i = 0; i < L.Length; i++) for (int j = i + 1; j < L.Length; j++) { if (L[i].E.T.Half != L[j].E.T.Half || L[i].E.T.Divided != L[j].E.T.Divided || L[i].E.T.OneWay != L[j].E.T.OneWay || L[i].E.T.Merges) continue; float d = -L[i].Dir(0).Dot(L[j].Dir(0)); if (d < 0.93f) continue; d += L[i].E.T.Rank; if (d > best) { best = d; ba = i; bb = j; } }
        return (ba, bb);
    }
    /// <summary>Whether this junction could be made right turns only.</summary>
    public static bool CanBeRightOnly(RoadNode n) => n.Legs.Length > 2 && n.MainA >= 0 && !n.Legs[n.MainA].E.T.OneWay;

    /// <summary>Who has to stop, and where people cross.</summary>
    static void SetCrossings(RoadNode n, Leg[] L)
    {
        int k = L.Length;
        for (int i = 0; i < k; i++)
        {
            float a = (L[(i + k - 1) % k].WalkCorner - n.P).Dot(L[i].Dir(0)), b = (L[i].WalkCorner - n.P).Dot(L[i].Dir(0));
            L[i].CrossS = Math.Clamp(Math.Max(a, b), 1f, Math.Max(1f, L[i].Cut));
        }
        if (n.Control == NodeControl.None) return;
        if (n.Control == NodeControl.RightOnly) { for (int i = 0; i < k; i++) if (i != n.MainA && i != n.MainB && !L[i].E.T.Merges) { L[i].Stop = true; L[i].Crosswalk = L[i].E.T.HasWalk; } return; }
        // The through road of a junction keeps its right of way unless every road is equal and there are four arms.
        int m1 = -1, m2 = -1; float best = -0.9f;
        for (int i = 0; i < k; i++) for (int j = i + 1; j < k; j++)
        {
            float d = L[i].Dir(0).Dot(L[j].Dir(0)) - 0.2f * (L[i].E.T.Rank + L[j].E.T.Rank);
            if (L[i].Dir(0).Dot(L[j].Dir(0)) < -0.9f && d < best) { best = d; m1 = i; m2 = j; }
        }
        bool equal = L.All(l => l.E.T.Rank == L[0].E.T.Rank) && k >= 4 || n.Control == NodeControl.AllStop;
        for (int i = 0; i < k; i++)
        {
            bool main = !equal && (i == m1 || i == m2);
            L[i].Stop = n.Control == NodeControl.Signals || !main;
            // On roads and bigger people may only cross at a junction, so every arm there gets its crosswalk.
            L[i].Crosswalk = L[i].E.T.HasWalk && (L[i].Stop || L[i].E.T.Rank >= 2);
        }
    }

    static Leg MakeLeg(RoadEdge e, bool atStart)
    {
        var l = new Leg { E = e, AtStart = atStart };
        var d = l.Dir(0); l.Angle = MathF.Atan2(d.Y, d.X);
        return l;
    }

    /// <summary>Point at offset oi to the right of leg i and oj to the left of leg j, with distances along both.</summary>
    public static bool SolveCorner(in Leg li, in Leg lj, float oi, float oj, out float si, out float sj, out Vector2 p)
    {
        si = sj = 0; p = default;
        for (int it = 0; it < 7; it++)
        {
            float ci = Math.Clamp(si, 0, li.E.Length), cj = Math.Clamp(sj, 0, lj.E.Length);
            var ti = li.Dir(ci); var tj = lj.Dir(cj);
            var a = li.At(ci) + ti * (si - ci) + Curve2.RightOf(ti) * oi;
            var b = lj.At(cj) + tj * (sj - cj) - Curve2.RightOf(tj) * oj;
            var w = b - a; float den = ti.X * tj.Y - ti.Y * tj.X;
            if (MathF.Abs(den) < 0.05f) return false;
            float da = (w.X * tj.Y - w.Y * tj.X) / den, db = (w.X * ti.Y - w.Y * ti.X) / den;
            si += da; sj += db; p = a + ti * da;
            if (MathF.Abs(da) + MathF.Abs(db) < 0.01f) break;
        }
        return si > -0.01f && sj > -0.01f && si < Math.Min(li.E.Length, 90) && sj < Math.Min(lj.E.Length, 90);
    }

    /// <summary>The middle of the curve that RoadMesher.Corner draws w metres behind the kerbs, from the right side of one arm to the left side of the next.</summary>
    static Vector2 Bent(in Leg a, in Leg b, float w) { var u = a.Off(a.Cut, a.E.T.Asphalt + Math.Min(w, a.E.T.WalkW)); var v = b.Off(b.Cut, -b.E.T.Asphalt - Math.Min(w, b.E.T.WalkW)); return (u + v) * 0.5f - (a.Dir(a.Cut) + b.Dir(b.Cut)) * (u.DistanceTo(v) * 0.38f * 0.375f); }
    static void SetWalkCorners(RoadNode n, Leg[] L)
    {
        for (int i = 0; i < L.Length; i++)
        {
            int j = (i + 1) % L.Length;
            float wi = L[i].E.T.WalkOffset, wj = L[j].E.T.WalkOffset; if (Nose(n, L[i], L[j]))
            {
                // Around the tip, in the middle of the walkway there (RoadMesher.Corner bends it the same way).
                var a = L[i]; var b = L[j]; Vector2 Mid(float w) => Bent(a, b, w);
                L[i].WalkCorner = (Mid(0) + Mid(a.Off(a.Cut, a.E.T.Asphalt).DistanceTo(b.Off(b.Cut, -b.E.T.Asphalt)) * 0.5f)) * 0.5f; continue;
            }
            // Where no round kerb fits, the walkway goes over from one street to the other in a soft bend: its middle there.
            if (!L[i].HasFillet && L[i].E.T.HasWalk && L[j].E.T.HasWalk && (n.Soft || L[i].Blunt || n.Shape == JunctionShape.Merge && L[i].Gap >= 2.85f)) { L[i].WalkCorner = (Bent(L[i], L[j], 0) + Bent(L[i], L[j], 1e4f)) * 0.5f; continue; }
            if (L[i].HasFillet && n.Shape == JunctionShape.Merge && L[i].E.T.HasWalk && L[j].E.T.HasWalk && SolveCorner(L[i], L[j], L[i].E.T.Half, L[j].E.T.Half, out _, out _, out var back)) { var u = (back - L[i].Fillet).Normalized(); L[i].WalkCorner = (L[i].Fillet + u * L[i].Radius + back) * 0.5f; continue; } /* halfway between the round kerb and the corner of the lots */
            if (L[i].Gap < 2.85f && SolveCorner(L[i], L[j], wi, wj, out _, out _, out var p)) { L[i].WalkCorner = p; continue; }
            var dir = L[i].Right(0) - L[j].Right(0);
            dir = dir.LengthSquared() < 0.01f ? L[i].Right(0) : dir.Normalized();
            float half = Mathf.Clamp(MathF.Cos((L[i].Gap - MathF.PI) * 0.5f), 0.5f, 1);
            var mid = L[i].E.T.HasWalk && L[j].E.T.HasWalk ? (L[i].At(0) + L[j].At(0)) * 0.5f : n.P; /* a one-way road may begin beside the point, in its own half of a wide road */ L[i].WalkCorner = mid + dir * ((wi + wj) * 0.5f / half);
        }
    }
    /// <summary>The tip between two one-way streets that part here, one leaving where the other arrives, as at a diverging diamond: their walkways come together in it. a comes before b around the junction.</summary>
    public static bool Nose(RoadNode n, in Leg a, in Leg b) => n.Shape == JunctionShape.Merge && n.Legs.Length > 2 && a.Gap < 2.85f && !a.HasFillet && !a.Blunt && a.AtStart != b.AtStart && a.E != b.E && a.E.T.OneWay && b.E.T.OneWay && a.E.T.HasWalk && b.E.T.HasWalk;

    // ------------------------------------------------------------ snapshots (undo and saves)

    public sealed class Snapshot
    {
        public List<(int id, Vector2 p, float y, byte set, LaneLink[] links)> Nodes = new();
        public List<(int id, int a, int b, byte kind, Curve2 c, float[] y, bool[] br, string name, ushort opt, float[] cross, RoadSign[] signs)> Edges = new();
        public int NextNode, NextEdge;
    }

    public Snapshot Take()
    {
        var s = new Snapshot { NextNode = _nextNode, NextEdge = _nextEdge };
        foreach (var n in Nodes.Values) s.Nodes.Add((n.Id, n.P, n.Y, n.Set, n.Links));
        foreach (var e in Edges.Values) s.Edges.Add((e.Id, e.A.Id, e.B.Id, (byte)e.T.Kind, e.C, (float[])e.Y.Clone(), (bool[])e.Bridge.Clone(), e.Name, (ushort)e.Opt, e.Cross, e.Signs));
        return s;
    }

    /// <summary>Goes back to a snapshot, touching only what differs.</summary>
    public void Restore(Snapshot s)
    {
        var want = new Dictionary<int, (int id, int a, int b, byte kind, Curve2 c, float[] y, bool[] br, string name, ushort opt, float[] cross, RoadSign[] signs)>();
        foreach (var e in s.Edges) want[e.id] = e;
        foreach (var e in Edges.Values.ToArray())
            if (!want.TryGetValue(e.Id, out var w) || w.kind != (byte)e.T.Kind || w.a != e.A.Id || w.b != e.B.Id) Drop(e);
        var keep = new HashSet<int>(); foreach (var n in s.Nodes) keep.Add(n.id);
        foreach (var n in Nodes.Values.ToArray()) if (!keep.Contains(n.Id)) DropNode(n);
        foreach (var n in s.Nodes)
        {
            if (Nodes.TryGetValue(n.id, out var old)) { if (old.Set != n.set && !(old.Set == AutoLights && n.set == 0)) SetControl(old, n.set); /* lights the city put up since then stay */ if (old.Y != n.y) { old.Y = n.y; _dirtyN.Add(old); } if (!old.Links.AsSpan().SequenceEqual(n.links)) SetLinks(old, n.links); old.Known = null; }
            else { var made = AddNode(n.p, n.y, n.id); made.Set = n.set; made.Links = n.links; }
        }
        foreach (var w in s.Edges)
        {
            if (Edges.TryGetValue(w.id, out var e)) { if ((ushort)e.Opt != w.opt) { e.Opt = (RoadOpt)w.opt; Touch(e); } if (!e.Cross.AsSpan().SequenceEqual(w.cross)) SetCross(e, w.cross); if (!e.Signs.AsSpan().SequenceEqual(w.signs)) SetSigns(e, w.signs); if (!e.Y.AsSpan().SequenceEqual(w.y)) { e.Y = (float[])w.y.Clone(); e.Bridge = (bool[])w.br.Clone(); Touch(e); } }
            else { var made = AddEdge(Nodes[w.a], Nodes[w.b], RoadType.All[w.kind], w.c, (float[])w.y.Clone(), (bool[])w.br.Clone(), w.name, w.id, (RoadOpt)w.opt); made.Cross = w.cross; made.Signs = w.signs; }
        }
        _nextNode = Math.Max(_nextNode, s.NextNode); _nextEdge = Math.Max(_nextEdge, s.NextEdge);
        _reshaped.Clear(); /* the heights in a snapshot are final */ foreach (var n in Nodes.Values) n.Flat = Meets(n); Commit();
    }
}
