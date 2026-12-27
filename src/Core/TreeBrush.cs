using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Trees planted with the brush, and the one rule for where any tree put down by hand may stand: with its whole crown clear of buildings, and off roads, tracks and water.</summary>
public sealed partial class City
{
    /// <summary>How far the crown of a tree reaches from its trunk, in metres.</summary>
    public static float Crown(int kind, float height) => kind switch { 4 or 8 => Math.Clamp(height * 0.5f, 0.5f, 1.2f), 5 => 2.2f, 6 => Math.Clamp(height * 0.26f, 1.5f, 4.5f), _ => Math.Clamp(height * 0.36f, 1.5f, 5f) };
    static float Crown(in TreeInst t) => Crown(t.Kind, t.Height);

    /// <summary>Whether a tree has room here: nothing built within reach of its crown, no road, track, driveway or water under it, and no bridge just above.</summary>
    public bool TreeFits(Vector2 p, int kind, float height)
    {
        float crown = Crown(kind, height); if (!W.Inside(p.X, p.Y, 3) || Hf.Sample(p.X, p.Y) < 0.4f) return false; var spot = new Rect2(p, Vector2.Zero);
        foreach (var b in BuildingsIn(spot.Grow(crown + 1))) if (DistOut(b.Ground, p) < crown + 0.4f) return false; // a lot is its house, its yard and its driveway
        float ground = Hf.Sample(p.X, p.Y); foreach (var net in new[] { Net, Rail })
        {
            if (net.DeckOver(p, ground, crown) < ground + height + 2) return false; foreach (var e in net.EdgesIn(spot.Grow(8)))
            {
                if (e.T.IsSubway) continue; float s = e.C.Closest(p, out float d); if (e.BridgeAt(s) && e.HeightAt(s) > ground + 3) continue; float keep = e.T.Fast ? 4 : e.T.IsRail ? 2.5f : e.T.IsPath ? 1 : 1.5f;
                if (d < e.Side + Math.Max(keep, e.T.IsPath ? 0 : crown * 0.5f)) return false;
                // Corners are rounded off: the asphalt reaches further there than the streets themselves.
                foreach (var n in new[] { e.A, e.B }) if (n.Legs.Length > 1 && n.P.DistanceTo(p) < e.Side + 7 && d < e.Side + 3.5f) return false;
            }
        }
        foreach (var n in Net.EdgesIn(spot.Grow(30)).SelectMany(e => new[] { e.A, e.B }).Distinct()) if (n.Shape == JunctionShape.Bend && n.Legs.Length == 2) { RoadMesher.BendArc(n, out var leg, out _).Closest(p, out float d); if (d < leg.E.T.Half + 1.5f) return false; }
        return true;
    }

    /// <summary>What a brush plants: -1 is a mix of what grows here.</summary>
    TreeInst Sapling(int kind, float size, Vector2 q)
    {
        float r = Hash01(q.X, q.Y, 21), v = 0.8f + 0.4f * Hash01(q.X, q.Y, 22); bool mix = kind < 0; int k = mix ? r < 0.34f ? 0 : r < 0.62f ? 1 : r < 0.72f ? 2 : r < 0.80f ? 3 : 4 : kind;
        var t = new TreeInst { X = q.X, Z = q.Y, Kind = (byte)k, Height = k switch { 4 => 1.3f, 8 => 1.1f, 5 => 12, 6 => 13, 7 => 7.5f, 3 => 10, _ => 8 } * v, Rot = 6.28f * Hash01(q.X, q.Y, 23) }; if (mix) t = Local(t); t.Height *= size; return t;
    }
    public static double TreeCost(int kind) => kind is 4 or 8 ? TreePrice / 4 : TreePrice;

    /// <summary>
    /// One dab of the brush: a tree on every free spot of a loose pattern that belongs to the ground and not to the brush, so painting over a place twice adds nothing. Everything until the button is up is
    /// one step to undo. Gives how many were planted, what they cost, and whether the money ran out.
    /// </summary>
    public (int n, double cost, bool broke) BrushTrees(ref UndoStep u, Vector2 p, float radius, int kind, float apart, float size, int most = 90)
    {
        int n = 0; double cost = 0; bool broke = false; HashSet<int> touched = null; int x0 = (int)MathF.Floor((p.X - radius) / apart), x1 = (int)MathF.Floor((p.X + radius) / apart), z0 = (int)MathF.Floor((p.Y - radius) / apart), z1 = (int)MathF.Floor((p.Y + radius) / apart);
        for (int z = z0; z <= z1 && !broke && n < most; z++) for (int x = x0; x <= x1 && n < most; x++)
        {
            var q = new Vector2((x + 0.5f + 0.7f * (Hash01(x, z, 24) - 0.5f)) * apart, (z + 0.5f + 0.7f * (Hash01(x, z, 25) - 0.5f)) * apart); if (q.DistanceTo(p) > radius) continue; var t = Sapling(kind, size, q); float room = apart * 0.5f;
            if (Trees.Any(new Rect2(q, Vector2.Zero).Grow(room), o => new Vector2(o.X, o.Z).DistanceTo(q) < room) || !TreeFits(q, t.Kind, t.Height)) continue; double price = TreeCost(t.Kind); if (Purse < price) { broke = true; break; }
            var one = new Rect2(q, Vector2.Zero).Grow(2); if (u == null) u = Begin("trees", one, false); else u.Area = u.Area.Merge(one); Spend(u, price); u.Planted.Add(q); Trees.Add(t, false); (touched ??= new()).Add(TreeField.ChunkIndex(q.X, q.Y)); n++; cost += price;
        }
        if (touched != null) foreach (int c in touched) Trees.Refresh(c); return (n, cost, broke);
    }
    /// <summary>The other end of the brush: takes trees out, but not those in gardens and parks nor those along streets.</summary>
    public int ClearTrees(ref UndoStep u, Vector2 p, float radius)
    {
        var box = new Rect2(p, Vector2.Zero).Grow(radius); var lots = BuildingsIn(box).ToArray(); var gone = Trees.RemoveWhere(box, t => { var q = new Vector2(t.X, t.Z); return !IsStreetTree(t) && q.DistanceTo(p) < radius && !lots.Any(b => Poly.Contains(b.Ground, q)); });
        if (gone.Count == 0) return 0; if (u == null) u = Begin("trees", box, false); else u.Area = u.Area.Merge(box); u.Any = true; u.Trees.AddRange(gone); return gone.Count;
    }
    /// <summary>Takes back a stroke of the brush. What was built there since stays, and trees that were taken out come back only where they still have room.</summary>
    void UndoTrees(UndoStep u)
    {
        if (u.Planted.Count > 0) { var set = u.Planted.ToHashSet(); Trees.RemoveWhere(u.Area.Grow(2), t => !IsStreetTree(t) && set.Contains(new Vector2(t.X, t.Z))); }
        foreach (var t in u.Trees) if (u.What != "trees" || !BuildingsIn(new Rect2(t.X, t.Z, 0, 0).Grow(1)).Any(b => DistOut(b.Ground, new Vector2(t.X, t.Z)) < 1) && !Net.EdgesIn(new Rect2(t.X, t.Z, 0, 0).Grow(1)).Any(e => { e.C.Closest(new Vector2(t.X, t.Z), out float d); return d < e.Side; })) Trees.Add(t);
    }
}