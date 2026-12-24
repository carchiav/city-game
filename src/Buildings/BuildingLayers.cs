using Godot;

namespace CityGame;

/// <summary>Layers of the building texture arrays (assets/buildings/bld_*.res), in file order.</summary>
public enum Tex : byte
{
    Plain, Brick, Stone, Concrete, Plaster, Siding, Shingle, ClayTile, MetalRib, SeamRoof,
    Plank, Asphalt, Grass, Gravel, Paver, Cobble, Soil, Leaves, Coal, Solar,
    Panel, Ashlar, Door, GarageDoor, Stripe, Crops, Trash, Membrane,
    Count
}

public static class BuildingLayers
{
    /// <summary>Metres covered by one repeat of each layer (width, height).</summary>
    public static readonly Vector2[] Size =
    {
        new(2, 2),        // Plain
        new(0.95f, 1.2f), // Brick
        new(3.4f, 1.7f),  // Stone
        new(5, 2.5f),     // Concrete
        new(5, 2.5f),     // Plaster
        new(1.6f, 1.6f),  // Siding
        new(2, 2),        // Shingle
        new(2.9f, 3.9f),  // ClayTile
        new(2, 2),        // MetalRib
        new(1.8f, 1.8f),  // SeamRoof
        new(1.6f, 1.6f),  // Plank
        new(5, 5),        // Asphalt
        new(2.5f, 2.5f),  // Grass
        new(1.6f, 1.6f),  // Gravel
        new(2, 2),        // Paver
        new(1.5f, 1.5f),  // Cobble
        new(4, 4),        // Soil
        new(1.1f, 1.1f),  // Leaves
        new(2.2f, 2.2f),  // Coal
        new(1.05f, 1.72f), // Solar (one panel)
        new(3, 3),        // Panel
        new(2.4f, 2.4f),  // Ashlar
        new(1, 1),        // Door (whole door)
        new(1, 1),        // GarageDoor (whole door)
        new(1.2f, 1.2f),  // Stripe
        new(3, 3),        // Crops
        new(4, 4),        // Trash
        new(6, 6),        // Membrane
    };

    /// <summary>Words on the sign atlas, 4 columns by 16 rows, in file order.</summary>
    public const int SignCols = 4, SignRows = 16;
    public static readonly string[] Signs =
    {
        "CAFE", "BAKERY", "BOOKS", "PHARMACY",
        "FLORIST", "HARDWARE", "GROCERY", "BARBER",
        "DELI", "RECORDS", "BIKES", "TAILOR",
        "PIZZA", "NOODLES", "OPTICIAN", "TOYS",
        "SHOES", "FASHION", "JEWELLER", "GALLERY",
        "BAR & GRILL", "TEA ROOM", "LAUNDRY", "PHONES",
        "PETS", "GIFTS", "MARKET", "FURNITURE",
        "SPORTS", "ELECTRONICS", "KITCHENS", "GYM",
        "DINER", "BURGERS", "FUEL", "OPEN 24 H",
        "HOTEL", "POLICE", "FIRE STATION", "HOSPITAL",
        "CLINIC", "EMERGENCY", "SCHOOL", "HIGH SCHOOL",
        "COLLEGE", "LIBRARY", "CITY HALL", "MUSEUM",
        "BUS DEPOT", "PARKING", "STADIUM", "WATER",
        "0123456789", "BANK", "CINEMA", "TO LET",
        "LOADING", "DANGER", "RECYCLE", "POWER",
        "H", "+", "ARROW", "LOGO",
    };
}
