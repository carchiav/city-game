using System;
using Godot;

namespace CityGame;

/// <summary>Size in metres. WheelRadius turns Odometer into wheel roll; lamp values place the night glow.</summary>
public readonly record struct VehicleInfo(float Length, float Width, float Height, float Wheelbase, float WheelRadius, float HeadY, float TailY, float LampX);

public partial class VehicleRenderer
{
    // In VehicleKind order: Sedan, Hatchback, Suv, Pickup, Van, Taxi, Police, BoxTruck, SemiTruck, Bus, GarbageTruck, Ambulance, FireEngine, SportsCar.
    static readonly VehicleInfo[] Infos =
    {
        new(4.75f, 1.84f, 1.45f, 2.80f, 0.342f, 0.72f, 0.90f, 0.70f),
        new(4.28f, 1.79f, 1.49f, 2.66f, 0.332f, 0.74f, 0.92f, 0.68f),
        new(4.70f, 1.90f, 1.75f, 2.76f, 0.385f, 0.92f, 1.04f, 0.72f),
        new(5.75f, 2.00f, 1.93f, 3.60f, 0.415f, 1.00f, 1.05f, 0.80f),
        new(5.55f, 2.03f, 2.35f, 3.45f, 0.352f, 0.94f, 1.10f, 0.80f),
        new(4.75f, 1.84f, 1.62f, 2.80f, 0.342f, 0.72f, 0.90f, 0.70f),
        new(4.75f, 1.84f, 1.60f, 2.80f, 0.342f, 0.72f, 0.90f, 0.70f),
        new(8.00f, 2.45f, 3.45f, 4.60f, 0.420f, 0.80f, 0.95f, 0.90f),
        new(16.4f, 2.55f, 4.00f, 3.80f, 0.500f, 0.85f, 1.05f, 0.95f),
        new(12.0f, 2.55f, 3.10f, 6.00f, 0.480f, 0.75f, 1.10f, 0.98f),
        new(8.90f, 2.50f, 3.45f, 4.70f, 0.500f, 0.90f, 1.15f, 0.95f),
        new(6.55f, 2.20f, 2.98f, 3.80f, 0.352f, 0.90f, 1.05f, 0.82f),
        new(9.40f, 2.50f, 3.20f, 5.00f, 0.530f, 0.95f, 1.15f, 0.95f),
        new(4.48f, 1.94f, 1.27f, 2.62f, 0.352f, 0.61f, 0.80f, 0.74f),
    };
    public static VehicleInfo Info(VehicleKind k) => Infos[(int)k];

    // Linear colour, metallic share, how often it is seen (per mille).
    static readonly (Color c, int share)[] Paints =
    {
        (new(0.70f, 0.70f, 0.69f, 0.0f), 175), (new(0.62f, 0.61f, 0.575f, 0.6f), 75),   // white, pearl white
        (new(0.006f, 0.006f, 0.007f, 0.2f), 130), (new(0.014f, 0.015f, 0.018f, 0.8f), 70), // black, black metallic
        (new(0.055f, 0.058f, 0.063f, 0.9f), 120), (new(0.115f, 0.118f, 0.12f, 0.9f), 80), (new(0.21f, 0.215f, 0.22f, 0.0f), 35), // greys, flat grey
        (new(0.42f, 0.43f, 0.44f, 1.0f), 115),                                          // silver
        (new(0.012f, 0.040f, 0.135f, 0.9f), 50), (new(0.008f, 0.017f, 0.050f, 0.9f), 30), (new(0.07f, 0.17f, 0.32f, 0.9f), 15), // blues
        (new(0.30f, 0.008f, 0.010f, 0.6f), 40), (new(0.105f, 0.008f, 0.012f, 0.8f), 20), // reds
        (new(0.014f, 0.045f, 0.028f, 0.8f), 12), (new(0.085f, 0.105f, 0.065f, 0.4f), 10), // greens
        (new(0.40f, 0.33f, 0.235f, 0.7f), 13), (new(0.095f, 0.060f, 0.035f, 0.8f), 6), (new(0.48f, 0.105f, 0.012f, 0.6f), 4), // beige, brown, orange
    };
    public static int PaintCount => Paints.Length;
    public static int RandomPaint(Random r)
    {
        int n = r.Next(1000); for (int i = 0; i < Paints.Length; i++) { n -= Paints[i].share; if (n < 0) return i; }
        return 0;
    }
}


