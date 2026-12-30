using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Disasters in saved cities (at the very end of the file, so cities without this part still open) and on their way to other players.</summary>
public sealed partial class City
{
    const int TroubleTag = 0x4D4F4F44;
    internal void WriteTrouble(BinaryWriter w)
    {
        w.Write(TroubleTag); w.Write((byte)2); w.Write((byte)Often); w.Write(LastTrouble); w.Write((byte)Plan); w.Write(Gloom); w.Write(Mercy); w.Write(_bill); w.Write(_billMonths); w.Write(_ruinsAtFirst);
        // What is half done is written as if it had not begun: a blow that is falling falls again, from the same seed, on what has not been hit yet.
        w.Write(Trouble != null); if (Trouble is { } d) { bool falling = _scoring != null || _blow != null; w.Write((byte)d.Kind); w.Write(falling && d.Stage == Disaster.Struck && d.Kind == Doom.Quake ? Disaster.Warned : d.Stage); w.Write(d.Strength); w.Write(d.Seed); w.Write(d.At.X); w.Write(d.At.Y); w.Write(d.ByHand); w.Write(d.Began); w.Write(d.Strikes); w.Write(d.Ends); w.Write(d.Letter); w.Write((byte)(falling && d.Stage == Disaster.Passing ? Math.Max(0, d.Shocks - 1) : d.Shocks)); foreach (int n in new[] { d.Cracked, d.Damaged, d.Unsafe, d.Destroyed, d.Homes, d.Jobs, d.Roads, d.Bridges, d.Dark }) w.Write(n); w.Write(d.Bill); w.Write(d.Lost); w.Write(d.Empty); }
        var hurt = _harmed.Where(b => b.Harm > 0 && Buildings.GetValueOrDefault(b.Id) == b).ToArray(); w.Write(hurt.Length); foreach (var b in hurt) { w.Write(b.Id); w.Write(b.Harm); w.Write(b.Cause); }
        var outs = _outs.Where(e => Net.Edges.GetValueOrDefault(e.Id) == e).ToArray(); w.Write(outs.Length); foreach (var e in outs) { w.Write(e.Id); w.Write(e.ShutFor); w.Write(e.Broken); }
        w.Write(_dark.Count); foreach (var (s, until) in _dark.OrderBy(x => x.Key)) { w.Write((short)(s % (W.Tiles * 16))); w.Write((short)(s / (W.Tiles * 16))); w.Write(until); } w.Write(_sparks.Count); foreach (int id in _sparks) w.Write(id);
        var on = Trouble != null ? Blazes : new List<Blaze>(); w.Write(on.Count); foreach (var f in on) { w.Write(f.B.Id); w.Write(f.Station?.Id ?? 0); w.Write(f.Fire); w.Write(f.Burnt); w.Write(f.Eta); w.Write(f.Crew); }
        WriteFire(w);
    }
    /// <summary>After everything else is in place. Cities from before have nothing here: disasters are off in them.</summary>
    internal void ReadTrouble(BinaryReader r, int ver)
    {
        if (ver < 17) return; try { if (r.ReadInt32() != TroubleTag) return; } catch (EndOfStreamException) { return; } byte form = r.ReadByte(); Often = (Often)Math.Min((byte)2, r.ReadByte()); LastTrouble = r.ReadDouble(); Plan = (Ruins)Math.Min((byte)3, r.ReadByte()); Gloom = r.ReadSingle(); Mercy = r.ReadDouble(); _bill = r.ReadDouble(); _billMonths = r.ReadInt32(); _ruinsAtFirst = r.ReadInt32();
        if (r.ReadBoolean()) { var d = new Disaster { Kind = (Doom)r.ReadByte(), Stage = r.ReadByte(), Strength = r.ReadSingle(), Seed = r.ReadInt32(), At = new Vector2(r.ReadSingle(), r.ReadSingle()) + SaveGame.Move, ByHand = r.ReadBoolean(), Began = r.ReadDouble(), Strikes = r.ReadDouble(), Ends = r.ReadDouble(), Letter = r.ReadDouble(), Shocks = r.ReadByte() }; d.Cracked = r.ReadInt32(); d.Damaged = r.ReadInt32(); d.Unsafe = r.ReadInt32(); d.Destroyed = r.ReadInt32(); d.Homes = r.ReadInt32(); d.Jobs = r.ReadInt32(); d.Roads = r.ReadInt32(); d.Bridges = r.ReadInt32(); d.Dark = r.ReadInt32(); d.Bill = r.ReadDouble(); d.Lost = r.ReadDouble(); if (form >= 2) d.Empty = r.ReadInt32(); Trouble = d; }
        for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); float harm = r.ReadSingle(); byte by = r.ReadByte(); if (!Buildings.TryGetValue(id, out var b)) continue; b.Harm = harm; b.Cause = by; _harmed.Add(b); if (harm >= 1) RuinCount++; }
        for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); float days = r.ReadSingle(); bool broken = r.ReadBoolean(); if (!Net.Edges.TryGetValue(id, out var e)) continue; e.ShutFor = days; e.Broken = broken; _outs.Add(e); }
        int mx = (int)MathF.Round(SaveGame.Move.X / DarkSide), mz = (int)MathF.Round(SaveGame.Move.Y / DarkSide), side = W.Tiles * 16; for (int n = r.ReadInt32(); n > 0; n--) { int x = r.ReadInt16() + mx, z = r.ReadInt16() + mz; float until = r.ReadSingle(); if (x >= 0 && z >= 0 && x < side && z < side) _dark[z * side + x] = until; } for (int n = r.ReadInt32(); n > 0; n--) _sparks.Enqueue(r.ReadInt32());
        for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(), st = r.ReadInt32(); var f = new Blaze { Fire = r.ReadSingle(), Burnt = r.ReadSingle(), Eta = r.ReadSingle(), Crew = r.ReadBoolean(), Quiet = true }; if (Buildings.TryGetValue(id, out f.B)) { f.Root = f; f.Station = Buildings.GetValueOrDefault(st); if (f.Station == null) { f.Eta = -1; f.Crew = false; } Blazes.Add(f); } }
        ReadFire(r); OutsVersion++; if (_dark.Count > 0 || _harmed.Count > 0) Utilities(); if (Trouble is { Stage: Disaster.Told } && _openTrouble) Send("trouble"); _openTrouble = false;
    }
    /// <summary>The letter about a disaster was on the desk when the city was saved. Letters are written again from the city, and this one needs what is read last.</summary>
    bool _openTrouble;

    /// <summary>For Sync: everything about disasters that belongs to no building. Only the host sends it.</summary>
    void TroubleWire(Wire f)
    {
        bool r = f.Reads; byte often = (byte)Often, plan = (byte)Plan; f.X(ref often); f.X(ref plan); f.X(ref Gloom); f.X(ref Mercy); f.X(ref _bill); f.X(ref LastTrouble); if (r) { Often = (Often)often; Plan = (Ruins)plan; } int ruins = RuinCount; f.X(ref ruins); RuinCount = ruins;
        bool on = Trouble != null; f.X(ref on); var d = Trouble; bool fresh = r && on && d == null; byte stage0 = d?.Stage ?? 0, shocks0 = d?.Shocks ?? 0; if (r) d = on ? d ?? new Disaster() : null; if (on)
        {
            byte kind = (byte)d.Kind; f.X(ref kind); int seed0 = d.Seed; f.X(ref d.Stage); f.X(ref d.Strength); f.X(ref d.Seed); f.X(ref d.At); f.X(ref d.ByHand); f.X(ref d.HelpAt); f.X(ref d.Began); f.X(ref d.Strikes); f.X(ref d.Ends); f.X(ref d.Letter); f.X(ref d.Shocks); if (r) { d.Kind = (Doom)kind; if (d.Seed != seed0) { fresh = true; stage0 = shocks0 = 0; } }
            f.X(ref d.Cracked); f.X(ref d.Damaged); f.X(ref d.Unsafe); f.X(ref d.Destroyed); f.X(ref d.Homes); f.X(ref d.Jobs); f.X(ref d.Roads); f.X(ref d.Bridges); f.X(ref d.Dark); f.X(ref d.Bill); f.X(ref d.Lost); f.X(ref d.Empty);
        }
        int[] id = r ? null : _outs.Where(e => Net.Edges.GetValueOrDefault(e.Id) == e).Select(e => e.Id).OrderBy(x => x).ToArray(); f.Many(ref id); int[] days = r ? null : id.Select(i => (int)MathF.Ceiling(Net.Edges[i].ShutFor) * 2 + (Net.Edges[i].Broken ? 1 : 0)).ToArray(); f.Many(ref days);
        int[] sq = r ? null : _dark.Keys.OrderBy(x => x).ToArray(); f.Many(ref sq); float[] until = r ? null : sq.Select(s => _dark[s]).ToArray(); f.Many(ref until); FireWire(f); if (!r) return;
        var was = _outs.ToHashSet(); foreach (var e in _outs) { e.ShutFor = 0; e.Broken = false; } _outs.Clear(); for (int i = 0; i < Math.Min(id.Length, days.Length); i++) if (Net.Edges.TryGetValue(id[i], out var e)) { e.ShutFor = days[i] / 2; e.Broken = (days[i] & 1) != 0; _outs.Add(e); } if (!was.SetEquals(_outs)) OutsVersion++;
        _dark.Clear(); for (int i = 0; i < Math.Min(sq.Length, until.Length); i++) _dark[sq[i]] = until[i]; Trouble = d;
        // The moment it strikes here too: the shaking, the sounds, and nothing from before can be undone.
        if (d != null) { if (d.Stage >= Disaster.Struck && stage0 < Disaster.Struck && d.Stage < Disaster.Told) { ForgetUndo(); Strikes?.Invoke(d); if (d.Kind == Doom.Quake) Shakes?.Invoke(d.Strength, ShakeSeconds(d.Strength), d.At); } else if (d.Shocks > shocks0 && !fresh) Shakes?.Invoke(d.Strength - 1.5f, ShakeSeconds(d.Strength - 1.5f), d.At); }
        if (_openTrouble && Trouble is { Stage: Disaster.Told }) { _openTrouble = false; Send("trouble"); } TroubleChanged?.Invoke();
    }
}
