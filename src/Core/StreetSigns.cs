using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A sign over a street, the kind a neighborhood puts up with its name on it. It is a place on the road like a crosswalk, S metres from its start: it goes where the road goes, changes with its width and disappears with it. Words only where the player's city gives them (Look.SgOwn).</summary>
public readonly record struct RoadSign(float S, Look Look, string Words);

public sealed partial class RoadNetwork
{
    List<RoadEdge> _signed = new(); int _signedFor = -1;
    /// <summary>Roads with a sign over them. Looked up once after every change.</summary>
    public IReadOnlyList<RoadEdge> Signed { get { if (_signedFor != Version) { _signedFor = Version; var l = new List<RoadEdge>(); foreach (var e in Edges.Values) if (e.Signs.Length > 0) l.Add(e); _signed = l; } return _signed; } }
    public void SignsRead() => _signedFor = -1;
    public bool HasSign(Look l) { foreach (var e in Signed) foreach (var q in e.Signs) if (q.Look == l) return true; return false; }
    /// <summary>Room between a sign and the kerbs of the next junction.</summary>
    public const float SignAway = 6;
    /// <summary>After a road changed: its signs move clear of the junctions at its ends. One that finds no room, or no median where it stands in one, is gone.</summary>
    static void SettleSigns(RoadEdge e)
    {
        float a = e.CutA + (e.A.Legs.Length > 2 ? SignAway : 1), b = e.Length - e.CutB - (e.B.Legs.Length > 2 ? SignAway : 1); var l = new List<RoadSign>(); bool same = true;
        foreach (var q in e.Signs) { if (a > b || !Fits(e.T, q.Look)) { same = false; continue; } float s = Math.Clamp(q.S, a, b); if (s != q.S) same = false; l.Add(q with { S = s }); } if (!same) e.Signs = l.ToArray();
    }
    public static bool Fits(RoadType t, Look l) => t.HasWalk && !t.IsPath && !t.Fast && (Special.Of(l) is not { Median: true } || t.MedianHalf > 1);
}

public sealed partial class City
{
    /// <summary>Why this sign can't stand here, or null when it can.</summary>
    public string WhyNoSign(RoadEdge e, float s, Look l)
    {
        if (HasUnique(l)) return "Your city has this one already. There is only one of each"; if (e.T.IsPath) return "Needs a street, not a path"; if (e.T.Fast || !e.T.HasWalk) return "Not over a highway"; if (!RoadNetwork.Fits(e.T, l)) return "It stands in the median. Pick an avenue or a boulevard";
        if (e.BridgeAt(s)) return "Not on a bridge"; if (s < e.CutA + (e.A.Legs.Length > 2 ? RoadNetwork.SignAway : 1) - 0.01f || s > e.Length - e.CutB - (e.B.Legs.Length > 2 ? RoadNetwork.SignAway : 1) + 0.01f) return "Too close to the intersection"; if (e.SignNear(s, 40)) return "There is a sign right beside it"; if (e.CrossNear(s, 5)) return "Too close to the crosswalk";
        if (Special.Of(l) is { Median: true } && TramTurn.Open(e, s, 1.5f)) return "Streetcars turn here"; float y = e.HeightAt(s); foreach (float off in new[] { -e.T.Asphalt, 0, e.T.Asphalt }) { var p = e.C.Offset(s, off); if (Math.Min(Net.DeckOver(p, y, 2, e), Rail.DeckOver(p, y, 2)) < y + 13) return "There is a bridge above"; } return null;
    }
    /// <summary>Where on this road a sign goes when the pointer is s metres from its start: as close to it as the junctions allow.</summary>
    public static float SignSpot(RoadEdge e, float s) { float a = e.CutA + (e.A.Legs.Length > 2 ? RoadNetwork.SignAway : 1), b = e.Length - e.CutB - (e.B.Legs.Length > 2 ? RoadNetwork.SignAway : 1); return a > b ? s : Math.Clamp(s, a, b); }
    public double SignCost(Look l) => (Special.Of(l)?.Cost ?? 0) * Prices;
    /// <summary>What a sign that belongs to no real place says: the name of the neighborhood it stands in.</summary>
    public string SignWords(RoadEdge e, Look l) { if (l != Look.SgOwn) return ""; string w = e.Hood?.Name; if (string.IsNullOrWhiteSpace(w)) w = Name; w = w.Trim(); return (w.Length > 24 ? w[..24].Trim() : w).ToUpperInvariant(); }
    public string AddSign(RoadEdge e, float s, Look l, string words = null)
    {
        s = SignSpot(e, s); if (WhyNoSign(e, s, l) is { } why) return why; double cost = Free ? 0 : SignCost(l); if (Purse < cost) return "Not enough money"; var u = Begin("sign", e.C.Bounds(60)); Spend(u, cost); Net.SetSigns(e, e.Signs.Append(new RoadSign(s, l, words ?? SignWords(e, l))).OrderBy(q => q.S).ToArray()); Net.Commit(); return null;
    }
    public double SignClearCost => 9000 * Here.Build * Prices;
    public void RemoveSign(RoadEdge e, RoadSign q) { var u = Begin("sign", e.C.Bounds(60)); Spend(u, SignClearCost); Net.SetSigns(e, e.Signs.Where(x => x != q).ToArray()); Net.Commit(); }

    /// <summary>Where the posts stand on the screen: a driveway or a stop that came after the sign takes their place, so they move along the street a little. Only a matter of looks, the sign itself stays where it was put.</summary>
    public float PostsAt(RoadEdge e, RoadSign q)
    {
        if (Special.Of(q.Look) is { Median: true }) return q.S; float a = e.CutA + 1.5f, b = e.Length - e.CutB - 1.5f; for (int i = 0; i < 25; i++) { float s = q.S + (i + 1) / 2 * ((i & 1) == 0 ? -0.5f : 0.5f); if (s < a || s > b) continue; if (!InMouth(e, s, -1) && !InMouth(e, s, 1) && !AtStop(s)) return s; } return q.S;
        bool AtStop(float s) { if (KerbStops.TryGetValue(e.Id, out var ks)) foreach (var (k, way, _) in ks) if (MathF.Abs((way == 0 ? k.S : e.Length - k.S) - s) < 5) return true; return false; }
    }
    /// <summary>Driveways of a street with a sign over it changed.</summary>
    public event Action<RoadEdge> SignsMoved;

    internal void WriteSigns(BinaryWriter w) { var l = Net.Edges.Values.Where(e => e.Signs.Length > 0).ToList(); w.Write(l.Count); /* always there, also when it is 0: disasters come after it */ foreach (var e in l) { w.Write(e.Id); w.Write((byte)e.Signs.Length); foreach (var q in e.Signs) { w.Write(q.S); w.Write((byte)q.Look); w.Write(q.Words); } } }
    internal void ReadSigns(BinaryReader r)
    {
        for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); var l = new List<RoadSign>(); for (int k = r.ReadByte(); k > 0; k--) { float s = r.ReadSingle(); var look = (Look)r.ReadByte(); string words = r.ReadString(); if (Special.Of(look) is { Street: true }) l.Add(new(s, look, words)); } if (Net.Edges.TryGetValue(id, out var e)) e.Signs = l.ToArray(); } Net.SignsRead();
    }
}
