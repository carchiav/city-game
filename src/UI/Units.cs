using System;
using System.Text.RegularExpressions;

namespace CityGame;

/// <summary>Everything the player reads as a length, a speed, an amount of water or a weight goes through here. The game itself always counts in metres.</summary>
public static class Units
{
    /// <summary>Feet and miles unless the player asks for metres.</summary>
    public static bool Metric;
    static float Tidy(float x) => x >= 1000 ? MathF.Round(x / 10) * 10 : x >= 200 ? MathF.Round(x / 5) * 5 : MathF.Round(x);
    /// <summary>A distance on the ground.</summary>
    public static string Len(float m) { if (Metric) return m >= 1000 ? $"{m / 1000:0.0} km" : $"{Tidy(m):0} m"; float ft = m * 3.28084f; return ft >= 2640 ? $"{m / 1609.34f:0.0} mi" : $"{Tidy(ft):0} ft"; }
    /// <summary>A height or a small size, where every foot counts.</summary>
    public static string Size(float m) => Metric ? $"{m:0.#} m" : $"{m * 3.28084f:0} ft";
    /// <summary>Two sides of a plot.</summary>
    public static string Size(float w, float d) => Metric ? $"{w:0} x {d:0} m" : $"{w * 3.28084f:0} x {d * 3.28084f:0} ft";
    /// <summary>A height the player sets in meters, whatever units the rest is in.</summary>
    public static string Meters(float m) => Metric ? $"{m:0} m" : $"{m:0} m ({m * 3.28084f:0} ft)";
    public static string Speed(float kmh) => Metric ? $"{MathF.Round(kmh / 5) * 5:0} km/h" : $"{MathF.Round(kmh * 0.62137f / 5) * 5:0} mph";
    /// <summary>What a stretch of road costs.</summary>
    public static string Price(double perMetre) => Metric ? $"{City.Usd(perMetre * 100)} / 100 m" : $"{City.Usd(perMetre * 30.48)} / 100 ft";
    /// <summary>Water, from thousands of cubic metres.</summary>
    public static string Water(float k) => Metric ? $"{k:0} thousand m\u00B3" : $"{k * 0.264172f:0.0} million gallons";
    public static string Water(float a, float b) => Metric ? $"{a:0} of {b:0} thousand m\u00B3" : $"{a * 0.264172f:0.0} of {b * 0.264172f:0.0} million gallons";
    public static string Mass(float t) => Metric ? $"{t:N0} tonnes" : $"{t * 1.10231f:N0} tons";
    public static string Mass(float a, float b) => Metric ? $"{a:N0} of {b:N0} tonnes" : $"{a * 1.10231f:N0} of {b * 1.10231f:N0} tons";
    /// <summary>Homes on a piece of land, from homes and square metres.</summary>
    public static string Density(float homes, float m2) => Metric ? $"{homes / m2 * 10000:0} a hectare" : $"{homes / m2 * 4046.86f:0} an acre";
    /// <summary>Fills in sizes written into longer texts: [80m] is a length and [5-15/ac] is homes an acre.</summary>
    public static string Fill(string s) => s == null || !s.Contains('[') ? s : Regex.Replace(Regex.Replace(s, @"\[(\d+)m\]", m => Len(float.Parse(m.Groups[1].Value))), @"\[(\d+)-(\d+)/ac\]", m => { float a = float.Parse(m.Groups[1].Value), b = float.Parse(m.Groups[2].Value); return Metric ? $"{MathF.Round(a * 2.471f / 5) * 5:0} to {MathF.Round(b * 2.471f / 5) * 5:0} homes a hectare" : $"{a:0} to {b:0} homes an acre"; });
}
