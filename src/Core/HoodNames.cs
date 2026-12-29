using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Names for neighborhoods, by what the place is like: at the water, on a hill, on a slope, full of workshops, full of offices, rich, dense or quiet.
/// They come in many patterns, the way real ones do: old estates, landmarks, trades, Spanish names in dry country, families, single words,
/// and now and then a street. No two in a city are the same, and words that were used once wait until the others are used up.
/// </summary>
public sealed partial class City
{
    static string[] L(string s) => s.Split(',');
    // Two halves that make one word: Foxhollow, Stonebrook, Ashford.
    static readonly string[] Pre = L("Amber,Apple,Arrow,Ash,Bay,Bell,Birch,Blue,Bram,Bright,Brook,Buck,Cedar,Chester,Clay,Clear,Cliff,Coal,Cold,Copper,Crab,Cross,Dove,Down,East,Edge,Elder,Ember,Fair,Fern,Fox,Glen,Gold,Gray,Green,Hart,Haver,Hawk,Heath,Holly,Honey,Iron,Ivy,Kings,Lake,Lark,Long,Maple,Marsh,May,Mill,Moss,North,Oak,Orchard,Pine,Quail,Raven,Red,Ridge,Rock,Rose,Sage,Sand,Shell,Silver,South,Spring,Star,Stone,Strath,Summer,Sun,Swan,Thorn,Timber,Wal,West,Wild,Willow,Wind,Winter,Wood");
    static readonly string[] Post = L("bourne,bridge,brook,burn,bury,combe,croft,dale,den,field,ford,gate,grove,ham,haven,hollow,hurst,land,leigh,ley,mere,mont,moor,more,port,ridge,shire,side,stead,stone,ton,vale,view,ville,ward,water,well,wick,wood,worth");
    static readonly string[] Family = L("Abernathy,Alcott,Ansel,Arden,Bancroft,Barlow,Beckett,Bellamy,Bowen,Brannigan,Calloway,Carver,Castellan,Chandler,Colburn,Conrad,Cordova,Corwin,Dalton,Delacroix,Delgado,Denholm,Dunmore,Eastman,Ellison,Emerson,Fairbanks,Fenwick,Finch,Fontaine,Gallagher,Garrison,Goodwin,Hadley,Halloran,Hargrove,Harlan,Hathaway,Holloway,Huxley,Ingram,Jarvis,Kearny,Kendrick,Kettner,Kimball,Langley,Lockhart,Lindgren,Marlow,Mercer,Merritt,Montoya,Nakamura,Novak,Ogden,Okada,Palmer,Pemberton,Pruitt,Quimby,Ramsey,Redding,Rourke,Salazar,Sawyer,Sheridan,Sinclair,Sterling,Sutter,Talbot,Tennyson,Thackeray,Truman,Valencia,Vaughn,Wainwright,Wakefield,Weston,Whitaker,Winslow,Yates");
    static readonly string[] Word = L("Arcadia,Avalon,Bellevue,Belvedere,Bohemia,Camelot,Cascadia,Concord,Corinth,Delphi,Echo,Eden,Elysian,Encore,Esperanza,Eureka,Evergreen,Fiesta,Fortuna,Galatea,Halcyon,Harmony,Horizon,Independence,Ithaca,Jubilee,Juno,Kismet,Lyric,Meridian,Mirador,Monarch,Nirvana,Oasis,Olympia,Optimist,Orion,Panorama,Paradise,Paragon,Pinnacle,Providence,Regent,Serenity,Solana,Sparta,Tivoli,Triumph,Utopia,Verona,Victory,Vista,Zenith");
    static readonly string[] Quiet = L("Park,Gardens,Terrace,Woods,Meadows,Acres,Estates,Glen,Village,Grove,Green,Commons,Corners,Manor,Orchards,Farms,Place,Hollow"), DenseEnds = L("Row,Place,Yards,Court,Triangle,Arches,Quarter,Square,Steps,Circle,Station,Junction,Cross,Town,Mews,Common");
    static readonly string[] High = L("Heights,Hill,Ridge,Crest,Summit,Overlook,Highlands,Knoll,Bluffs,Mesa,Rise,Point"), Slope = L("Canyon,Ravine,Gulch,Hollow,Bend,Slope,Arroyo,Draw"), Shore = L("Beach,Shores,Landing,Cove,Harbor,Point,Wharf,Bayside,Pier,Strand,Sands,Quay,Inlet,Sound,Lagoon");
    static readonly string[] Trades = L("Arsenal,Boatyard,Bottling Works,Brewery,Brickyard,Cannery,Cartwright,Coal Yard,Cooperage,Copper Works,Depot,Dry Dock,Foundry,Freight Yard,Garment,Glassworks,Granary,Gristmill,Ironworks,Leather,Lumberyard,Machine Shop,Malt House,Packing House,Paint Works,Pipeworks,Pottery,Printworks,Railyard,Ropewalk,Rubber Works,Sawmill,Smelter,Soap Works,Steelyard,Stockyard,Sugar Mill,Tannery,Tileworks,Tinsmith,Warehouse,Wire Works,Woolen Mill"), TradeEnd = L(" District,, Flats, Quarter, Row, Bottoms, Yards");
    static readonly string[] Town = L("Arts District,Assembly,Banker's Row,Cable Square,Carousel,Center City,Chancery,Civic Center,Clock Tower,Columbia,Commerce Row,Core,Cortez,Courthouse,Customs House,Embarcadero,Emerald District,Exchange,Festival,Fifth Ward,Financial District,Five Points,Flatiron,Flower Market,Founders Square,Fountain Square,Gallery Row,Gaslight,Gateway,Grand Central,Guildhall,Jewel Box,Lantern District,Library Square,Marquee,Merchants Quarter,Metropole,Midtown,Museum Row,Music Row,Old Post,Old Town,Opera,Plaza District,Rialto,Seven Corners,Theater District,Tower Hill,Transit Square,Trolley Barn,Uptown,Watchmaker,Wharfside");
    static readonly string[] The = L("The Alphabets,The Arches,The Avenues,The Banks,The Bluffs,The Bricks,The Cloisters,The Corridor,The Crescent,The Delta,The Elbow,The Fens,The Flats,The Fork,The Gables,The Glebe,The Grid,The Groves,The Hub,The Island,The Junction,The Knot,The Lanes,The Loop,The Maze,The Meadow,The Narrows,The Orchard,The Palms,The Pocket,The Presidio,The Shelf,The Steps,The Tangle,The Terraces,The Triangle,The Vines,The Wedge");
    static readonly string[] SpHill = L("Loma Alta,Loma Linda Vista,Cerro Azul,Cerro Dorado,Altamira,Alta Mesa,Mesa Grande,Mesa Serena,Miraflores,El Mirador,Buena Vista,Cuesta Verde,Monte Claro,Monte Sereno,Las Colinas,La Cumbre,Vista Hermosa,Lomas del Sol"), SpShore = L("Playa Serena,Playa Blanca,Costa Brava,Costa Dorada,Bahia Vista,Punta Arena,Punta Clara,Marisol,Vista del Mar,Las Olas,La Caleta,Mar Azul,Brisas,El Faro,Las Gaviotas,Puerto Nuevo,La Ribera,Arenas"), SpLand = L("Rancho Alegre,Rancho Encino,Rancho Viejo,Rancho Laguna,El Prado,El Nido,Las Flores,Las Palomas,Las Brisas,Los Robles,Los Alisos,Los Olivos,La Paloma,La Huerta,La Fuente,Casa Blanca,Casitas,Valle Verde,Valle de Oro,Encanto,Encina,Mariposa,Amapola,Alameda,Primavera,San Marino,San Tomas,Santa Lucia,Santa Rosalia,Santa Elena,San Rafael,Corazon,Sierra Bonita,Campo Santo,Palo Verde,Nopalito,Arboleda,Rosario,Tierra Linda,Tierra Nueva,El Molino,El Camino,La Mision,Piedra Lisa,Agua Dulce,Dos Rios,Tres Palmas,Bonita,Linda Rosa");
    static readonly string[] Rich = L("Ambassador,Bel Aire,Chateau,Coventry,Fairway,Fox Run,Hunt Club,Kensington,Knightsbridge,Majestic,Mayfield,Regency,Royal Oaks,Saddlebrook,Sovereign,Stratford,Wellington,Windsor"), RichEnd = L("Estates,Hills,Park,Manor,Woods,Terrace,Gardens,Grounds");
    static readonly string[] Animal = L("Badger,Bluebird,Bobcat,Coyote,Crane,Cricket,Deer,Eagle,Egret,Falcon,Finch,Fox,Heron,Hummingbird,Jackrabbit,Kestrel,Lark,Lynx,Magpie,Mockingbird,Otter,Owl,Pelican,Pheasant,Plover,Quail,Raven,Roadrunner,Sandpiper,Seal,Sparrow,Swallow,Tortoise,Turtle,Whippoorwill"), Sight = L("Creek,Run,Rock,Spring,Bend,Crossing,Trail,Hollow,Pond,Gate,Tree,Bridge,Field,Lookout");
    static readonly string[] Side = L("North,South,East,West,Upper,Lower,Old,Outer,Inner,Little");

    /// <summary>What the land and the people of a neighborhood are like, as far as a name cares.</summary>
    public (bool shore, bool high, bool slope, bool work, bool office, bool rich, bool dense) Character(Hood h)
    {
        float y = Hf.Sample(h.Center.X, h.Center.Y), sum = 0, lo = 1e9f, hi = -1e9f; int n = 0, wet = 0; for (int i = 0; i < 24; i++) { var p = h.Center + Curve2.Unit(i * MathF.Tau / 12) * (i < 12 ? 260 : 620); if (p.X < 0 || p.Y < 0 || p.X > W.Size || p.Y > W.Size) continue; float v = Hf.Sample(p.X, p.Y); if (v < W.Water) wet++; sum += v; n++; if (i < 12) { lo = Math.Min(lo, v); hi = Math.Max(hi, v); } }
        float around = n > 0 ? sum / n : y, dirty = h.Supply[(int)Dev.ID] + h.Supply[(int)Dev.IM], len = Math.Max(1, h.Edges.Sum(e => e.Length)); return (wet > 3, y > around + 9, hi - lo > 26, h.Jobs > h.People && dirty > h.Jobs * 0.35f, h.Jobs > h.People * 1.4f && dirty <= h.Jobs * 0.35f, h.Pop[3] > h.People * 0.45f && h.People > 40, (h.People + h.Jobs) / len > 0.75f);
    }

    /// <summary>Real places of a map that shows a real area: a neighborhood takes the name of the one it is nearest to. Empty on every other map.</summary>
    public readonly List<(string Name, Vector2 P)> RealPlaces = new();

    /// <summary>The place it really is; beside one that has its name already "North Park East" and the like; else its longest street. Null where the map says nothing.</summary>
    string RealName(Hood h)
    {
        if (RealPlaces.Count == 0) return null; var taken = Hoods.Where(o => o != h && o.Name != null).Select(o => o.Name).ToHashSet(); var near = RealPlaces.Where(p => p.P.DistanceTo(h.Center) < 4000).OrderBy(p => p.P.DistanceSquaredTo(h.Center)).Take(4).ToList();
        foreach (var p in near) { float d = p.P.DistanceTo(h.Center); if (d < 2500 && !taken.Contains(p.Name) && Hoods.TrueForAll(o => o == h || o.Center.DistanceTo(p.P) >= d)) return p.Name; }
        foreach (var p in near) { var v = h.Center - p.P; string ns = v.Y < 0 ? "North" : "South", ew = v.X > 0 ? "East" : "West"; foreach (string side in MathF.Abs(v.X) > MathF.Abs(v.Y) ? new[] { ew, ns } : new[] { ns, ew }) { string s = $"{p.Name} {side}"; if (!Side.Contains(p.Name.Split(' ')[^1]) && !taken.Contains(s)) return s; } }
        return h.Edges.Where(e => !e.T.IsPath && e.T.Zonable && !string.IsNullOrEmpty(e.Name)).GroupBy(e => e.Name).OrderByDescending(g => g.Sum(e => e.Length)).Select(g => g.Key).FirstOrDefault(s => !taken.Contains(s));
    }

    internal static void WritePlaces(BinaryWriter w, City c) { w.Write((byte)(c.RealPlaces.Count > 0 ? 1 : 0)); if (c.RealPlaces.Count == 0) return; w.Write((ushort)c.RealPlaces.Count); foreach (var (n, p) in c.RealPlaces) { w.Write(n); w.Write(p.X); w.Write(p.Y); } }
    /// <summary>Files of format 14 from before this end here.</summary>
    internal static void ReadPlaces(BinaryReader r, City c)
    {
        c.RealPlaces.Clear(); if (r.PeekChar() < 0 || r.ReadByte() == 0) return; int n = r.ReadUInt16(); if (n > 5000) throw new InvalidDataException("Too many places"); for (; n > 0; n--) { string name = r.ReadString(); var p = new Vector2(r.ReadSingle(), r.ReadSingle()); if (p.IsFinite()) c.RealPlaces.Add((name.Length > 40 ? name[..40] : name, p)); }
    }

    string NameHood(Hood h)
    {
        if (RealName(h) is { } real) return real;
        var (shore, high, slope, work, office, rich, dense) = Character(h); bool dry = Here.Climate > 0.4f; var r = new Random(unchecked(Seed * 7919 + h.Id * 104729 + 17)); string P(string[] a) => a[r.Next(a.Length)];
        // Every word of the names there are, so a new one brings new words.
        var taken = new HashSet<string>(); var words = new Dictionary<string, int>(); foreach (var o in Hoods) if (o != h && o.Name != null) { taken.Add(o.Name); foreach (string w in o.Name.Split(' ')) words[w] = words.GetValueOrDefault(w) + 1; }
        string Joined() { for (int i = 0; ; i++) { string a = P(Pre), b = P(Post); if (i < 20 && (char.ToLower(a[^1]) == b[0] || a.ToLower().EndsWith(b) || b == "wood" && a == "Wood" || a.EndsWith("s") && b[0] == 's')) continue; return a + b; } }
        string Street() { var l = h.Edges.Where(e => !e.T.IsPath && !string.IsNullOrEmpty(e.Name)).GroupBy(e => e.Name).OrderByDescending(g => g.Sum(e => e.Length)).Take(4).Select(g => g.Key.Split(' ')).Select(w => w.Length > 2 && Side.Contains(w[0]) ? w[1] : w[0]).Where(w => !char.IsDigit(w[0]) && !Side.Contains(w)).ToList(); return l.Count > 0 ? l[r.Next(l.Count)] : P(Family); }
        string End() => shore && r.Next(3) > 0 ? P(Shore) : high && r.Next(3) > 0 ? P(High) : slope && r.Next(2) == 0 ? P(Slope) : rich && r.Next(2) == 0 ? P(RichEnd) : dense ? P(DenseEnds) : P(Quiet);
        string Try()
        {
            int k = r.Next(100); if (work) { if (k < 58) return P(Trades) + P(TradeEnd); if (k < 68) return P(Family) + " " + P(new[] { "Works", "Yards", "Mills", "Docks", "Siding" }); k = r.Next(100); }
            if (office) { if (k < 50) return P(Town); if (k < 60) return P(Family) + " " + P(new[] { "Square", "Plaza", "Center", "Place", "Exchange", "Circle" }); k = r.Next(100); }
            if (dry && k < 26) return shore ? P(SpShore) : high ? P(SpHill) : P(SpLand); k = r.Next(100);
            if (rich && k < 26) return P(Rich) + (r.Next(3) == 0 ? "" : " " + P(RichEnd)); k = r.Next(100);
            return k < 24 ? Joined() : k < 34 ? Joined() + " " + End() : k < 56 ? P(Family) + " " + End() : k < 66 ? P(Word) + (r.Next(2) == 0 ? "" : " " + End()) : k < 76 ? P(The) : k < 88 ? P(Animal) + " " + P(Sight) : Street() + " " + End();
        }
        string best = null; int least = int.MaxValue; for (int i = 0; i < 60 && least > 0; i++) { string s = Try(); if (taken.Contains(s)) continue; var w = s.Split(' '); if (w.Distinct().Count() < w.Length) continue; int again = 0; for (int j = 0; j < w.Length; j++) again += w[j] == "The" ? 0 : words.GetValueOrDefault(w[j]) * (j == w.Length - 1 && w.Length > 1 ? 1 : 6); /* endings may come back, first words hardly ever */ if (again < least) { least = again; best = s; } }
        if (best != null) return best; foreach (string p in Side) { string s = p + " " + Joined(); if (!taken.Contains(s)) return s; } return $"{P(Family)} {h.Id}";
    }

    /// <summary>New names for all neighborhoods, the biggest first. Lines that carry the name of one are renamed with it.</summary>
    public void RenameHoods()
    {
        var was = Hoods.Where(h => h.Name != null).OrderByDescending(h => h.People + h.Jobs).Select(h => (h, n: h.Name)).ToList(); foreach (var (h, _) in was) h.Name = null; foreach (var (h, _) in was) h.Name = NameHood(h);
        foreach (var l in MyLines) if (was.Where(x => l.Name.EndsWith(x.n)).OrderByDescending(x => x.n.Length).FirstOrDefault() is { h: { } to } hit) l.Name = l.Name[..^hit.n.Length] + to.Name;
    }
}