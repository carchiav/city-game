using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum BrandKind : byte
{
    Cafe, Bakery, Burgers, Noodles, Tacos, Pizza,                                   // food: small shop units
    Shoes, Fashion, Jewelry, Florist, Barber, Gallery,                              // style
    Books, Records, Toys, Pets, Bikes, Electronics, Phones, Hardware, Laundry, Convenience, // goods and errands
    Industry, Logistics, Design, AutoRepair,                                        // trades
    Clinic, Pharmacy, Optician,                                                     // health
    Grill, FineDining, Bar, Taproom, FoodHall, Grocery, Fuel, Bank, Gym, Cinema, Bowling, Furniture, Tires, CarWash, CarDealer, Hotel, Motel, Storage, Department, Law, Insurance, Software, Architects, Biotech,
    Count
}

/// <summary>Pictures the logos are drawn from (tests/BrandsBake.cs draws them).</summary>
public enum Sym : byte
{
    None, Mono, Cup, Kettle, Donut, Bread, Wheat, Burger, Bowl, Taco, Chili, Pizza, Fork, Pan, Egg, Glass, Beer, Barrel, Basket, Carrot, Apple, Leaf, Flower, Tulip, Acorn, Pine, Palm, Cactus, Mushroom, Sun, Moon, Star, Comet, Flame, Drop, Bolt, Wave, Mountain, Anchor,
    Bird, Owl, Fish, Paw, Cat, Dog, Bull, Moose, Fox, Pig, Rooster, Turtle, Moth, Elephant, Cross, Pill, Tooth, Heart, Coin, Column, Dumbbell, Reel, Ticket, Popcorn, Pin, Book, Quill, Disc, Note, Kite, Blocks, Wheel, Bike, Shoe, Boot, Hanger, Shirt, Diamond, Ring, Crown, Chair, Lamp, House, Plug, Phone, Hammer, Nut, Wrench, Gear, Tire, Bubbles, Car, Scissors, Comb, Washer, Sock, Glasses, Eye, Frame, Key, Bed, Lock, Box, Truck, Tag, Scales, Umbrella, Shield, Robot, Brackets, Pencil, Triangle, Compass, Helix, Flask, Arrow, Saw, Hex, Rings, Bars, Arch, Clock, Rocket,
    Count
}

/// <summary>An invented business. Id is also its cell on the logo atlas. Tier 1 is cheap and cheerful, 2 is middle, 3 is upscale. Colours are sRGB: sign board, lettering, second colour.</summary>
public readonly record struct Brand(int Id, string Name, BrandKind Kind, int Tier, bool Chain, uint Board, uint Ink, uint Accent, Sym Symbol, char Font, int Layout);

/// <summary>
/// Every business in the game. All names are made up. Chains turn up all over town, the others are one-offs.
/// The list is sorted by tier, then by pool, chains first, so the building shader can find the neighbors in a row of shops with a little arithmetic (see Slot).
/// After any change to the list run tests/BrandsBake.tscn again: the atlas follows the order.
/// </summary>
public static class Brands
{
    /// <summary>Groups that shops in one building are drawn from. Street is a mix of food, style, goods and health.</summary>
    public enum Pool { Street, Food, Style, Goods, Trades, Health }

    /// <summary>Atlas layout in pixels (2048 x 4096): sign cells of 256 x 64, then square logos of 48 x 48.</summary>
    public const int AtlasW = 2048, AtlasH = 4096, CellW = 256, CellH = 64, Cols = 8, IconSize = 48, IconCols = 42, IconTop = 3520, Max = 440;

    // Lines are: tier, * for a chain, name | symbol | font, layout, colours (one character each, see Palettes below and tests/BrandsBake.cs).
    static readonly (BrandKind kind, string list)[] Data =
    {
        (BrandKind.Cafe, "1*Wobbly Mug|Cup|B0R;1*Perky Pelican|Bird|S0M;1 Burnt Tongue Coffee|Cup|I6J;2*Copper Moth|Moth|g3q;2*Quiet Comet|Comet|o3c;2*Fourth Cup|Cup|a3b;2 Thimble & Steam|Kettle|p0e;3*Maison Vesper|Moon|132;3 Halden & Roe|None|541;3 Ninth Ember|Flame|830"),
        (BrandKind.Bakery, "1*Fritter Critter|Donut|N0F;1*Big Daft Donut|Donut|B9E;1 Crumbly Dan's|Bread|C0K;2*Golden Crumpet|Bread|k3j;2*Third Rise|Wheat|r3e;2 Hen & Hearth|Rooster|g0b;3*Maison Fenouil|Wheat|735;3 Grain d'Argent|None|648;3 Petit Corvin|Bird|132"),
        (BrandKind.Burgers, "1*Smash Goblin|Burger|N9L;1*Big Moose Burgers|Moose|I0A;1*Patty O'Matic|Burger|M1C;1*Rocket Bun|Rocket|S9E;1 Greasy Spaniel|Dog|K0B;2*Blue Heifer|Bull|r3h;2*Stack Theory|Burger|h3i;2*Good Cattle|Bull|g8e;2 Butcher's Nephew|Fork|k5k;3 Hereford Row|Bull|431;3 The Gilded Steer|Bull|337"),
        (BrandKind.Noodles, "1*Lucky Ladle|Bowl|S9A;1*Noodle Kaboom|Bowl|R1B;1 Steamy Dragon|Flame|J0N;2*Long Bowl|Bowl|h3d;2*Ginger Crane|Bird|p3b;2 Tangle & Broth|Bowl|a0a;3*Mizube|Wave|130;3 Silk Broth|None|846"),
        (BrandKind.Tacos, "1*Taco Meteor|Taco|N9O;1*Loopy Llama Tacos|Taco|J0G;1 Salsa Volcano|Chili|R0A;2*Casa Colibri|Bird|k3p;2*Dos Faroles|Lamp|m0d;2 Nopal Social|Cactus|c3m;3 Agave Sombra|Cactus|533"),
        (BrandKind.Pizza, "1*Pizza Banzai|Pizza|N9A;1*Slice Weasel|Pizza|S0D;1 Saucy Badger|Pizza|C0K;2*Soot & Basil|Flame|r3i;2*Nonna Brusca|Pizza|s0k;3 Forno Lucente|Arch|335;3 Farina Nera|None|941"),

        (BrandKind.Shoes, "1*Flip Flop Depot|Shoe|S0O;1*Stompers Outlet|Boot|I9J;1 Clogs & Dogs|Dog|C0I;2*Lace & Lark|Bird|o0r;2 Toe & Co.|Shoe|t7g;3*Harrow & Welt|Boot|535;3 Calzature Vianello|None|241;3 Cordwain|Shoe|437"),
        (BrandKind.Fashion, "1*Nearly New Nelly's|Shirt|K0E;1*Thrift Drift|Hanger|B0Q;1*Pants Planet|Star|S9M;1 Polyester Fever|Hanger|B0H;2*Linen & Larkspur|Flower|a4l;2*Blue Thistle|Flower|c3h;2*Denim Drifter|Shirt|h8h;2*Cotton Comet|Comet|o3r;2 Marmalade Row|None|k7j;3*Sable & Thread|None|542;3*Orsino Vale|None|211;3*Maison Corvelle|Crown|131;3 Vauquelin|None|646;3 Helianthe|Sun|332;3 Ashdown Tailors|Scissors|434;3 Nerith|None|816"),
        (BrandKind.Jewelry, "1*Bling Bonanza|Diamond|M9Q;1 Gold Goose Pawn|Coin|I0B;2*Silver Wren|Bird|a3c;2 Knot & Carat|Ring|c3n;3*Lumiere & Locke|Diamond|331;3*Thornbury Watches|Clock|534;3 Aurelienne|None|v11;3 Valmorin|Crown|132;3 Opaline|Ring|830"),
        (BrandKind.Florist, "1*Bloomin' Cheap|Flower|C9F;2*The Potted Fox|Fox|p3f;2*Stem & Story|Tulip|s0l;2 Fern & Fury|Leaf|r0a;3*Thorn & Tendril|Leaf|533;3 Maison Pivoine|Flower|735;3 Wild Anemone|Flower|136"),
        (BrandKind.Barber, "1*Buzz Cut Buddies|Scissors|I0P;1*Snip Snap Sue's|Scissors|B0F;1 Bad Hair Dave's|Comb|C0L;2*Fade & Feather|Comb|h3i;2*Red Razor Barbers|Scissors|r8d;2 Comb & Compass|Comb|k3q;3*Hollis & Blade|None|441;3 Salon Isaura|None|v12;3 Coiffure Delacey|None|145;3 Maison Frange|Comb|838"),
        (BrandKind.Gallery, "1 Big Eye Art Barn|Eye|C0G;2 Gallery Umber|Frame|a3e;2 Paperwhite Gallery|Flower|o4o;3*Galerie Sollers|None|816;3 Atrium Nine|Arch|132;3 Vitrine & Plinth|Frame|538;3 Foundry Row|None|149"),

        (BrandKind.Books, "1*Bent Spine Discount Books|Book|S6C;1 Musty Page|Book|K0R;2*Owl & Quill|Owl|g3a;2 The Inky Fox|Fox|k0d;2 Chapter & Worse|Book|a4b;3*Octavo House|Book|533;3 Vellum & Rook|Bird|937"),
        (BrandKind.Records, "1*Wax Attack|Disc|N9Q;1 Scratchy Vinyl Sal's|Disc|X0J;2*Groove Burrow|Disc|B0p;2 B-Side Beagle|Dog|p3j;3*Analog Parlour|Disc|131;3 Lacquer Room|None|847"),
        (BrandKind.Toys, "1*Toy Stampede|Blocks|R9O;1*Wacky Bucket|Blocks|N1L;2*Wind-Up Walrus|Fish|p0p;2*Kite & Kazoo|Kite|c0g;3 Petit Carrousel|Star|735"),
        (BrandKind.Pets, "1*Wag-O-Rama|Dog|B9C;2*The Good Gerbil|Paw|p3m;2*Tabby & Tux|Cat|c0r;2 Tails & Treaties|Dog|g3b;3*Hound & Heirloom|Dog|533;3 Maison Poodle|Paw|146"),
        (BrandKind.Bikes, "1*Wheelie Cheap|Bike|S9D;1 Rusty Spoke|Wheel|T0E;2*Gear & Gull|Bird|h3c;2 Derailleur Dan's|Bike|r0o;3*Cadence & Carbon|Wheel|831;3 Velo Corvina|Bike|736"),
        (BrandKind.Electronics, "1*Gizmo Gulch|Plug|S9J;1*Wired Wally's|Bolt|I0O;2*Voltberry|Bolt|h0n;2*Pixel Pantry|Blocks|o0i;3*Siskin Audio|Note|832;3 Tonmeister & Co.|Bars|131"),
        (BrandKind.Phones, "1*Dropped Call Repairs|Phone|S6A;1*Yak Shack Mobile|Phone|B0G;2*Hummingbird Mobile|Bird|o3p;2 Pocket Signal|Phone|h0g;3*Monolith Mobile|Hex|816"),
        (BrandKind.Hardware, "1*Bolt Bucket|Nut|I9E;1 Nuts & Dolts|Nut|K0H;2*Hammer & Heron|Hammer|r3f;2*Fix-It Fern|Leaf|t0m;3 Brasswork & Bell|Lamp|537"),
        (BrandKind.Laundry, "1*Sock Drop Laundromat|Sock|S6M;1*Bubbles O'Hoolihan|Bubbles|R0I;1 Odd Sock Laundry|Sock|C0F;2*Wash & Wander|Washer|o3h;2 Press & Parsley|Leaf|c3l;3 Valet & Thread|Hanger|534"),
        (BrandKind.Convenience, "1*Zip-N-Nab|Bolt|M9A;1*Quik Pickle|Basket|S0D;1*Midnight Muncher|Moon|N0Q;2*Corner Pigeon|Bird|t0h;2*Pop Inn|House|B0d;2*Little Errand|Basket|p3b;3*The Small Hours|Clock|131;3*Fetch Provisions|Dog|532;3 Parcel & Pear|Apple|735"),

        (BrandKind.Industry, "1*Sawdust Sam's|Saw|K0R;1*Glue Crew|Drop|S0J;1 Scrappy Lou's Metals|Nut|T6H;1 Odd Bolt Fabrication|Nut|I6E;1 Plywood Pete's|Saw|C0B;2*Tin Rooster Metalworks|Rooster|r3i;2*Tidybox Packaging|Box|o3j;2*Copperhead Electric|Bolt|h3q;2 Kiln & Clay Supply|Flame|k3e;2 Crooked Letter Printing|Mono|a3h;2 Millrace Joinery|Wave|g3m;3*Aerolith Instruments|Compass|831;3 Quillon Robotics|Robot|130;3 Finehollow Ceramics|Rings|938"),
        (BrandKind.Logistics, "1*Box Turtle Freight|Turtle|S0D;1*Toot Toot Freight|Truck|I9B;1 Lost & Shipped|Box|T0C;2*Long Goose Logistics|Bird|t3g;2*Tidewheel Freight|Wave|h3p;2 Pallet & Post|Box|r8a;3*Corvid Global|Bird|834"),
        (BrandKind.Design, "1 Print & Repent|Pencil|I0F;2 Loud Pencil|Pencil|p0j;2 Marmot & Muse|Pencil|k3n;3 Studio Ochre|Rings|135;3 Folded Light|Triangle|832;3 Nave & Field|Arch|146"),
        (BrandKind.AutoRepair, "1*Clunker Clinic|Wrench|S9A;1*Lug Nut Larry's|Nut|I0B;1*Honest Clank's|Wrench|K0C;1 Duct Tape Dave's|Wrench|T0J;2*Torque & Tandem|Gear|h3i;2*Piston & Pine|Pine|r3f;3*Apex & Atelier|Gear|831;3 Concours Autowerk|Car|434"),

        (BrandKind.Clinic, "1*Chomp Dental|Tooth|S0M;1*Ouchie Urgent Care|Cross|C0H;1*Walk-Right-In Clinic|Heart|E0D;2*Bright Molar Dental|Tooth|o3g;2*Maplekind Health|Heart|c3l;2*Harborwell Clinic|Cross|t3p;2 Tadpole Pediatrics|Fish|p0f;3*Solemere Health|Rings|130;3 Ivory & Vale Dental|Tooth|535;3 Serein Dermatology|Drop|836;3 Vale Orthopaedics|Arch|144"),
        (BrandKind.Pharmacy, "1*Sniffles Drugs|Pill|S9P;1*Cough & Carry|Pill|I0D;1*Pennywell Drugs|Cross|K0C;2*Tillwell Pharmacy|Cross|t3f;2*Bramblecare|Leaf|c0o;2 Sage & Mortar|Leaf|k3l;3*Linden Apothecary|Leaf|533;3 Botanica Lund|Flower|732"),
        (BrandKind.Optician, "1*Goggle Goose|Glasses|B9I;1 Blurry Burro Eyewear|Glasses|C6K;2*Owlsight|Owl|o0c;2 Lens & Lark|Glasses|g3b;3*Iris & Onyx|Eye|131;3 Lunettes Varenne|Glasses|642"),

        (BrandKind.Grill, "1*Hungry Hubcap|Wheel|M9A;1*Flip's Flapjacks|Pan|X0E;1*Rooster Rocket|Rooster|N9B;1*Biscuit Ranger|Star|K0N;1 Battered Cod Bros|Fish|I0C;2*Juniper Skillet|Pan|r3a;2*Blue Pickup Diner|Truck|s0h;2*Harvest Trestle|Wheat|k3m;2 The Maple Stool|Leaf|g3d;3 Hearth & Quail|Bird|535;3 Saltmarsh Table|Wave|138"),
        (BrandKind.FineDining, "2 Copper Damson|Apple|a3k;2 Lamplight Supper|Lamp|k3q;3 Ambre et Sel|None|641;3 The Pale Heron|Bird|332;3 Corvane|None|216;3 Eleven Plums|Apple|737;3 Lunessa|Moon|131;3 Tessera Nove|Diamond|839"),
        (BrandKind.Bar, "1*Last Call Larry's|Beer|X0Q;1 The Wobbly Stool|Beer|P0N;2*Moonshot Social|Moon|h3c;2 Fox & Foghorn|Fox|r5k;2 The Crooked Oar|Anchor|k3a;3 Velvet Ibis|Bird|737;3 Bar Lucerna|Glass|531"),
        (BrandKind.Taproom, "1*Dented Can Brewing|Beer|T6J;1*Rowdy Goose|Beer|N0E;1 Sudsy Mule|Beer|K0D;2*Iron Kite Brewing|Kite|h3i;2*Sleepy Bison|Bull|r0q;3 Barrel & Bittern|Barrel|533;3 Cask Nineteen|Barrel|431;3 Still Hollow|Pine|139"),
        (BrandKind.FoodHall, "1*Munch Depot|Fork|I9A;1 The Feed Trough|Pig|K0K;2*Forkyard|Fork|h0d;2 The Long Counter|Fork|r4b;2 Tray & Trestle Hall|Fork|k3f;3 The Provender|Wheat|533;3 Mercato Sereno|Arch|335;3 The Copper Pantry|Kettle|937"),
        (BrandKind.Grocery, "1*Penny Basket|Basket|S9A;1*Bag-a-Bunch|Basket|B0D;1*Nifty Turnip|Carrot|C9O;1 Canned Laughter Foods|Box|C6E;2*Greenbarrow Market|Leaf|r0f;2*Plum & Parcel|Apple|o0n;2*Daily Harrow|Wheat|t0m;2 Cornerstalk|Carrot|p3b;3*Field & Larder|Wheat|533;3*Verdance|Leaf|132;3 Orchard & Thyme|Apple|735"),
        (BrandKind.Fuel, "1*Vroom Juice|Drop|M9A;1*Turbo Turtle|Turtle|S9D;1*Fill Billy's|Drop|K0O;1*Hoot Fuel|Owl|I9J;2*Northspur|Star|h0h;2*Tern & Go Fuel|Bird|t0d;2*Mileway|Arrow|o0f;3*Tallwing|Moth|830;3*Lumarro|Bolt|136;3*Evenroad|Bars|834"),
        (BrandKind.Bank, "1*Piggy Trust|Pig|B0F;1*Cash Cabana|Coin|S9D;1*QuickBuck Loans|Coin|I9B;2*Old Ferry Bank|Anchor|g3h;2*First Hazelnut Bank|Acorn|a3a;2*Lantern Savings|Lamp|t3p;2*Common Penny|Coin|c3k;3*Aldous & Finch|None|543;3*Sterling Quay|Column|334;3*Montclave Reserve|Shield|431;3 Harrowgate Private|None|248"),
        (BrandKind.Gym, "1*Sweaty Yeti|Dumbbell|I9B;1*Grunt Works|Dumbbell|T9J;1 Big Gym Energy|Dumbbell|S0A;2*Iron Finch Fitness|Bird|h3i;2*Stride House|Shoe|o0o;2*Pulse Yard|Heart|t0d;3*Solenne Club|Sun|132;3*Atlas & Ivy|Leaf|533;3 The Marble Club|Column|848"),
        (BrandKind.Cinema, "1*MegaKernel 12|Popcorn|M9A;1*Kernel Kong|Popcorn|N9N;1*Dollar Reel|Reel|I0O;2*Big Dipper Cinemas|Star|o0c;2*Silver Owl Cinema|Owl|h3k;2*Marquee & Main|Ticket|r0d;3*Cine Aurore|Star|131;3*Argent Screening Rooms|None|847;3 The Orpheline|Moon|334"),
        (BrandKind.Bowling, "1*Gutter Gang|Pin|N9A;1*Thunder Gutter|Pin|M9G;1 Pinhead Lanes|Pin|S0O;2*Ten & Then Some|Pin|r0i;2*Moonball Lanes|Moon|B0c;2 Turkey Lane|Pin|s0d;3 The Gilded Pin|Pin|331;3 Lane & Lounge No. 9|None|547"),
        (BrandKind.Furniture, "1*Couch Potato Depot|Chair|S6E;1*Mattress Madhouse|Bed|R0A;1 Wobbly Table Warehouse|Chair|K6O;2*Oak & Otter|Chair|r3m;2*Nestwood|House|o3e;2*The Comfy Moose|Moose|k0b;3*Linnea Form|Chair|132;3 Casa Morvello|Arch|535;3 Studio Halvard|None|816;3 Walnut & Wool|Lamp|937"),
        (BrandKind.Tires, "1*Bald Tire Bob's|Tire|K0J;1*Flat Hat Tires|Tire|S9O;1 Tread Dread|Tire|T0A;2*Roundhouse Tire|Tire|h3c;2 Carousel Tire|Tire|r0i"),
        (BrandKind.CarWash, "1*Suds Monkey|Bubbles|B9M;1*Dirty Duck Car Wash|Bird|S6O;1*Splash Bandits|Drop|N9I;2*Bubble Harbor|Bubbles|o0h;2*Blue Otter Wash|Wave|t0p;3*The Detail Room|Car|831;3 Lustre Hand Wash|Drop|534"),
        (BrandKind.CarDealer, "1*Crazy Quentin's Cars|Car|I9B;1*Smiling Stan's Autos|Car|X0A;1*Bargain Buggy|Tag|S9O;1 Lemon Drop Motors|Car|C0L;2*Kestrel Motors|Bird|h0h;2*Plover Auto|Bird|t3e;2*Fairlead Motors|Star|o0i;3*Valcourt Motorcars|Shield|231;3*Nordlys Electric|Bolt|830;3 Aurelio Veicoli|None|716;3 Esmond & Pryce|Crown|433"),
        (BrandKind.Hotel, "1*Snoozewell Inn|Moon|S0C;1*Penny Pillow|Bed|B0G;1*Hotel Thriftwood|Bed|I0N;2*Harbor Lark Hotel|Bird|a3h;2*Merrimoor Hotel|Mountain|g3a;2*Merriwick House|Lamp|k3k;3*The Larkmoor|None|241;3*Palais Verane|Crown|331;3 The Aldergate|Arch|543;3 Hotel Marisande|None|v14;3 The Ostrander|None|842;3 Villa Corsara|Palm|535"),
        (BrandKind.Motel, "1*Zzz Motel|Moon|N9Q;1*Sleepy Cactus|Cactus|B0I;1 Dusty Boot Motel|Boot|P0R;1 Neon Coyote|Dog|M0J;2*Silver Saguaro|Cactus|s0p;2 Palm & Pine Motor Lodge|Palm|r6f;2 Lazy Heron Lodge|Bird|k3b;3*Mesa & Moon|Mountain|135;3 The Sundial Motor Club|Sun|539;3 Low Tide Lodge|Wave|730"),
        (BrandKind.Storage, "1*Stash-N-Dash|Box|I9O;1*Junk Trunk Storage|Elephant|S0E;1*Cram-It Storage|Box|N0D;2*Keybox Storage|Key|h0j;2*Cubby Hollow|Box|c3f;2*Attic Annex|House|r0d;3*The Archive Vaults|Lock|431;3 Strongroom & Co.|Key|538"),
        (BrandKind.Department, "1*Everything Elephant|Elephant|S9C;1*Jumbo Mumbo|Star|R9B;1*Dollar Dragon|Coin|N9D;1*Haul-It-All|Basket|I0A;1 Penny Pincher's Paradise|Coin|C6F;2*Hathersage|None|g7k;2*Linden & Loom|Leaf|a3f;2*Bellwether Home|House|o0g;3*Ravenel & Hythe|None|242;3*Galloway Court|Crown|331;3*Maison Delacourt|None|145;3 Ashcombe's|None|v13"),
        (BrandKind.Law, "1*Slip, Trip & Sue|Scales|I0B;1 Tickets Be Gone|Scales|S0A;2*Oakes Tarrow Law|Scales|g3c;2 Brindle & Stoat|None|a4a;3*Pemberthy Vane|None|248;3 Hargrove Sable LLP|None|541;3 Locke, Thorne & Quill|Quill|434"),
        (BrandKind.Insurance, "1*Whoops Insurance|Umbrella|C0M;1*Fender Bender Mutual|Car|S6O;2*Umbrella Oak|Umbrella|c3f;2*Hearthguard|House|t0h;3*Pallas Mutual|Owl|334;3 Bastion & Wey|Shield|432"),
        (BrandKind.Software, "1 Bugs & Features|Brackets|C0L;2*Kindly Robots|Robot|o0p;2*Gigaloaf|Bread|B0i;2 Paperplane Apps|Kite|t0h;3*Lumenfold|Triangle|830;3*Slantwise Systems|Bars|136;3 Quiet Kernel|Brackets|831;3 Orrery Labs|Rings|134"),
        (BrandKind.Architects, "2 Plumb & Level Architects|Triangle|h6b;2 Cantilever Club|Arch|o0i;3 Strand & Okoro|None|816;3 Atelier Monolit|Hex|131;3 Kessler Vand|None|849"),
        (BrandKind.Biotech, "1 Petri Dish & Co.|Flask|S0L;2*Mossbridge Bio|Leaf|c3a;2 GeneWillow|Helix|o0f;3*Nautilome|Helix|830;3*Cellune|Hex|132;3 Amaranth Bio|Flask|838"),
    };

    /// <summary>Sign colours: board, lettering, second colour. Capital letters are loud, small letters are middle of the road, figures are restrained.</summary>
    static uint[] Palette(char c) => c switch
    {
        'A' => new uint[] { 0xCE2A1E, 0xFFF2CC, 0xFFC21A }, 'B' => new uint[] { 0xFFC91C, 0x1D1D1B, 0xD62B1F }, 'C' => new uint[] { 0x0E5AA8, 0xFFFFFF, 0xFFC91C }, 'D' => new uint[] { 0x1F8A3B, 0xFFFFFF, 0xFFE14A }, 'E' => new uint[] { 0xEC641A, 0xFFFFFF, 0x2B1A10 }, 'F' => new uint[] { 0xD9287A, 0xFFFFFF, 0xFFE14A },
        'G' => new uint[] { 0x6B2C91, 0xFFE14A, 0xFFFFFF }, 'H' => new uint[] { 0xF2F0EA, 0xD62B1F, 0x1D1D1B }, 'I' => new uint[] { 0x008E8C, 0xFFFFFF, 0xFFD23F }, 'J' => new uint[] { 0x1B1B1B, 0xFFD21E, 0xE8402A }, 'K' => new uint[] { 0xFFF0CF, 0xB3261E, 0x2F6B3A }, 'L' => new uint[] { 0xA3CB2C, 0x1D2B12, 0xFFFFFF },
        'M' => new uint[] { 0x1E94CC, 0xFFFFFF, 0xF7E733 }, 'N' => new uint[] { 0x8C1C13, 0xFFD98A, 0xFFFFFF }, 'O' => new uint[] { 0xF5DE2E, 0x0E4F98, 0xD62B1F }, 'P' => new uint[] { 0xF4F4F1, 0x0E5AA8, 0xE8402A }, 'Q' => new uint[] { 0x24286B, 0xFF7AB8, 0x8CF2FF }, 'R' => new uint[] { 0x5A3A1E, 0xFFCF7D, 0xFFFFFF },
        'a' => new uint[] { 0x1F3D36, 0xF2EAD8, 0xE0A84E }, 'b' => new uint[] { 0xF2ECDF, 0x22303C, 0xC4553B }, 'c' => new uint[] { 0x22303C, 0xF4EEE1, 0x7FB5B5 }, 'd' => new uint[] { 0xB94E36, 0xFFF6E8, 0x22303C }, 'e' => new uint[] { 0xE6D4AF, 0x4A2E20, 0xA8512F }, 'f' => new uint[] { 0x2E5E4E, 0xF6F1E4, 0xF0C05A },
        'g' => new uint[] { 0xF5F4F0, 0x1F4E79, 0xF08A24 }, 'h' => new uint[] { 0x1F4E79, 0xFFFFFF, 0x8CC8E8 }, 'i' => new uint[] { 0x3A3A3C, 0xFFFFFF, 0xF26B4E }, 'j' => new uint[] { 0xECBB55, 0x2B2B2B, 0xFFFFFF }, 'k' => new uint[] { 0x7A2E3A, 0xF7E9DC, 0xE3B778 }, 'l' => new uint[] { 0xDCE8E0, 0x22493F, 0xD9703F },
        'm' => new uint[] { 0x4F6D4A, 0xFAF6EA, 0xE9C46A }, 'n' => new uint[] { 0x5C4B7D, 0xF5EEFA, 0xF2B5A7 }, 'o' => new uint[] { 0xF4F4F2, 0x2B2B2B, 0x3BA58B }, 'p' => new uint[] { 0x0F6E84, 0xFFFFFF, 0xFFCB77 }, 'q' => new uint[] { 0x2B2B2B, 0xF0D9A8, 0xC98A4B }, 'r' => new uint[] { 0xF1C4B8, 0x3B2A3A, 0xFFFFFF },
        '1' => new uint[] { 0x16181B, 0xE9E4D8, 0xB89B5E }, '2' => new uint[] { 0xEFECE5, 0x1B1B1D, 0x8C7A55 }, '3' => new uint[] { 0x20302B, 0xE8E2D2, 0xA9905A }, '4' => new uint[] { 0x1C2333, 0xEDEAE2, 0x9FB0C8 }, '5' => new uint[] { 0xDFD7C9, 0x3A2F28, 0x8C5A3C }, '6' => new uint[] { 0xF3F3F2, 0x2A2A2C, 0x9A9A9C },
        '7' => new uint[] { 0x3B2A2A, 0xEADBC8, 0xB98D6B }, '8' => new uint[] { 0xC9CDC9, 0x23282A, 0x5B6B66 }, '9' => new uint[] { 0x4A4F4B, 0xF1EEE6, 0xC8B88A }, '0' => new uint[] { 0x10262E, 0xD9E4E2, 0x6FA3A8 },
        _ => throw new ArgumentException($"no palette {c}")
    };

    static int PoolOf(BrandKind k) => k <= BrandKind.Pizza ? 0 : k <= BrandKind.Gallery ? 1 : k <= BrandKind.Convenience ? 2 : k <= BrandKind.AutoRepair ? 3 : k <= BrandKind.Optician ? 4 : 5;

    public static readonly Brand[] All = Load();
    /// <summary>First brand of tier 2 and of tier 3.</summary>
    static readonly int Tier2 = Array.FindIndex(All, b => b.Tier == 2), Tier3 = Array.FindIndex(All, b => b.Tier == 3);
    /// <summary>Per tier and pool: first chain, number of chains, first one-off, number of one-offs.</summary>
    static readonly Vector4I[] Pools = MakePools();
    /// <summary>Brands of one kind and tier; chains are in four times.</summary>
    static readonly int[][] Shelf = MakeShelves();

    static Brand[] Load()
    {
        var l = new List<Brand>();
        foreach (var (kind, list) in Data)
            foreach (var line in list.Split(';'))
            {
                var p = line.Split('|'); var c = Palette(p[2][2]);
                l.Add(new Brand(0, p[0].Substring(2), kind, p[0][0] - '0', p[0][1] == '*', c[0], c[1], c[2], Enum.Parse<Sym>(p[1]), p[2][0], p[2][1] - '0'));
            }
        return l.OrderBy(b => b.Tier).ThenBy(b => PoolOf(b.Kind)).ThenBy(b => b.Chain ? 0 : 1).Select((b, i) => b with { Id = i }).ToArray();
    }

    static Vector4I[] MakePools()
    {
        var r = new Vector4I[15];
        for (int t = 0; t < 3; t++) for (int p = 0; p < 5; p++)
            {
                var c = All.Where(b => b.Tier == t + 1 && PoolOf(b.Kind) == p).ToArray(); int n = c.Count(b => b.Chain); r[t * 5 + p] = new(c[0].Id, n, c[0].Id + n, c.Length - n);
            }
        return r;
    }

    static int[][] MakeShelves()
    {
        var r = new int[(int)BrandKind.Count * 3][];
        for (int k = 0; k < (int)BrandKind.Count; k++) for (int t = 0; t < 3; t++) r[k * 3 + t] = All.Where(b => (int)b.Kind == k && b.Tier == t + 1).SelectMany(b => Enumerable.Repeat(b.Id, b.Chain ? 4 : 1)).ToArray();
        return r;
    }

    // ------------------------------------------------------------ who moves in where

    static readonly BrandKind[] Street = { BrandKind.Cafe, BrandKind.Bakery, BrandKind.Burgers, BrandKind.Noodles, BrandKind.Tacos, BrandKind.Pizza, BrandKind.Shoes, BrandKind.Fashion, BrandKind.Jewelry, BrandKind.Florist, BrandKind.Barber, BrandKind.Books, BrandKind.Records, BrandKind.Toys, BrandKind.Pets, BrandKind.Bikes, BrandKind.Electronics, BrandKind.Phones, BrandKind.Hardware, BrandKind.Laundry, BrandKind.Convenience, BrandKind.Pharmacy, BrandKind.Optician, BrandKind.Gallery },
        Firms = { BrandKind.Law, BrandKind.Insurance, BrandKind.Software, BrandKind.Design, BrandKind.Architects }, Towers = { BrandKind.Bank, BrandKind.Insurance, BrandKind.Law, BrandKind.Software }, Trade = { BrandKind.Industry, BrandKind.Industry, BrandKind.Logistics, BrandKind.Design };

    /// <summary>Kinds of business that suit a building; null when it has no brand sign.</summary>
    static BrandKind[] KindsFor(Look look, int seed)
    {
        switch (look)
        {
            case Look.ShopSmall or Look.MixedUse or Look.LiveWork or Look.ApartmentTower or Look.ApartmentMid or Look.MixedTall: return Street;
            case Look.Diner: int v = BuildingFactory.VariantOf(look, seed) % 3; return v == 1 ? One(BrandKind.Fuel) : v == 0 ? One(BrandKind.Grill) : new[] { BrandKind.Burgers, BrandKind.Pizza, BrandKind.Tacos };
            case Look.StripMall: return new[] { BrandKind.Grocery, BrandKind.Department, BrandKind.Electronics, BrandKind.Furniture, BrandKind.Pets, BrandKind.Hardware, BrandKind.Gym };
            case Look.Hotel: return One(BrandKind.Hotel);
            case Look.OfficeSmall: return new[] { BrandKind.Law, BrandKind.Insurance, BrandKind.Architects, BrandKind.Design, BrandKind.Clinic };
            case Look.OfficeLow or Look.OfficePark: return Firms;
            case Look.OfficeMid or Look.OfficeTower or Look.OfficeHigh or Look.OfficeBlock: return Towers;
            case Look.TechCampus: return new[] { BrandKind.Software, BrandKind.Biotech };
            case Look.Workshop: return new[] { BrandKind.Industry, BrandKind.AutoRepair };
            case Look.LightFactory or Look.Factory: return One(BrandKind.Industry);
            case Look.FlexIndustrial: return Trade;
            case Look.OfficeWarehouse: return new[] { BrandKind.Logistics, BrandKind.Logistics, BrandKind.Industry, BrandKind.Electronics };
            case Look.Warehouse or Look.Distribution or Look.Refinery: return One(BrandKind.Logistics);
            case Look.GasStation: return One(BrandKind.Fuel);
            case Look.Convenience: return One(BrandKind.Convenience);
            case Look.FastFood: return new[] { BrandKind.Burgers, BrandKind.Burgers, BrandKind.Tacos, BrandKind.Grill, BrandKind.Pizza, BrandKind.Noodles };
            case Look.CoffeeDrive: return new[] { BrandKind.Cafe, BrandKind.Cafe, BrandKind.Bakery };
            case Look.Grocery: return One(BrandKind.Grocery);
            case Look.BigBox: return new[] { BrandKind.Department, BrandKind.Hardware, BrandKind.Electronics, BrandKind.Furniture };
            case Look.Pharmacy: return One(BrandKind.Pharmacy);
            case Look.BankBranch: return One(BrandKind.Bank);
            case Look.AutoRepair: return new[] { BrandKind.AutoRepair, BrandKind.Tires };
            case Look.CarWash: return One(BrandKind.CarWash);
            case Look.CarDealer: return One(BrandKind.CarDealer);
            case Look.Gym: return One(BrandKind.Gym);
            case Look.Cinema: return One(BrandKind.Cinema);
            case Look.BowlingAlley: return One(BrandKind.Bowling);
            case Look.Taproom: return new[] { BrandKind.Taproom, BrandKind.Taproom, BrandKind.Bar };
            case Look.PatioRestaurant: return new[] { BrandKind.FineDining, BrandKind.FineDining, BrandKind.Grill, BrandKind.Noodles, BrandKind.Pizza, BrandKind.Tacos };
            case Look.FoodHall: return One(BrandKind.FoodHall);
            case Look.Showroom: return new[] { BrandKind.Furniture, BrandKind.Furniture, BrandKind.Electronics, BrandKind.Bikes };
            case Look.BoutiqueRow: return new[] { BrandKind.Fashion, BrandKind.Shoes, BrandKind.Jewelry, BrandKind.Florist, BrandKind.Gallery };
            case Look.Flagship: return new[] { BrandKind.Fashion, BrandKind.Fashion, BrandKind.Shoes, BrandKind.Jewelry, BrandKind.Electronics };
            case Look.DepartmentStore: return One(BrandKind.Department);
            case Look.Motel: return One(BrandKind.Motel);
            case Look.SelfStorage: return One(BrandKind.Storage);
            case Look.MedicalPlaza: return One(BrandKind.Clinic);
            default: return null;
        }
    }
    static readonly BrandKind[][] Single = Enumerable.Range(0, (int)BrandKind.Count).Select(k => new[] { (BrandKind)k }).ToArray();
    static BrandKind[] One(BrandKind k) => Single[(int)k];

    /// <summary>True when buildings of this kind carry a brand.</summary>
    public static bool Has(Look look) => KindsFor(look, 0) != null;

    /// <summary>Pool that the second and later shops of a building are drawn from. The model writes the same pool into its signs.</summary>
    public static Pool PoolFor(Look look) => look switch { Look.FoodHall => Pool.Food, Look.BoutiqueRow => Pool.Style, Look.FlexIndustrial => Pool.Trades, Look.MedicalPlaza => Pool.Health, _ => Pool.Street };

    /// <summary>
    /// The business in a building; the same building always gets the same one. slot 0 is the main sign, higher slots are the other shops in the row.
    /// Three quarters of the brands match the wealth, the rest come from the tier next to it. BuildingView passes the Id of slot 0 to the shader.
    /// </summary>
    public static Brand For(Look look, int wealth, int seed, int slot = 0)
    {
        var kinds = KindsFor(look, seed); if (kinds == null) return All[0];
        uint h = (uint)seed * 2654435761u + (uint)look * 40503u + 77u; uint Next(uint n) { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h >> 4) % n; } Next(1); Next(1);
        int tier = Math.Clamp(wealth, 1, 3); uint spill = Next(16); if (tier == 1) tier = spill < 2 ? 2 : 1; else if (tier == 2) tier = spill < 2 ? 1 : spill < 4 ? 3 : 2; else tier = spill < 3 ? 2 : 3;
        uint first = Next((uint)kinds.Length), pick = Next(65536); int id = 0;
        for (int near = 0; near < 3; near++) // a kind without a brand in this tier passes on to the next kind, then to the tier next door
        {
            int t = near == 0 ? tier : near == 1 ? (tier == 1 ? 2 : tier - 1) : (tier == 2 ? 3 : 2); bool found = false;
            for (int i = 0; i < kinds.Length && !found; i++) { var s = Shelf[(int)kinds[(first + i) % kinds.Length] * 3 + t - 1]; if (s.Length > 0) { id = s[pick % s.Length]; found = true; } }
            if (found) break;
        }
        return All[Slot(id, slot, PoolFor(look))];
    }

    static readonly int[] Mix = { 0, 1, 2, 0, 4, 2, 1 };
    /// <summary>Brand Id of a later shop, worked out from the first one alone. brand_at() in bld_uber.gdshader does exactly the same.</summary>
    public static int Slot(int id, int slot, Pool pool)
    {
        if (slot <= 0) return id;
        int t = id < Tier2 ? 0 : id < Tier3 ? 1 : 2, p = pool == Pool.Street ? Mix[(id + slot) % 7] : (int)pool - 1; var r = Pools[t * 5 + p]; int k = id * 5 + slot;
        bool chain = r.W == 0 || r.Y > 0 && (id + slot * 3) % 4 != 0; int first = chain ? r.X : r.Z, n = chain ? r.Y : r.W, b = first + k % n; return b == id ? first + (k + 1) % n : b;
    }

    /// <summary>Name of the business in a building.</summary>
    public static string NameFor(Look look, int wealth, int seed) => For(look, wealth, seed).Name;

    // ------------------------------------------------------------ for the shader

    public static int[] PoolTable() => Pools.SelectMany(v => new[] { v.X, v.Y, v.Z, v.W }).ToArray();
    public static Vector2I Tiers => new(Tier2, Tier3);
    /// <summary>One column per brand: board, lettering, second colour, and the brightest of them for neon.</summary>
    public static ImageTexture Colors()
    {
        var img = Image.CreateEmpty(512, 4, false, Image.Format.Rgba8); static Color C(uint v) => new((v << 8) | 255); static float L(uint v) => C(v).Luminance;
        foreach (var b in All) { img.SetPixel(b.Id, 0, C(b.Board)); img.SetPixel(b.Id, 1, C(b.Ink)); img.SetPixel(b.Id, 2, C(b.Accent)); img.SetPixel(b.Id, 3, C(new[] { b.Board, b.Ink, b.Accent }.OrderByDescending(v => L(v) + 0.5f * C(v).S).First())); }
        return ImageTexture.CreateFromImage(img);
    }
}