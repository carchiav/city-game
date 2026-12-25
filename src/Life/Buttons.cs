using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The light at a crosswalk between two junctions. It is green for cars until somebody on foot wants to cross. Cars keep at least Keep seconds of green, so people gather and cross
/// together, but nobody waits longer than Keep + Amber. When no car is near, the light turns sooner. What that costs drivers and walkers counts everywhere (City.Pushed), seen or not.
/// </summary>
public partial class Life
{
    public const float Keep = 30, Amber = 3, StepOut = 7;
    /// <summary>State: 0 green for cars, 1 yellow, 2 people may start, 3 people finish.</summary>
    sealed class Button { public int State; public float Since = 99, Wait = -1, Over; }
    readonly Dictionary<(int edge, int mark), Button> _buttons = new(); readonly List<(int, int)> _gone = new();
    /// <summary>For the picture: road, metres from its start in tenths, and 2 green, 1 yellow, 0 red.</summary>
    public Action<int, int, int> LightChanged;
    /// <summary>For tests: 0 green for cars, 1 yellow, 2 people may start, 3 people finish.</summary>
    public int ButtonAt(int edge, float s) => _buttons.TryGetValue((edge, (int)(s * 10)), out var b) ? b.State : 0;

    /// <summary>How long people need for the whole road.</summary>
    public static float OverTime(RoadEdge e) => e.T.Asphalt * 2 / 1.25f;
    Button Press(int edge, int mark) { if (!_buttons.TryGetValue((edge, mark), out var b)) _buttons[(edge, mark)] = b = new(); if (b.Wait < 0) b.Wait = 0; return b; }

    void StepButtons(float dt)
    {
        foreach (var ((id, mark), b) in _buttons)
        {
            if (!_c.Net.Edges.TryGetValue(id, out var e) || !e.CrossNear(mark / 10f, 0.3f)) { _gone.Add((id, mark)); continue; }
            b.Since += dt; int was = b.State; if (b.Wait >= 0) b.Wait += dt;
            if (b.State == 0) { if (b.Wait > 1.5f && (b.Since > Keep || b.Since > 8 && !Coming(e, mark / 10f))) Turn(1); else if (b.Wait < 0 && b.Since > 90) _gone.Add((id, mark)); }
            else if (b.State == 1) { if (b.Since > Amber) Turn(2); }
            else if (b.State == 2) { if (b.Since > StepOut) { b.Wait = -1; Turn(3); } }
            else if (b.Since > OverTime(e) - 1 && (b.Since > OverTime(e) + 12 || !_crossers.TryGetValue(id, out var feet) || !feet.Any(q => MathF.Abs(q.s - mark / 10f) < 0.5f))) Turn(0);
            void Turn(int to) { b.State = to; b.Since = 0; }
            if ((was is 0 ? 2 : was is 1 ? 1 : 0) != (b.State is 0 ? 2 : b.State is 1 ? 1 : 0)) LightChanged?.Invoke(id, mark, b.State is 0 ? 2 : b.State is 1 ? 1 : 0);
        }
        foreach (var k in _gone) _buttons.Remove(k); _gone.Clear();
    }
    /// <summary>Whether a car will be at the crosswalk within the next few seconds.</summary>
    bool Coming(RoadEdge e, float s) { for (int w = 0; w < 2; w++) for (int ln = -1; ln < e.T.Lanes(w); ln++) foreach (var v in Queue(e.Id, w, ln)) { float d = (w == 0 ? s : e.Length - s) - v.Nose; if (d > -v.Len && d < 12 + v.V * 5) return true; } return false; }

    /// <summary>People may step out while their light is on and no car still stands or rolls over the crosswalk.</summary>
    bool Allowed(RoadEdge e, int mark)
    {
        if (Press(e.Id, mark).State != 2) return false; float s = mark / 10f; for (int w = 0; w < 2; w++) for (int ln = -1; ln < e.T.Lanes(w); ln++) foreach (var v in Queue(e.Id, w, ln)) { float d = (w == 0 ? s : e.Length - s) - v.Nose; if (d > -v.Len - 1.5f && d < 1 || d >= 1 && v.V * v.V / 9 > d - 1) return false; } return true;
    }
    /// <summary>Metres a car has left to the stop line of a red light at a crosswalk, or a large number.</summary>
    float RedAhead(Car v, RoadEdge e)
    {
        float best = 1e9f; if (v.Urgent || _buttons.Count == 0) return best; foreach (float c in e.Cross) { int st = ButtonAt(e.Id, c); if (st == 0) continue; float g = (v.Way == 0 ? c : e.Length - c) - StopAt - v.Nose; if (g < -1.2f || v.V * v.V / (st == 1 ? 6 : 11) > g + 0.5f && v.V > 1.5f) continue; /* too late to stop */ best = Math.Min(best, Math.Max(0.1f, g)); } return best;
    }
    public const float StopAt = 4.2f;
}

public partial class City
{
    /// <summary>
    /// How a crosswalk light treats traffic: seconds each car loses on average, the share of the hour cars have red, and seconds somebody on foot waits. More people means more rounds,
    /// up to one after another; from the people the equations send along this road, so it is the same whether anybody looks or not.
    /// </summary>
    public static (float car, float red, float walk) Pushed(RoadEdge e)
    {
        if (e.Cross.Length == 0) return default; float over = Life.OverTime(e), red = Life.StepOut + over, round = Life.Keep + Life.Amber + red, people = (e.Walkers[0] + e.Walkers[1]) * 0.25f / 11 / e.Cross.Length + 1;
        float n = 3600 / round * (1 - MathF.Exp(-people * round / 3600)), busy = Math.Clamp((e.Cars[0] + e.Cars[1]) / 6000f, 0, 1); return (n * red * red / 7200, n * (red + 2) / 3600, Mathf.Lerp(5, 18, busy));
    }
}