using System;
using System.Diagnostics;
using Godot;

namespace CityGame;

/// <summary>How long the game stands still while a city is written down (every autosave does that), how large it is, and a check sum of the bytes: two versions of the game that write the same file print the same. --city file</summary>
public partial class SaveTime : Node
{
    public override void _Ready()
    {
        try
        {
            City.Timed = (what, ms) => { if (ShotRig.Arg("parts") != "" && ms > 20 && what != "save land") GD.Print($"   {what} {ms:0} ms"); }; var open = Stopwatch.StartNew(); var c = SaveGame.Load(ShotRig.Arg("city")); GD.Print($"read in {open.Elapsed.TotalSeconds:0.0} s"); if (ShotRig.Arg("only") == "read") { GetTree().Quit(); return; } byte[] b = null; for (int i = 0; i < 4; i++) { long had = GC.GetTotalAllocatedBytes(); var w = Stopwatch.StartNew(); b = SaveGame.Bytes(c); GD.Print($"written in {w.Elapsed.TotalMilliseconds:0} ms, {b.Length / 1e6:0.0} MB, {(GC.GetTotalAllocatedBytes() - had) / 1e6:0} MB of memory asked for"); }
            GD.Print($"sum {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b))[..16]}"); var again = SaveGame.Bytes(SaveGame.FromBytes(b)); var third = SaveGame.Bytes(SaveGame.FromBytes(again)); GD.Print($"{(again.Length == b.Length ? "ok   opens again, as long as before" : $"PROBLEMS  {again.Length} bytes after opening again, {b.Length} before")}; {(again.AsSpan().SequenceEqual(third) ? "ok   and the same from then on" : "not the same from one opening to the next")}");
        }
        catch (Exception e) { GD.Print("BAD  " + e); } GetTree().Quit();
    }
}
