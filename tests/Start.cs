using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Can a new mayor build where the game opens? Tries the link road, a few streets and a roomy plot on every map.</summary>
public partial class Start : Node
{
    public override void _Ready()
    {
        BuildingFactory.Init(); int bad = 0;
        foreach (int map in new[] { 4, 5, 6, 0, 1, 2, 3 }) for (int seed = 1; seed <= (map > 3 ? 5 : 2); seed++)
        {
            var c = Game.Fresh("t", (MapKind)map, seed * 37); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Prepare(); double before = c.Money; var v = Game.Centre(c); var p = new Vector2(v.X, v.Z);
            float l = p.X, r = W.Size - p.X, t = p.Y, b = W.Size - p.Y, m = Math.Min(Math.Min(l, r), Math.Min(t, b)); var e = m == l ? new Vector2(0, p.Y) : m == r ? new Vector2(W.Size, p.Y) : m == t ? new Vector2(p.X, 0) : new Vector2(p.X, W.Size);
            bool link = SimTest.Road(c, RoadKind.Road, e, p); double road = before - c.Money; int streets = 0; var d = (p - e).Normalized(); var s = new Vector2(-d.Y, d.X);
            foreach (float k in new[] { 0f, 112, 224 }) foreach (int side in new[] { -1, 1 }) if (SimTest.Road(c, RoadKind.Street, p - d * k, p - d * k + s * side * 224)) streets++;
            float share = 0; foreach (float h in c.Hf.H) if (h > 1) share++; bool ok = link && streets >= 5; if (!ok) bad++;
            GD.Print($"{(ok ? "ok " : "BAD")} {(MapKind)map} {seed * 37}: start {p.X:0},{p.Y:0}, {m:0} m in, link {(link ? $"{City.Usd(road)} of {City.Usd(before)}" : "no")}, streets {streets}/6, land {share / c.Hf.H.Length:P0}");
        }
        GD.Print(bad == 0 ? "ALL STARTS GOOD" : $"{bad} BAD STARTS"); GetTree().Quit();
    }
}