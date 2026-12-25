using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Harbor Mesa Plus: the demo city in the corner of land four times as big, with satellite hubs and suburban centers around it (--plus file of Harbor Mesa --out folder; --stop land only draws the land).</summary>
public partial class Demo
{
    void Plus(string file)
    {
        var w = System.Diagnostics.Stopwatch.StartNew(); _c = SaveGame.Load(file); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; GD.Print($"map {W.Now.tiles} wide at {W.Now.tx}, {W.Now.tz}");
        var more = new List<(int, int)>(); for (int x = 0; x < 4; x++) for (int z = 0; z < 4; z++) if (x > 1 || z > 1) more.Add((W.TX + x, W.TZ + z)); _c = SaveGame.Grow(_c, more)(); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; _c.NextEvent = 1e9;
        GD.Print($"now {W.Tiles} wide, {W.Size:0} m, {_c.Population:N0} people, {w.Elapsed.TotalSeconds:0} s"); if (ShotRig.Arg("stop") == "land") { Draw(1024).SavePng(System.IO.Path.Combine(_dir, "land.png")); return; }
    }
}