using Godot;

namespace CityGame;

// Shared between the transit simulation and whatever draws trains, monorails and streetcars.

public enum RailKind : byte { TrainEngine, TrainCoach, TrainTail, MonoHead, MonoMid, MonoTail, TramHead, TramMid, TramTail, Count }

/// <summary>One visible rail car this frame. Position is on top of the running surface (rail head, or top of the monorail beam) under the middle of the car.</summary>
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
    public static readonly float[] Length = { 20f, 22f, 22f, 13f, 12f, 13f, 10.5f, 9f, 10.5f };
    /// <summary>Distance between the two tracks or beams of a double line, centre to centre.</summary>
    public const float TrainGap = 4.4f, MonoGap = 4.6f, TramGap = 0;
    /// <summary>Rail head above the track bed, and top of a monorail beam above the ground at a station.</summary>
    public const float RailTop = 0.42f, BeamTop = 7.5f;
}
