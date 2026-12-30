using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum PropKind : byte { Car, Person }
/// <summary>A parked car or a standing person put down by hand.</summary>
public sealed class Prop { public PropKind What; public byte Type, Tint; public Vector3 Pos; public float Turn; }

/// <summary>Dev mode: money never runs out and any asset can stand anywhere, at any angle.</summary>
public sealed partial class City
{
    public readonly List<Prop> Props = new();

    public static Dev DevOf(Look l, int wealth) => Special.Of(l) is { } odd ? odd.Dev : l switch
    {
        Look.OfficeSmall or Look.OfficePark or Look.OfficeLow or Look.OfficeMid or Look.OfficeTower or Look.OfficeBlock or Look.OfficeHigh => wealth == 3 ? Dev.CO3 : Dev.CO2, Look.ShopSmall or Look.Diner or Look.StripMall or Look.MixedUse or Look.MixedTall or Look.Hotel => (Dev)((int)Dev.CS1 + wealth - 1),
        Look.Farm => Dev.IR, Look.Warehouse or Look.Distribution or Look.Workshop => Dev.ID, Look.FlexIndustrial or Look.LightFactory or Look.OfficeWarehouse => Dev.IM, Look.TechCampus => Dev.IHT, _ => (Dev)((int)Dev.R1 + wealth - 1)
    };
    public static bool IsHomeLook(Look l) => Special.IsHome(l) || l is Look.CottageLow or Look.SmallHouse or Look.House or Look.Mansion or Look.RowHouse or Look.WalkUp or Look.ApartmentSlab or Look.ApartmentMid or Look.ApartmentTower or Look.Duplex or Look.Triplex or Look.Fourplex or Look.CottageCourt or Look.GardenApartment or Look.CourtyardApartment or Look.LiveWork;

    /// <summary>Ground corners of a free lot. The angle is the direction its front looks.</summary>
    public static Vector2[] FreeQuad(Vector2 at, float angle, int w, int d) { var f = Curve2.Unit(angle); var x = new Vector2(f.Y, -f.X); float hw = w * W.Cell / 2, hd = d * W.Cell / 2; return new[] { at - x * hw + f * hd, at + x * hw + f * hd, at + x * hw - f * hd, at - x * hw - f * hd }; }
    public float FreeHeight(Vector2[] q) { float s = 0; foreach (var p in q) s += Hf.Sample(p.X, p.Y); return Math.Max(s / 4, W.Water + 0.6f) + 0.08f; }

    public Building PlaceFree(Look look, int stage, int wealth, int seed, Vector2 at, float angle, int w, int d, bool level)
    {
        var quad = FreeQuad(at, angle, w, d); double cost = PlaceCost(look, stage, wealth, seed, at, w, d); if (Purse < cost || HasUnique(look)) return null; var u = Begin("asset", Poly.Bounds(quad, 60)); Spend(u, cost); var civ = CivicDef.Of(look); var dev = civ != null ? Dev.CO2 : DevOf(look, wealth); float area = Poly.Area(quad); int wl = civ != null ? 2 : Lots.WealthOf(dev);
        var b = new Building { Spec = new BuildingSpec(look, (byte)w, (byte)d, (byte)stage, (byte)wl, seed), Zone = Zone.Civic, Civic = civ, Dev = dev, State = BuildState.Active, Progress = 1, Occupancy = civ != null ? 1 : Free ? 0.92f : 0.35f, Capacity = civ?.Jobs ?? Lots.CapacityOf(look, dev, stage, area), Homes = civ != null ? 0 : Lots.HomesOf(look, stage, area, wl), Desirability = 0.8f, Education = Math.Max(45, Education), Fixed = true, Y = FreeHeight(quad), Name = IsHomeLook(look) ? null : NameMaker(new BuildingSpec(look, (byte)w, (byte)d, (byte)stage, (byte)wl, seed)) };
        b.SetGround(quad); if (Terraces.Of(look) != null) b.Y = FrontHeight(quad); var e = Net.Nearest(b.FrontMid, 14, out float s, x => x.T.Zonable); if (e != null) b.Y = e.HeightAt(s) + 0.08f; bool afloat = Special.Of(look) is { Water: true }; if (afloat) b.Y = e == null ? 2.2f : Math.Clamp(b.Y, 1.6f, 4); /* over the water, whose bed stays as it is */ if (level && !afloat) LevelLot(b, u); Attach(b); Register(b); u.Added.Add(b); ServicesDirty = true; return b;
    }
    /// <summary>Whether this is one of the unique buildings and the city has it already.</summary>
    public bool HasUnique(Look l) => Special.Of(l) is { Rare: false, Many: false } && (Special.Of(l).Street ? Net.HasSign(l) : Buildings.Values.Any(b => b.Look == l));
    /// <summary>What the city pays to put up a building itself: most of what it would sell for here.</summary>
    public double PlaceCost(Look look, int stage, int wealth, int seed, Vector2 at, int w, int d)
    {
        if (Special.Of(look) is { } odd) return odd.Cost * odd.Share(stage, w * d * 64f) * Prices; if (CivicDef.Of(look) is { } civ) return PriceOf(civ); var quad = FreeQuad(at, 0, w, d); var dev = DevOf(look, wealth); float area = Poly.Area(quad); int wl = Lots.WealthOf(dev);
        var b = new Building { Spec = new BuildingSpec(look, (byte)w, (byte)d, (byte)stage, (byte)wl, seed), Zone = Zone.Civic, Dev = dev, State = BuildState.Active, Capacity = Lots.CapacityOf(look, dev, stage, area), Homes = Lots.HomesOf(look, stage, area, wl), Level = 1 }; b.SetGround(quad); return Worth(b) * 0.6;
    }
    /// <summary>Why a building can not stand here, or null.</summary>
    /// <summary>How far a ship or pier may lie from the street it belongs to.</summary>
    public const float ShoreReach = 70;
    public string PlaceError(Vector2[] q, Look look = Look.House)
    {
        bool afloat = Special.Of(look) is { Water: true };
        var box = Poly.Bounds(q); if (!W.Inside(box.Position.X, box.Position.Y, 4) || !W.Inside(box.End.X, box.End.Y, 4)) return "Outside the map"; if (afloat) { /* its front half may still be on the shore */ foreach (var p in new[] { (q[0] + q[2]) / 2, q[2], q[3] }) if (Hf.Sample(p.X, p.Y) > -0.2f) return "Needs water behind the street"; if (Hf.Sample((q[0].X + q[1].X) / 2, (q[0].Y + q[1].Y) / 2) > 12) return "Too high above the water"; } else foreach (var p in q.Append((q[0] + q[2]) / 2)) if (Hf.Sample(p.X, p.Y) < 0.2f) return "In the water";
        foreach (var e in Net.EdgesIn(box)) for (float s = 0; s <= e.Length; s += 4) if (InsideDeep(q, e, s)) return "A road is in the way";
        foreach (var e in Rail.EdgesIn(box)) if (!e.T.IsSubway) for (float s = 0; s <= e.Length; s += 4) if (InsideDeep(q, e, s)) return "Tracks are in the way";
        foreach (var b in BuildingsIn(box)) if (Poly.Penetration(b.Ground, q) > 0.4f) return "Another building is in the way"; return null;
    }
    public const double TreePrice = 600; /// <summary>False when the city can not pay for one more.</summary>
    public bool PayTree() { if (Free) return true; if (Money < TreePrice) return false; Money -= TreePrice; return true; }
    public void PlaceTree(int kind, Vector2 at, float height, float turn) => Trees.Add(new TreeInst { X = at.X, Z = at.Y, Kind = (byte)kind, Height = height, Rot = turn });
    public void PlaceProp(PropKind k, int type, int tint, Vector3 at, float turn) => Props.Add(new Prop { What = k, Type = (byte)type, Tint = (byte)tint, Pos = at, Turn = turn });
    public Prop PropAt(Vector2 p, float r) => Props.Where(q => new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(p) < r).OrderBy(q => new Vector2(q.Pos.X, q.Pos.Z).DistanceSquaredTo(p)).FirstOrDefault();
    public void FinishAll() { if (Wishes(Wish.Finish)) return; foreach (var b in Buildings.Values) if (b.State == BuildState.Construction) b.Progress = 0.999f; }
}