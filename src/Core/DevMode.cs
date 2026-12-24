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

    public static Dev DevOf(Look l, int wealth) => l switch
    {
        Look.OfficeSmall or Look.OfficePark or Look.OfficeLow or Look.OfficeMid or Look.OfficeTower or Look.OfficeBlock or Look.OfficeHigh => wealth == 3 ? Dev.CO3 : Dev.CO2, Look.ShopSmall or Look.Diner or Look.StripMall or Look.MixedUse or Look.MixedTall or Look.Hotel => (Dev)((int)Dev.CS1 + wealth - 1),
        Look.Farm => Dev.IR, Look.Warehouse or Look.Distribution or Look.Workshop => Dev.ID, Look.FlexIndustrial or Look.LightFactory or Look.OfficeWarehouse => Dev.IM, Look.TechCampus => Dev.IHT, _ => (Dev)((int)Dev.R1 + wealth - 1)
    };
    public static bool IsHomeLook(Look l) => l is Look.CottageLow or Look.House or Look.Mansion or Look.RowHouse or Look.WalkUp or Look.ApartmentSlab or Look.ApartmentMid or Look.ApartmentTower or Look.Duplex or Look.Triplex or Look.Fourplex or Look.CottageCourt or Look.GardenApartment or Look.CourtyardApartment or Look.LiveWork;

    /// <summary>Ground corners of a free lot. The angle is the direction its front looks.</summary>
    public static Vector2[] FreeQuad(Vector2 at, float angle, int w, int d) { var f = Curve2.Unit(angle); var x = new Vector2(f.Y, -f.X); float hw = w * W.Cell / 2, hd = d * W.Cell / 2; return new[] { at - x * hw + f * hd, at + x * hw + f * hd, at + x * hw - f * hd, at - x * hw - f * hd }; }
    public float FreeHeight(Vector2[] q) { float s = 0; foreach (var p in q) s += Hf.Sample(p.X, p.Y); return Math.Max(s / 4, W.Water + 0.6f) + 0.08f; }

    public Building PlaceFree(Look look, int stage, int wealth, int seed, Vector2 at, float angle, int w, int d, bool level)
    {
        if (!Free) return null; var quad = FreeQuad(at, angle, w, d); var u = Begin("asset", Poly.Bounds(quad, 60)); Spend(u, 0); var civ = CivicDef.Of(look); var dev = civ != null ? Dev.CO2 : DevOf(look, wealth); float area = Poly.Area(quad); int wl = civ != null ? 2 : Lots.WealthOf(dev);
        var b = new Building { Spec = new BuildingSpec(look, (byte)w, (byte)d, (byte)stage, (byte)wl, seed), Zone = Zone.Civic, Civic = civ, Dev = dev, State = BuildState.Active, Progress = 1, Occupancy = civ != null ? 1 : 0.92f, Capacity = civ?.Jobs ?? Lots.CapacityOf(look, dev, stage, area), Homes = civ != null ? 0 : Lots.HomesOf(look, stage, area, wl), Desirability = 0.8f, Education = Math.Max(45, Education), Fixed = true, Y = FreeHeight(quad), Name = IsHomeLook(look) ? null : NameMaker(new BuildingSpec(look, (byte)w, (byte)d, (byte)stage, (byte)wl, seed)) };
        b.SetGround(quad); var e = Net.Nearest(b.FrontMid, 14, out float s, x => x.T.Zonable); if (e != null) b.Y = e.HeightAt(s) + 0.08f; if (level) LevelLot(b, u); Attach(b); Register(b); u.Added.Add(b); ServicesDirty = true; return b;
    }
    public void PlaceTree(int kind, Vector2 at, float height, float turn) => Trees.Add(new TreeInst { X = at.X, Z = at.Y, Kind = (byte)kind, Height = height, Rot = turn });
    public void PlaceProp(PropKind k, int type, int tint, Vector3 at, float turn) => Props.Add(new Prop { What = k, Type = (byte)type, Tint = (byte)tint, Pos = at, Turn = turn });
    public Prop PropAt(Vector2 p, float r) => Props.Where(q => new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(p) < r).OrderBy(q => new Vector2(q.Pos.X, q.Pos.Z).DistanceSquaredTo(p)).FirstOrDefault();
    public void FinishAll() { foreach (var b in Buildings.Values) if (b.State == BuildState.Construction) b.Progress = 0.999f; }
}