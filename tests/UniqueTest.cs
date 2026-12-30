using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Unique buildings: every one can be put up beside a street once, costs what it says, is full of people or jobs after a while, survives saving and undo and lifts the land around. Odd ones: they turn up by themselves in low and medium zones, seldom, and never where a type was asked for.</summary>
public partial class UniqueTest : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "UNIQUE GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    const float X = 4096, Z = 4096;
    void All()
    {
        BuildingFactory.Init(); string part = ShotRig.Arg("part", ""); if (part is "" or "put") Put(); if (part is "" or "odd") Rare(); if (part == "water") Shore();
    }
    static Building Set(City c, SpecialDef d, float x, float z) => c.PlaceFree(d.Look, 4, 2, 7, new Vector2(x, z + RoadType.Of(RoadKind.Road).Half + d.D * 4 + 0.05f), -MathF.PI / 2, d.W, d.D, true);
    void Put()
    {
        var c = Checks.Flat(); c.NameMaker = Names.Make; c.Free = false; c.Money = 2e11; const float Far = 800, Top = 300; float deep = 0; void Street(float at) => SimTest.Road(c, RoadKind.Road, new Vector2(X - Far - 30, at), new Vector2(X + Far + 30, at)); Street(Top); // rows as deep as the biggest lot in them
        float x = X - Far + 10, z = Top; int n = 0; var wrong = new List<string>(); foreach (var d in Special.Unique)
        {
            if (x + d.W * 8 > X + Far) { x = X - Far + 10; float next = z + deep + 60; SimTest.Road(c, RoadKind.Road, new Vector2(X - Far - 30, z), new Vector2(X - Far - 30, next)); z = next; deep = 0; Street(z); } deep = Math.Max(deep, d.D * 8); double was = c.Money; double says = c.PlaceCost(d.Look, 4, 2, 7, new Vector2(x, z), d.W, d.D); var b = Set(c, d, x + d.W * 4, z); x += d.W * 8 + 6; if (b == null) { wrong.Add($"{d.Name} not built"); continue; } n++;
            if (Math.Abs(was - c.Money - says) > 1 || says < 1e6) wrong.Add($"{d.Name} cost {was - c.Money:N0} instead of {says:N0}"); if (b.Homes != d.Homes || b.IsHome != d.Homes > 0 || d.Homes == 0 && b.Capacity != d.Jobs || b.Capacity <= 0) wrong.Add($"{d.Name}: {b.Homes} homes, room for {b.Capacity}"); if (b.Edge == null) wrong.Add($"{d.Name} has no street"); if (b.Civic != CivicDef.Of(d.Look) || !b.Fixed) wrong.Add($"{d.Name} counts as a service"); if (!d.Many && Set(c, d, X, Top) != null) wrong.Add($"{d.Name} twice"); if (c.HasUnique(d.Look) == d.Many) wrong.Add($"{d.Name} not known");
            if (Names.Make(b.Spec) != d.Name || People.Words(d.Look) != d.Name) wrong.Add($"{d.Name} is called {Names.Make(b.Spec)}");
        }
        Check("every unique building once", n == Special.Unique.Count() && wrong.Count == 0, $"{n} of {Special.Unique.Count()}. {string.Join("; ", wrong)}"); GD.Print($"   {Special.Unique.Sum(d => d.Homes)} homes, {Special.Unique.Sum(d => d.Jobs):N0} jobs, together ${Special.Unique.Sum(d => d.Cost) / 1e6:N0} million");
        var again = SaveGame.FromBytes(SaveGame.Bytes(c)); Check("saved with the city", Special.Unique.All(d => again.Buildings.Values.Count(b => b.Look == d.Look && b.Fixed) == 1)); var last = Special.Unique.Last(); double m = c.Money; c.Undo(); Check("undo takes it away and gives the money back", !c.Buildings.Values.Any(b => b.Look == last.Look) && c.Money > m + last.Cost * 0.9, $"{(c.Money - m) / 1e6:0} million back"); Check("then it can be built again", Set(c, last, x - 20, z) != null);
        var one = Checks.Flat(); one.NameMaker = Names.Make; one.Free = true; SimTest.Road(one, RoadKind.Road, new Vector2(X - 200, Z), new Vector2(X + 200, Z)); int at = W.SimIndex(X + 60, Z + 60); for (int i = 0; i < 40; i++) one.QaServe(); float before = one.LandValue[at]; Set(one, Special.Of(Look.UqClock), X, Z); for (int i = 0; i < 40; i++) one.QaServe(); Check("the land around is worth more", one.LandValue[at] > before + 0.02f, $"{before:0.000} to {one.LandValue[at]:0.000}");
        var l = one.CopyLayout(new Vector2(X, Z + 20), 0, new Vector2(150, 80)); Check("a copied piece of city leaves it out", l == null || l.Lots.All(o => Special.Of(o.Look) is not { Rare: false, Many: false }));
    }
    /// <summary>Those that stand in the water, along the shore streets of --city file.</summary>
    void Shore()
    {
        var c = SaveGame.Load(Qa.City); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; foreach (var d in Special.Unique.Where(d => d.Water))
        {
            var bed = c.Hf.H.ToArray(); var tool = new AssetTool(c, null); int spots = 0; Building b = null; var why = new Dictionary<string, int>(); foreach (var e in c.Net.Edges.Values.Where(e => e.T.Zonable)) { for (float s = 20; s < e.Length - 20 && b == null; s += 20) foreach (float side in new[] { -1f, 1f }) foreach (float gap in new[] { 0.05f, 25, 50, 68 }) { if (e.BridgeAt(s) || b != null) continue; var o = e.C.Right(s) * side; var at = e.C.At(s) + o * (e.T.Half + d.D * 4 + gap); float a = MathF.Atan2(-o.Y, -o.X); if (c.PlaceError(City.FreeQuad(at, a, d.W, d.D), d.Look) is { } no) { why[no] = why.GetValueOrDefault(no) + 1; continue; } spots++; b = c.PlaceFree(d.Look, 4, 2, 7, at, a, d.W, d.D, true); break; } if (b != null) break; }
            Check($"{d.Name} finds a shore", b != null, b == null ? string.Join(", ", why.Select(q => $"{q.Key} {q.Value}")) : $"at {b.Center.X:0}, {b.Center.Y:0}, {b.Y:0.0} m over the water, street {b.Edge?.Name}"); if (b != null) { Check("   the bed of the water stays as it was", bed.AsSpan().SequenceEqual(c.Hf.H)); if (b.Edge is { } by) { /* a street beside it, as when a city grows on */ var mid = b.Center; float deep = c.Hf.Sample(mid.X, mid.Y); var from = by.C.At(by.Length / 2); var dir = by.C.Dir(by.Length / 2); var off = new Vector2(-dir.Y, dir.X); if (off.Dot(mid - from) > 0) off = -off; bool laid = SimTest.Road(c, RoadKind.Street, from, from + off * 70); float then = c.Hf.Sample(mid.X, mid.Y); Check("   and after a street was built beside it", MathF.Abs(then - deep) < 0.05f, $"{deep:0.0} m before, {then:0.0} m after, street {(laid ? "laid" : "refused")}"); } Check("   an ordinary house may not stand there", c.PlaceError(City.FreeQuad(b.Center, 0, 2, 3)) != null); }
        }
    }
    void Rare()
    {
        var seen = new Dictionary<Look, int>(); int all = 0, odd = 0; foreach (var z in new[] { Zone.ResLow, Zone.ResMed, Zone.ComLow, Zone.ComMed }) foreach (int one in new[] { 2, Special.RareOne }) foreach (float land in new[] { 0.3f, 0.6f })
        {
            City.OddOne = one; var c = Checks.Flat(); c.NameMaker = Names.Make; c.Free = true; for (int i = 0; i < 6; i++) SimTest.Road(c, RoadKind.Road, new Vector2(X - 900, Z + i * 104), new Vector2(X + 900, Z + i * 104)); for (int i = 0; i < c.LandValue.Length; i++) c.LandValue[i] = land; for (int i = 0; i < c.Demand.Length; i++) c.Demand[i] = 90000; var cells = c.Zones.CellsIn(new Rect2(X - 950, Z - 60, 1900, 700)).ToList(); c.PaintZone(cells, z); var devs = Lots.ByZone[(int)z]; int k = 0; foreach (var q in cells.Where(q => q.Row == 0)) if (q.B == null) c.QaBuild(q, devs[k++ % devs.Length]);
            var l = c.Buildings.Values.Where(b => Special.Of(b.Look) != null).ToList(); if (one == Special.RareOne) { all += c.Buildings.Count; odd += l.Count; } foreach (var b in l) { seen[b.Look] = seen.GetValueOrDefault(b.Look) + 1; if (!Special.Of(b.Look).Rare) Check($"{b.Look} grew by itself", false); var d = Special.Of(b.Look); if (b.Homes != d.Homes || b.Capacity <= 0) Check($"{d.Name} has {b.Homes} homes, room for {b.Capacity}", false); }
            foreach (var a in l) foreach (var b in l) if (a.Id < b.Id && a.Look == b.Look && a.Center.DistanceTo(b.Center) < 380) { Check($"two of {People.Words(a.Look)} close together", false, $"{a.Center.DistanceTo(b.Center):0} m"); }
        }
        City.OddOne = 1; { var c = Checks.Flat(); c.NameMaker = Names.Make; c.Free = true; SimTest.Road(c, RoadKind.Road, new Vector2(X - 900, Z), new Vector2(X + 900, Z)); for (int i = 0; i < c.Demand.Length; i++) c.Demand[i] = 90000; var cells = c.Zones.CellsIn(new Rect2(X - 950, Z - 60, 1900, 120)).ToList(); c.PaintZone(cells, Zone.ResLow, (byte)((int)Look.Duplex + 1)); foreach (var q in cells.Where(q => q.Row == 0)) if (q.B == null) c.QaBuild(q, Dev.R1); Check("none where a type was asked for", c.Buildings.Count > 10 && c.Buildings.Values.All(b => b.Look == Look.Duplex)); } City.OddOne = Special.RareOne;
        Check("every odd building turns up", Special.All.Where(d => d.Rare).All(d => seen.ContainsKey(d.Look)), string.Join(", ", Special.All.Where(d => d.Rare).Select(d => $"{d.Name} {seen.GetValueOrDefault(d.Look)}"))); Check("but seldom", odd > 0 && odd < all / 25, $"{odd} of {all} buildings");
        foreach (var z in Enum.GetValues<Zone>()) if (z < Zone.Count && Lots.CanAsk(z).Any(k => Special.Of(k) != null)) Check($"{z}: an odd one is in the list of types", false);
    }
}