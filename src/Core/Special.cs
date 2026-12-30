using System;
using System.Collections.Generic;
using System.Linq;

namespace CityGame;

/// <summary>A building there is only one kind of. Unique ones are put up by the player, one of each in a city; rare ones turn up by themselves now and then between ordinary buildings of low and medium zones.</summary>
public sealed record SpecialDef(Look Look, string Name, string Blurb, string Group, Dev Dev, int W, int D, float Height, int Homes, int Jobs, double Cost)
{
    public bool Rare; /* may be built again and again, in any size and with more or fewer floors */ public bool Many; /* stands in the water with its front at a street on the shore */ public bool Water; /* no building: a sign over a street, or one on a post in its median (StreetSigns.cs) */ public bool Street, Median; public int W1, D1; /* rare ones fit lots from W by D up to W1 by D1 */ public int MaxW => Math.Max(W, W1); public int MaxD => Math.Max(D, D1); /* smaller than the usual size W by D, for those that come in many */ public int W0, D0; public int MinW => W0 > 0 ? W0 : W; public int MinD => D0 > 0 ? D0 : D;
    /// <summary>How much people like to live near it: added to the land value around, like a landmark of the city but smaller.</summary>
    public float Value => Rare || Many ? 0 : 0.16f; public float Radius => 420;
    /// <summary>How much of the homes, jobs and price of the usual size a building has. Only those that come in many sizes differ.</summary>
    public float Share(int stage, float area) => Many && !Street ? area / (W * D * 64f) * Lot.CampusFloors(Look, stage) / Lot.CampusFloors(Look, 4) : 1;
}

public static class Special
{
    public const string Landmarks = "Landmarks", Campus = "Campus", Signs = "Signs"; static SpecialDef G(Look l, string name, string blurb, int w, float h, double millions, bool median = false) => new(l, name, blurb, Signs, Dev.CS1, w, 1, h, 0, 0, millions * 1e6) { Street = true, Median = median };
    static SpecialDef U(Look l, string name, string blurb, string group, Dev d, int w, int dp, float h, int homes, int jobs, double millions) => new(l, name, blurb, group, d, w, dp, h, homes, jobs, millions * 1e6);
    static SpecialDef Odd(Look l, string name, string blurb, Dev d, int w0, int w1, int d0, float h, int homes, int jobs) => new(l, name, blurb, "Rare", d, w0, d0, h, homes, jobs, homes * 520000 + jobs * 60000) { Rare = true, W1 = w1, D1 = 6 };

    public static readonly SpecialDef[] All =
    {
        U(Look.UqStacked, "Stacked boxes", "Seven colored boxes piled up like toys, each turned a little, with a garden on every roof.", "Apartments", Dev.R2, 5, 5, 50, 68, 0, 44),
        U(Look.UqTwist, "Twisting tower", "Every floor is turned a little further than the one below. The top looks the other way than the front door.", "Apartments", Dev.R3, 4, 4, 86, 96, 0, 98),
        U(Look.UqTerraces, "Terrace gardens", "A hill of homes. Every one has a garden on the roof of the neighbors below.", "Apartments", Dev.R3, 6, 5, 27, 52, 0, 47),
        U(Look.UqSilos, "Grain silo lofts", "Four old silos with windows cut into them. The rooms are round, the furniture is not.", "Apartments", Dev.R2, 5, 4, 36, 48, 0, 27),
        U(Look.UqGate, "The Gate", "Two towers that hold four floors and a roof garden between them, high over the street.", "Apartments", Dev.R3, 7, 4, 62, 190, 0, 150),
        U(Look.UqPainted, "Painted row", "Narrow houses in seven colors, wall to wall. Everybody stops for a picture.", "Apartments", Dev.R3, 6, 4, 15, 14, 0, 16),
        U(Look.UqContainers, "Container village", "Homes made of shipping containers, stacked four high. Cheap, quick and cheerful.", "Apartments", Dev.R1, 5, 4, 14, 38, 0, 11),
        U(Look.UqMission, "Mission court", "White walls, clay roofs, palms and a fountain, with a bell tower at the corner.", "Apartments", Dev.R2, 6, 5, 21, 40, 0, 24),
        U(Look.UqCapsules, "Capsule tower", "Small white capsules bolted to a core, each with one round window and one tenant.", "Apartments", Dev.R1, 3, 3, 50, 104, 0, 32),
        U(Look.UqForest, "Vertical forest", "More trees than tenants. Its balconies hold as much green as a small wood.", "Apartments", Dev.R3, 4, 4, 72, 88, 0, 92),

        U(Look.UqMarket, "Iron market hall", "A hall of iron and glass, a hundred stalls and the smell of fresh bread.", "Shops and food", Dev.CS2, 8, 5, 20, 0, 150, 31),
        U(Look.UqCarousel, "Grand carousel", "Painted horses under a striped roof, with music until late.", "Shops and food", Dev.CS2, 4, 4, 13, 0, 14, 5.5),
        U(Look.UqRocket, "Rocket diner", "Burgers under a rocket that never took off.", "Shops and food", Dev.CS1, 5, 5, 23, 0, 32, 7),
        U(Look.UqPagoda, "Pagoda tea house", "Five curved roofs, one above the other, over a pond and a quiet garden.", "Shops and food", Dev.CS3, 4, 4, 29, 0, 26, 12),
        U(Look.UqPalace, "Movie palace", "A thousand lights around the door and one very big screen.", "Shops and food", Dev.CS2, 5, 5, 25, 0, 60, 22),
        U(Look.UqDonut, "The Big Donut", "You can see it from the highway. That is the idea.", "Shops and food", Dev.CS1, 3, 4, 17, 0, 12, 3.2),
        U(Look.UqWindmill, "Windmill bakery", "It still grinds its own flour when the sea breeze comes in.", "Shops and food", Dev.CS2, 4, 4, 25, 0, 18, 6),
        U(Look.UqShip, "The Stranded Ship", "A restaurant that looks like an ocean liner, a good way from the water.", "Shops and food", Dev.CS3, 7, 3, 24, 0, 74, 18),
        U(Look.UqCubes, "Cube store", "Glass and golden cubes with a few left out. Nobody knows where the stairs are.", "Shops and food", Dev.CS3, 4, 4, 23, 0, 110, 38),
        U(Look.UqClock, "Clock tower arcade", "Two floors of small shops under a clock that the whole district goes by.", "Shops and food", Dev.CS2, 5, 4, 40, 0, 84, 26),

        U(Look.UqPyramid, "Glass pyramid", "Fifteen floors of offices. The boss has the smallest one, at the very top.", "Offices", Dev.CO3, 6, 6, 62, 0, 780, 240),
        U(Look.UqRing, "The Ring", "One round building with a park inside. The way to a meeting is always the same length.", "Offices", Dev.CO3, 9, 9, 19, 0, 1150, 310),
        U(Look.UqWedge, "The Wedge", "Thirteen floors that come to a point at the corner, as narrow there as a doorway.", "Offices", Dev.CO2, 4, 5, 52, 0, 420, 88),
        U(Look.UqEgg, "The Pinecone", "A round glass tower that is widest in the middle, with a spiral of darker glass.", "Offices", Dev.CO3, 5, 5, 104, 0, 1500, 420),
        U(Look.UqBrewery, "Old brewery", "A brick castle that once brewed beer. Small firms moved in, and the chimney stayed.", "Offices", Dev.CO2, 7, 5, 36, 0, 260, 44),
        U(Look.UqBiodomes, "Garden domes", "Desks between palms under three glass domes. The meeting room has frogs.", "Offices", Dev.CO3, 8, 6, 15, 0, 300, 86),
        U(Look.UqInverted, "Upside-down pyramid", "Wider with every floor, and in its own shade all day.", "Offices", Dev.CO2, 5, 5, 41, 0, 460, 118),
        U(Look.UqDeco, "Golden spire", "Thirty-one floors in steps, with a golden crown and a needle on top.", "Offices", Dev.CO3, 5, 5, 138, 0, 1350, 360),

        // Landmarks of San Diego, drawn after the real ones; sizes from maps, prices are my estimates of what it would cost to build them today.
        U(Look.LmHotelDel, "Hotel del Coronado", "White walls, red roofs and a ballroom like a circus tent. When it opened in 1888 it was the biggest resort in the world.", Landmarks, Dev.CS3, 22, 18, 51, 0, 1300, 780),
        U(Look.LmMidway, "USS Midway", "An aircraft carrier that sailed for 47 years and is a museum now. Needs a street along the shore, with water behind.", Landmarks, Dev.CS2, 15, 40, 57, 0, 290, 520) with { Water = true },
        U(Look.LmStarOfIndia, "Star of India", "An iron sailing ship from 1863 that still puts to sea now and then. Needs a street along the shore, with water behind.", Landmarks, Dev.CS2, 5, 12, 38, 0, 24, 28) with { Water = true },
        U(Look.LmCrystalPier, "Crystal Pier", "White cottages on a wooden pier. Guests fall asleep over the surf. Needs a street along the shore, with water behind.", Landmarks, Dev.CS3, 5, 32, 12, 0, 22, 34) with { Water = true },
        U(Look.LmCalifornia, "California Tower", "A bell tower and a tiled dome, built for the exposition of 1915. A museum about people lives below.", Landmarks, Dev.CS3, 9, 9, 63, 0, 110, 165),
        U(Look.LmBotanical, "Botanical Building", "Ferns and orchids under a dome of thin wooden strips, with a lily pond in front.", Landmarks, Dev.CS2, 12, 14, 19, 0, 16, 32),
        U(Look.LmOrgan, "Organ Pavilion", "A pipe organ outdoors, with columns on both sides. There is a free concert every Sunday.", Landmarks, Dev.CS2, 12, 11, 22, 0, 9, 21),
        U(Look.LmMission, "Mission San Diego de Alcala", "The first of the Californian missions. Five bells hang in its wall.", Landmarks, Dev.CS2, 9, 9, 18, 0, 14, 24),
        U(Look.LmLighthouse, "Old Point Loma Lighthouse", "It stood so high that fog often hid the lamp, so a new one was built further down.", Landmarks, Dev.CS1, 4, 4, 15, 0, 5, 3.4),
        U(Look.LmPalomar, "Palomar Observatory", "The dome turns with the sky. For decades it held the largest telescope there was.", Landmarks, Dev.CO3, 7, 7, 41, 0, 45, 230),
        U(Look.LmCabrillo, "Cabrillo Monument", "The captain who sailed into the bay in 1542 looks out over it.", Landmarks, Dev.CS1, 4, 4, 9, 0, 3, 2.8),
        U(Look.LmSalk, "Salk Institute", "Two rows of laboratories, a bare court between them and a thread of water that points at the ocean.", Landmarks, Dev.CO3, 14, 18, 18, 0, 1000, 310),
        U(Look.LmGeisel, "Geisel Library", "Eight floors of books held up by concrete arms, wider in the middle than at the foot.", Landmarks, Dev.CO3, 10, 10, 40, 0, 310, 270),
        U(Look.LmTemple, "San Diego Temple", "White spires beside the highway, lit all night.", Landmarks, Dev.CS2, 10, 9, 58, 0, 50, 140),
        U(Look.LmCoaster, "Giant Dipper", "A wooden roller coaster by the beach, from 1925. You hear it before you see it.", Landmarks, Dev.CS1, 18, 8, 23, 0, 70, 26),
        U(Look.LmDepot, "Santa Fe Depot", "Two domes of colored tiles, one great arch and a hall with wooden beams. Trains have stopped here since 1915.", Landmarks, Dev.CS2, 7, 20, 30, 0, 130, 72),
        U(Look.LmBallpark, "Downtown ballpark", "Forty thousand seats, a lawn behind center field and an old brick warehouse for a foul pole.", Landmarks, Dev.CS3, 27, 26, 45, 0, 1400, 960),
        U(Look.LmConvention, "Convention center", "White sails on the roof and a glass hall as long as three blocks.", Landmarks, Dev.CO2, 40, 14, 38, 0, 1700, 880),
        U(Look.LmCounty, "County building", "Palms in front, the bay behind and a tower with a tiled cap in the middle.", Landmarks, Dev.CO2, 16, 10, 52, 0, 760, 190),
        U(Look.LmElCortez, "El Cortez", "Once the hotel with the best view in town, now apartments. The red sign on the roof stayed.", Landmarks, Dev.R3, 6, 6, 62, 85, 0, 82),
        U(Look.LmObelisk, "One America Plaza", "The tallest tower of San Diego, folded to a point at the top. The trolley stops at its foot.", Landmarks, Dev.CO3, 7, 7, 153, 0, 2300, 430),
        U(Look.LmEmerald, "Emerald Plaza", "Seven hexagons of different heights with slanted tops that glow green at night.", Landmarks, Dev.CO3, 8, 8, 135, 0, 1900, 360),
        U(Look.LmHarborHotels, "Harbor towers", "Two hotel towers with green roofs, right on the bay.", Landmarks, Dev.CS3, 14, 9, 158, 0, 1500, 640),
        U(Look.LmMcParlane, "McParlane & Associates", "Mechanical engineers in a low, pale building on Viewridge Avenue, behind a bank full of trees.", Landmarks, Dev.CO2, 9, 9, 6, 0, 60, 9.5),
        U(Look.LmLibrary, "Central Library", "Nine floors of books under a dome of steel lattice that was never meant to keep the rain out.", Landmarks, Dev.CO2, 11, 7, 61, 0, 240, 260),
        U(Look.LmShell, "The Shell", "White rings around a stage, a lawn full of chairs and the bay behind it.", Landmarks, Dev.CS3, 8, 10, 19, 0, 60, 98),
        U(Look.LmAirSpace, "Air and Space Museum", "A round hall from the fair of 1935, built like a gear wheel. A black spy plane stands at the door.", Landmarks, Dev.CS2, 13, 14, 28, 0, 90, 120),
        U(Look.LmSerra, "Serra Museum", "White walls and a tower on the hill where San Diego began.", Landmarks, Dev.CS2, 12, 6, 22, 0, 12, 26),
        U(Look.LmImmaculata, "The Immaculata", "A blue dome and a tall bell tower high over Mission Valley.", Landmarks, Dev.CS2, 7, 10, 51, 0, 20, 85),
        U(Look.LmBalboa, "Balboa Theatre", "A playhouse from 1924 with a dome of colored tiles at the corner.", Landmarks, Dev.CS2, 6, 4, 34, 0, 70, 48),
        U(Look.LmLouisBank, "Louis Bank of Commerce", "Granite, bay windows and two little towers from 1888, the first stone building in town.", Landmarks, Dev.CO2, 2, 4, 27, 0, 40, 14),
        U(Look.LmLeucadian, "The Leucadian", "A low bar on the coast highway with three stripes, a pool table and a sign you can read from the beach. Open since 1954.", Landmarks, Dev.CS1, 5, 6, 10, 0, 14, 5.5),
        U(Look.LmCostaCanyon, "La Costa Canyon High School", "A high school on a ridge in Carlsbad, home of the Mavericks. Solar roofs shade its parking lots. It counts as a high school.", Landmarks, Dev.CO2, 84, 48, 18, 0, 140, 260),
        U(Look.LmDieguito, "San Dieguito Academy", "A high school on a hillside in Encinitas, home of the Mustangs, with students in class since 1936. It counts as a high school.", Landmarks, Dev.CO2, 48, 46, 14, 0, 130, 210),
        // Places people here know (Buildings/LotLandmarkI.cs and LotLandmarkJ.cs)
        U(Look.LmPaloma, "La Paloma Theatre", "A movie palace from 1928 with a tiled booth, a small tower and one screen. Surf films still sell it out.", Landmarks, Dev.CS2, 5, 4, 12, 0, 22, 9),
        U(Look.LmKeno, "Captain Keno's", "A great shingled roof, cheap steaks and a bar that knew everybody. Open from 1970 until 2024.", Landmarks, Dev.CS1, 7, 5, 10, 0, 34, 6.5),
        U(Look.LmAlila, "Alila Marea", "A hotel of concrete and walnut wood that steps down the bluff toward the ocean, with a stair to the beach.", Landmarks, Dev.CS3, 10, 26, 16, 0, 260, 170),
        U(Look.LmKraken, "The Kraken", "A roadside bar under tall palms, one road away from the surf. Live music most nights.", Landmarks, Dev.CS1, 5, 4, 7, 0, 18, 4),
        U(Look.LmChartHouse, "Chart House", "White stone, a low shingled roof and tables so close to the water that the waves spray the glass.", Landmarks, Dev.CS2, 6, 4, 9, 0, 75, 14),
        U(Look.LmKook, "Cardiff Kook", "A bronze surfer on a block of granite, not quite in balance. The artist called it Magic Carpet Ride.", Landmarks, Dev.CS1, 2, 2, 6, 0, 2, 1),
        U(Look.LmDelMar, "Del Mar racetrack", "A mile of track near the beach with its long grandstand, rows of stables and the halls of the county fair.", Landmarks, Dev.CS3, 80, 92, 44, 0, 1800, 520),
        U(Look.LmTermOne, "San Diego airport, Terminal 1", "The new terminal: a long hall of glass, gates on both sides and a road on two levels in front.", Landmarks, Dev.CS2, 116, 44, 25, 0, 5200, 3000),
        U(Look.LmTermTwo, "San Diego airport, Terminal 2", "Two wings and a great glass front with slanted piers. Planes to everywhere park around it.", Landmarks, Dev.CO2, 103, 73, 19, 0, 5400, 2100),
        U(Look.LmRunwayW, "San Diego airport, runway west", "The west half of the busiest single runway in the country, with its taxiways. It fits end to end with the east half.", Landmarks, Dev.CS2, 184, 28, 6, 0, 2, 240),
        U(Look.LmRunwayE, "San Diego airport, runway east", "The east half of the runway, where planes come in low over the houses. It fits end to end with the west half.", Landmarks, Dev.CS2, 175, 28, 6, 0, 2, 240),
        U(Look.LmOrchid, "The Orchid", "Three narrow floors in gray with a slanted roof and wooden fins, on Adams Avenue.", Landmarks, Dev.R3, 2, 5, 15, 5, 6, 5.5),
        U(Look.LmLestatA, "Lestat's in Normal Heights", "The first of the three coffee houses. Open all day and all night, with a stage next door.", Landmarks, Dev.CS1, 3, 4, 8, 0, 20, 3.6),
        U(Look.LmLestatB, "Lestat's on Park", "A coffee house in a red corner building in University Heights, with umbrellas along the sidewalk.", Landmarks, Dev.CS1, 3, 3, 8, 0, 16, 3.2),
        U(Look.LmLestatC, "Lestat's in Hillcrest", "A coffee house behind red window frames in an old brick front, open around the clock.", Landmarks, Dev.CS1, 2, 4, 10, 0, 18, 3.8),
        U(Look.LmFashion, "Fashion Valley", "An open-air mall on two floors in Mission Valley, with big stores at every corner.", Landmarks, Dev.CS3, 55, 41, 17, 0, 5500, 1400),
        U(Look.LmMissionMall, "Mission Valley mall", "The white mall from 1961 beside Interstate 8, with shops raised over the parking.", Landmarks, Dev.CS2, 59, 36, 20, 0, 3500, 420),
        U(Look.LmUtcMall, "Westfield UTC", "Shops, terraces and gardens under the open sky in University City, with a dining hall in the middle.", Landmarks, Dev.CS3, 60, 68, 18, 0, 5500, 1500),
        U(Look.LmLafayette, "The Lafayette Hotel", "White columns and brick from 1946, with a famous pool in the courtyard behind.", Landmarks, Dev.CS3, 11, 12, 17, 0, 210, 48),
        U(Look.LmNorthPark, "North Park Theatre", "A theater from 1929 at University and 29th, with a tall upright sign and little towers along its roof.", Landmarks, Dev.CS2, 4, 8, 20, 0, 60, 16),
        U(Look.LmSeaport, "Seaport Village", "Low shingled shops around ponds and paths beside the bay, with a lighthouse and an old carousel.", Landmarks, Dev.CS2, 22, 17, 17, 0, 650, 95),
        U(Look.LmSdsu, "San Diego State University", "Arches, red roofs and a white bell tower on the mesa. It counts as a college.", Landmarks, Dev.CO3, 58, 65, 41, 0, 8000, 1900),
        U(Look.LmElCamino, "Encinitas Ranch Town Center", "Big stores and small ones around a wide parking lot at El Camino Real and Leucadia Boulevard.", Landmarks, Dev.CS2, 43, 49, 13, 0, 1400, 190),

        // The university on the mesa (Buildings/LotCampus.cs). The last four may be built as often as one likes.
        U(Look.UcUnion, "Student center", "A square with a fountain, terraces to sit on, and food on every side of it.", Campus, Dev.CS2, 14, 23, 20, 0, 520, 190),
        U(Look.UcPortal, "Engineering gate", "Seven floors with an arch through them. A small blue house came down crooked on the roof and was left there.", Campus, Dev.CO3, 13, 11, 40, 0, 820, 230),
        U(Look.UcTheater, "Campus theater", "A stage between the eucalyptus, with a tower that lifts whole houses off it.", Campus, Dev.CS2, 9, 8, 25, 0, 90, 68),
        U(Look.UcArena, "Campus arena", "Five thousand seats under steel trusses. On the days between, everybody comes to the gym.", Campus, Dev.CS2, 21, 13, 24, 0, 240, 145),
        U(Look.UcHospital, "Blue glass hospital", "Ten floors in two long curves, with a pad for the helicopter. A place to work: it does not count as a hospital of the city.", Campus, Dev.CO3, 13, 12, 50, 0, 2100, 940),
        U(Look.UcSunBird, "Bird on the arch", "All the colors there are, and a golden crown. Students hang things on it.", Campus, Dev.CS1, 3, 3, 12, 0, 2, 1.6),
        U(Look.UcConcrete, "Concrete hall", "Lecture halls of the seventies: columns below, deep windows above. Comes in any size.", Campus, Dev.CO2, 7, 5, 26, 0, 260, 58) with { Many = true, W0 = 4, D0 = 3, W1 = 14, D1 = 12 },
        U(Look.UcScience, "Science hall", "Laboratories behind ribbons of glass, with more machines on the roof than anywhere else.", Campus, Dev.CO3, 9, 7, 31, 0, 480, 145) with { Many = true, W0 = 5, D0 = 4, W1 = 17, D1 = 16 },
        U(Look.UcHall, "Residence hall", "Long wings with stripes of color around a lawn. Quiet hours begin at eleven.", Campus, Dev.R1, 8, 6, 25, 120, 0, 52) with { Many = true, W0 = 4, D0 = 3, W1 = 16, D1 = 14 },
        U(Look.UcTower, "Residence tower", "Fifteen floors of students, and an ocean view for whoever studies longest.", Campus, Dev.R1, 5, 4, 50, 130, 0, 60) with { Many = true, W1 = 12, D1 = 12 },

        // Signs over streets, drawn after the ones in San Diego County (Buildings/LotStreetSignsA.cs). Prices are my estimates.
        G(Look.SgEncinitas, "Encinitas sign", "White letters on green under a steel arch. The first one went up over the coast highway in 1928, this copy in 2000.", 3, 10, 0.42),
        G(Look.SgCarlsbad, "Carlsbad sign", "A blue ribbon on a white truss over the boulevard by the sea. The first one hung there in the thirties.", 3, 9, 0.38),
        G(Look.SgNorthPark, "North Park sign", "One post of tiles and silver, with the name on both sides. Stands in a median.", 2, 9, 0.29, true),
        G(Look.SgNormalHeights, "Normal Heights sign", "A turquoise neon sign that hangs on cables over Adams Avenue.", 3, 11, 0.24),
        G(Look.SgHillcrest, "Hillcrest sign", "Pink neon on cables between two poles. The first one went up in 1940.", 3, 11, 0.24),
        G(Look.SgKensington, "Kensington sign", "White letters on dark green, red neon at night.", 3, 10, 0.2),
        G(Look.SgUniversity, "University Heights sign", "A red streetcar rides on a blue arch, with an ostrich on each pole. There was an ostrich farm here once.", 3, 13, 0.36),
        G(Look.SgGaslamp, "Gaslamp Quarter sign", "The way into the old part of downtown, with scrolls and golden letters.", 3, 12, 0.55),
        G(Look.SgLittleItaly, "Little Italy sign", "Blue letters on a pale oval between two tiled posts.", 3, 10, 0.46),
        G(Look.SgBoulevard, "The Boulevard sign", "Tall thin neon letters on a turquoise post. Stands in a median.", 2, 11, 0.32, true),
        G(Look.SgBarrio, "Barrio Logan sign", "Gold letters on a dark red arch, with steps like an old temple on both sides.", 3, 11, 0.65),
        G(Look.SgOldTown, "Old Town sign", "An iron arch on white pillars at the way into the oldest streets of the city.", 3, 9, 0.6),
        G(Look.SgConvoy, "Convoy sign", "Six colored letters, one above the other. Stands in a median.", 1, 11, 0.45, true),
        G(Look.SgEscondido, "Escondido sign", "Green ribs like a fan over Grand Avenue.", 3, 11, 0.5),
        G(Look.SgThirdAvenue, "Third Avenue sign", "A bronze arch with a round seal, the door to downtown Chula Vista.", 3, 11, 0.5),
        G(Look.SgElCajon, "El Cajon sign", "A green arch over Main Street with red neon rays.", 3, 11, 0.5),
        G(Look.SgLaMesa, "La Mesa Village sign", "A dark arch over the boulevard that calls the town the jewel of the hills.", 3, 10, 0.44),
        G(Look.SgVista, "Vista sign", "An iron arch on stone pillars with a sun on top.", 3, 11, 0.5),
        G(Look.SgPointLoma, "Point Loma sign", "Silver handwriting on a white post with a lamp. Stands in a median.", 2, 9, 0.26, true),
        G(Look.SgOwn, "Neighborhood sign", "Says the name of the neighborhood you put it in. As many as you like.", 3, 9, 0.22) with { Many = true },

        Odd(Look.RareRuin, "Half-collapsed house", "One half fell down years ago. Somebody still lives in the other.", Dev.R1, 2, 3, 3, 7, 1, 0),
        Odd(Look.RareTrailer, "Trailer on a lot", "A silver trailer, an awning and a family of plastic flamingos.", Dev.R1, 2, 3, 3, 4, 1, 0),
        Odd(Look.RareBoat, "Upside-down boat house", "Its roof went to sea for forty years.", Dev.R2, 2, 3, 3, 8, 1, 0),
        Odd(Look.RareTiny, "Tiny house village", "Six little cabins around one path and one picnic table.", Dev.R1, 3, 4, 4, 5, 6, 0),
        Odd(Look.RareDome, "Dome house", "Made from a kit in the seventies. No picture hangs straight.", Dev.R2, 2, 3, 3, 8, 1, 0),
        Odd(Look.RareContainer, "Container house", "Two shipping containers, one across the other, with a deck on top.", Dev.R2, 2, 3, 3, 7, 1, 0),
        Odd(Look.RareVictorian, "Painted Victorian", "Five colors of paint, a round tower and a porch with a swing.", Dev.R3, 2, 3, 4, 16, 1, 0),
        Odd(Look.RareSkinny, "Skinny house", "Four floors on the width of a driveway.", Dev.R3, 1, 2, 3, 15, 1, 0),
        Odd(Look.RareInfill, "Crooked infill", "Eight flats in a gap where a garage stood, every floor shifted a little.", Dev.R2, 2, 3, 3, 16, 8, 0),
        Odd(Look.RareChapel, "Chapel flats", "Seven flats in an old chapel. The one in the steeple has the best view.", Dev.R2, 3, 4, 4, 22, 7, 0),
        Odd(Look.RareBoarded, "Boarded-up shops", "Two of three doors are nailed shut and covered in murals. The deli in the last one holds out.", Dev.CS1, 2, 4, 3, 6, 0, 4),
    };

    static readonly Dictionary<Look, SpecialDef> ByLook = All.ToDictionary(d => d.Look);
    public static SpecialDef Of(Look l) => l >= Look.UqStacked ? ByLook.GetValueOrDefault(l) : null;
    public static IEnumerable<SpecialDef> Unique => All.Where(d => !d.Rare && !d.Street); /* what the tray shows under one heading, signs too */ public static IEnumerable<SpecialDef> Tray(string group) => All.Where(d => d.Group == group && !d.Rare);
    public static bool IsHome(Look l) => Of(l) is { Homes: > 0 };

    /// <summary>One building in this many is an odd one, where a low or medium zone has any for that crowd.</summary>
    public const int RareOne = 42;
    /// <summary>Odd buildings for a zone and a crowd. A ruin or boarded-up shops only where land is cheap.</summary>
    public static Look[] RareFor(Zone z, Dev d, float land) => (z, d) switch
    {
        (Zone.ResLow, Dev.R1) => land < 0.42f ? new[] { Look.RareRuin, Look.RareTrailer, Look.RareTiny } : new[] { Look.RareTrailer, Look.RareTiny }, (Zone.ResLow, Dev.R2) => new[] { Look.RareBoat, Look.RareDome, Look.RareContainer }, (Zone.ResLow, Dev.R3) => new[] { Look.RareVictorian, Look.RareSkinny },
        (Zone.ResMed, Dev.R1) => new[] { Look.RareTiny }, (Zone.ResMed, Dev.R2) => new[] { Look.RareInfill, Look.RareChapel }, (Zone.ResMed, Dev.R3) => new[] { Look.RareSkinny, Look.RareVictorian },
        (Zone.ComLow or Zone.ComMed, Dev.CS1) when land < 0.45f => new[] { Look.RareBoarded }, _ => Array.Empty<Look>()
    };
}
