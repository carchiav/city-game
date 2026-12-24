using System;

namespace CityGame;

/// <summary>Facts about the baked people: who they are and how the animation texture is laid out.</summary>
public partial class PedRenderer
{
    public static readonly AvatarInfo[] Avatars =
    {
        new("Business_Female_01", true, AvatarStyle.Business),
        new("Business_Female_03", true, AvatarStyle.Business),
        new("Business_Male_01", false, AvatarStyle.Business),
        new("Business_Male_04", false, AvatarStyle.Business),
        new("Construction_Male_02", false, AvatarStyle.Construction),
        new("Delivery_Male_01", false, AvatarStyle.Delivery),
        new("Female_Adult_01", true, AvatarStyle.Casual),
        new("Female_Adult_03", true, AvatarStyle.Casual),
        new("Female_Adult_05", true, AvatarStyle.Casual),
        new("Female_Adult_08", true, AvatarStyle.Casual),
        new("Female_Adult_11", true, AvatarStyle.Casual),
        new("Male_Adult_02", false, AvatarStyle.Casual),
        new("Male_Adult_04", false, AvatarStyle.Casual),
        new("Male_Adult_07", false, AvatarStyle.Casual),
        new("Male_Adult_10", false, AvatarStyle.Sports),
        new("Male_Adult_13", false, AvatarStyle.Casual),
        new("Medical_Female_01", true, AvatarStyle.Medical),
        new("Sports_Male_01", false, AvatarStyle.Sports),
    };

    // Animation texture: one row per frame, clips stacked, each clip ends with a copy of its first frame.
    // Indexed by PedAnim. Must match tests/tools/PedBake.cs.
    public static readonly int[] ClipFrames = { 36, 32, 40, 96, 40, 96, 40, 40, 80 };
    public static readonly int[] ClipRow = { 0, 37, 70, 111, 208, 249, 346, 387, 428 };
    public const int AnimRows = 208, AllRows = 509; // the rest is worked out by PedPoses
}
