using Godot;

namespace CityGame;

/// <summary>Short names for the test scenes: --city hm means hm.city in the folder of the environment variable QA_CITIES, --out x means a folder x in QA_SHOTS. Whole paths work too.</summary>
public static class Qa
{
    static string In(string s, string folder, string end) => s == "" || s.Contains('/') || s.Contains('\\') || System.Environment.GetEnvironmentVariable(folder) is not { Length: > 0 } d ? s : System.IO.Path.Combine(d, s + end);
    public static string City => In(ShotRig.Arg("city", ""), "QA_CITIES", ".city");
    /// <summary>Saves a city and opens it again, in memory: the folder with the player's saves is never touched.</summary>
    public static City Again(City c) => SaveGame.Grow(c, System.Array.Empty<(int, int)>())();
    public static string Out(string none = "") => ProjectSettings.GlobalizePath(In(ShotRig.Arg("out", none), "QA_SHOTS", ""));
}

public sealed partial class City
{
    /// <summary>Test helper: whether this ground touches a road, as the growing of lots asks it.</summary>
    public bool QaThrough(Vector2[] q) => RoadThrough(q);
}
