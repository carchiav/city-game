using Godot;

namespace CityGame;

// Shared between the transit simulation and whatever draws trains, subways and streetcars.

public enum RailKind : byte { TrainEngine, TrainCoach, TrainTail, SubwayHead, SubwayMid, SubwayTail, TramHead, TramMid, TramTail, Count }

/// <summary>One visible rail car this frame. Position is on top of the rails under the middle of the car.</summary>
public struct RailCar
{
    public Vector3 Pos;
    /// <summary>Unit vector the car points along, slope included. Tail cars point the same way as the rest of the train.</summary>
    public Vector3 Dir;
    public RailKind Kind;
    /// <summary>Line colour, 0 to 7.</summary>
    public byte Paint;
    /// <summary>0 closed, 1 fully open, on the side given by DoorSide (+1 right of travel, -1 left, 0 both).</summary>
    public float Doors; public sbyte DoorSide;
    /// <summary>Share of seats taken, for people behind the windows.</summary>
    public float Full;
}

/// <summary>Sizes the simulation needs to space cars and stop them at platforms. Metres.</summary>
public static class RailSizes
{
    /// <summary>Length over couplers of each kind, in RailKind order.</summary>
    public static readonly float[] Length = { 20f, 22f, 22f, 16f, 16f, 16f, 10.5f, 9f, 10.5f };
    /// <summary>Distance between the two tracks of a double line, centre to centre.</summary>
    public const float TrainGap = 4.4f, SubwayGap = 3.6f, TramGap = 0;
    /// <summary>Rail head above the track bed.</summary>
    public const float RailTop = 0.42f;
}
