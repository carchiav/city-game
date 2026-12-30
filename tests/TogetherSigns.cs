using System;
using System.Linq;
using Godot;

namespace CityGame;

public partial class Together
{
	/// <summary>--part signs: signs over streets, put up by the host and by a guest, on a road that is widened, split and torn down, and taken back.</summary>
	void Signs()
	{
		_h.Free = true; Settle(); var a = Free(_g[0], 11, 260, RoadKind.Avenue); Settle(); var b = Free(_h, 21, 200, RoadKind.Road4); Settle(12); var pa = a.C.At(a.Length / 2); var pb = b.C.At(b.Length / 2); RoadEdge On(City c, RoadEdge e) => c.Net.Nearest(e == a ? pa : pb, 3, out _); /* a road made wider is a new one */ bool All(Func<City, bool> f) => f(_h) && _g.Take(N).All(f);
		string no = _g[0].AddSign(On(_g[0], a), 130, Look.SgNorthPark); Settle(12); Check("a guest puts one up", no == null && All(c => c.Net.HasSign(Look.SgNorthPark)), no ?? ""); no = _h.AddSign(On(_h, b), 100, Look.SgEncinitas); Settle(12); Check("the host puts one up", no == null && All(c => c.Net.HasSign(Look.SgEncinitas)), no ?? ""); Same("two signs");
		no = _g[1].AddSign(On(_g[1], b), 40, Look.SgEncinitas); Check("nobody gets a second one", no != null, no ?? "it stands"); no = _g[1].AddSign(On(_g[1], b), 40, Look.SgOwn, "GUEST TOWN"); Settle(12); Check("words come along", no == null && All(c => On(c, b) is { } o && o.Signs.Any(q => q.Words == "GUEST TOWN")), no ?? ""); Same("one with words");
		_g[1].UpgradeRoad(On(_g[1], a), RoadType.Of(RoadKind.Boulevard), false, out string why); Settle(12); Check("a guest widens the road", All(c => c.Net.HasSign(Look.SgNorthPark) && On(c, a)?.T.Kind == RoadKind.Boulevard), why ?? ""); Same("wider");
		_h.UpgradeRoad(On(_h, a), RoadType.Of(RoadKind.Road), false, out why); Settle(12); Check("no median, no sign", All(c => !c.Net.HasSign(Look.SgNorthPark)), why ?? ""); _h.Undo(); Settle(12); Check("and back again", All(c => c.Net.HasSign(Look.SgNorthPark))); Same("undone");
		_g[0].RemoveSign(On(_g[0], b), On(_g[0], b).Signs.First(q => q.Look == Look.SgEncinitas)); Settle(12); Check("a guest takes one down", All(c => !c.Net.HasSign(Look.SgEncinitas))); Same("one less"); _h.Bulldoze(On(_h, a)); Settle(12); Check("gone with its road", All(c => !c.Net.HasSign(Look.SgNorthPark))); Same("road gone"); _h.Undo(); Settle(12); Check("back with its road", All(c => c.Net.HasSign(Look.SgNorthPark))); Same("road back");
	}
}
