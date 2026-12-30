using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Very big lots on a hillside. The two high schools are four hundred meters long and stand on ground that rises by 25 m, so one flat floor would end in cliffs.
/// Their ground is made of level or gently sloping floors with banks between them, after the real ground there. How much of the real fall a campus has goes by the
/// land it is put on: none on flat land, all of it where they really stand, or the other way round. It is kept in the seed of the building (0: none, 1 to 8: that many eighths, 9 to 16: the same upside down),
/// which is saved and shared anyway.
/// </summary>
public static class Terraces
{
    /// <summary>A floor in meters of the map around the campus: its middle has this height, Sx and Sz say how much it rises per meter to the right and to the front.</summary>
    public readonly record struct Pad(float X0, float Z0, float X1, float Z1, float H, float Sx = 0, float Sz = 0)
    {
        public float At(float x, float z) => H + Sx * (x - (X0 + X1) / 2) + Sz * (z - (Z0 + Z1) / 2); public float Off(float x, float z) => MathF.Sqrt(Sq(MathF.Max(0, MathF.Max(X0 - x, x - X1))) + Sq(MathF.Max(0, MathF.Max(Z0 - z, z - Z1)))); static float Sq(float v) => v * v;
    }
    public const int Steps = 8;

    /// <summary>The ground of one campus: heights at the crossings of lines along the edges of all floors, straight between them. Everything that stands or drives there asks G, so it matches the mesh.</summary>
    public sealed class Land
    {
        public readonly float Hw, Hd, Ox, Oz, Low, High; public readonly Pad[] Pads; public readonly float[] Xs, Zs; readonly float[,] _h; readonly int[,] _pad;
        /// <summary>table: real heights in decimeters, 25 m apart, the first one at tx, tz. ox, oz: from the middle of the map drawing to the middle of the lot. front: real height in the middle of the front edge.</summary>
        public Land(int w, int d, float ox, float oz, float front, Pad[] pads, string[] table, float tx, float tz)
        {
            Hw = w * W.Cell / 2; Hd = d * W.Cell / 2; Ox = ox; Oz = oz; Pads = pads; var t = Array.ConvertAll(table, r => Array.ConvertAll(r.Split(' '), int.Parse));
            float Real(float x, float z) { float fx = Math.Clamp((x - tx) / 25, 0, t[0].Length - 1.001f), fz = Math.Clamp((z - tz) / 25, 0, t.Length - 1.001f); int i = (int)fx, j = (int)fz; fx -= i; fz -= j; return Mathf.Lerp(Mathf.Lerp(t[j][i], t[j][i + 1], fx), Mathf.Lerp(t[j + 1][i], t[j + 1][i + 1], fx), fz) / 10; }
            float[] Lines(float half, float o, Func<Pad, (float, float)> of) { var l = new SortedSet<float> { -half - o, half - o }; foreach (var p in pads) { var (a, b) = of(p); if (MathF.Abs(a + o) < half) l.Add(a); if (MathF.Abs(b + o) < half) l.Add(b); } foreach (float v in Array.ConvertAll(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Range(1, (int)(half * 2 / 14))), i => -half - o + i * 14f)) { bool near = false; foreach (float q in l) if (MathF.Abs(q - v) < 6) near = true; if (!near) l.Add(v); } var r = new float[l.Count]; l.CopyTo(r); return r; }
            Xs = Lines(Hw, ox, p => (p.X0, p.X1)); Zs = Lines(Hd, oz, p => (p.Z0, p.Z1)); _h = new float[Xs.Length, Zs.Length]; _pad = new int[Xs.Length - 1, Zs.Length - 1];
            for (int i = 0; i < Xs.Length; i++) for (int j = 0; j < Zs.Length; j++)
            {
                float x = Xs[i], z = Zs[j], sum = 0.12f, h = Real(x, z) * 0.12f; bool on = false; foreach (var p in pads) { float o = p.Off(x, z); if (o < 0.001f) { h = p.At(x, z); sum = 1; on = true; break; } if (o < 14) { float q = (1 - o / 14) * (1 - o / 14) / o; sum += q; h += q * p.At(x, z); } }
                h = (on ? h : h / sum) - front; _h[i, j] = h; Low = MathF.Min(Low, h); High = MathF.Max(High, h);
            }
            for (int i = 0; i + 1 < Xs.Length; i++) for (int j = 0; j + 1 < Zs.Length; j++) { _pad[i, j] = -1; float x = (Xs[i] + Xs[i + 1]) / 2, z = (Zs[j] + Zs[j + 1]) / 2; for (int k = 0; k < pads.Length; k++) if (pads[k].Off(x, z) < 0.001f) { _pad[i, j] = k; break; } }
        }
        public float Node(int i, int j) => _h[i, j]; /// <summary>Which floor this square belongs to, or -1 for a bank.</summary>
        public int PadOf(int i, int j) => _pad[i, j];
        /// <summary>How far the ground lies over the middle of the front edge, at a spot in meters of the map drawing.</summary>
        public float G(float x, float z)
        {
            x = Math.Clamp(x, Xs[0], Xs[^1]); z = Math.Clamp(z, Zs[0], Zs[^1]); int i = Find(Xs, x), j = Find(Zs, z); float u = (x - Xs[i]) / (Xs[i + 1] - Xs[i]), v = (z - Zs[j]) / (Zs[j + 1] - Zs[j]), a = _h[i, j], b = _h[i + 1, j], c = _h[i + 1, j + 1], e = _h[i, j + 1];
            return u >= v ? a + (b - a) * u + (c - b) * v : a + (e - a) * v + (c - e) * u; // cut from the back left to the front right, as it is drawn
        }
        static int Find(float[] l, float v) { int a = 0, b = l.Length - 2; while (a < b) { int m = (a + b + 1) / 2; if (l[m] <= v) a = m; else b = m - 1; } return a; }
        /// <summary>In lot space.</summary>
        public float Lot(float x, float z) => G(x - Ox, z - Oz);
    }

    static readonly Dictionary<Look, Land> All = new() { [Look.LmDieguito] = Dieguito(), [Look.LmCostaCanyon] = Costa() };
    public static Land Of(Look l) => l >= Look.LmLeucadian ? All.GetValueOrDefault(l) : null;
    /// <summary>The share of the real fall this version has, from -1 to 1.</summary>
    public static float Fall(int seed) { int v = (int)((uint)seed % (Steps * 2 + 1)); return v <= Steps ? v / (float)Steps : -(v - Steps) / (float)Steps; }
    /// <summary>How deep the lowest floor lies under the middle of the front edge (0 or less) and how high the highest one over it.</summary>
    public static (float low, float high) Span(BuildingSpec s) { if (Of(s.Look) is not { } l) return (0, 0); float k = Fall(s.Seed); return k >= 0 ? (l.Low * k, l.High * k) : (l.High * k, l.Low * k); }

    /// <summary>The height of a lot at a place on the map. For everything but a campus on a slope that is Y.</summary>
    public static float Level(Building b, Vector2 p) { if (Of(b.Look) is not { } l || Fall(b.Spec.Seed) is not (not 0 and var k)) return b.Y; var v = p - b.Center; return b.Y + l.Lot(v.Dot(new Vector2(b.Front.Y, -b.Front.X)), v.Dot(b.Front)) * k; }
    /// <summary>How high the ground of the map may be there, whose points lie 4 m apart: under the lowest spot close by, so that it never comes through a bank.</summary>
    public static float Under(Building b, Vector2 p)
    {
        if (Of(b.Look) is not { } l || Fall(b.Spec.Seed) is not (not 0 and var k)) return b.Y - 0.1f; var v = p - b.Center; float x = v.Dot(new Vector2(b.Front.Y, -b.Front.X)), z = v.Dot(b.Front), m = l.Lot(x, z) * k; for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4; m = MathF.Min(m, l.Lot(x + 4.2f * MathF.Cos(a), z + 4.2f * MathF.Sin(a)) * k); } return b.Y + m - 0.1f;
    }
    /// <summary>The version of a look that fits the land under a lot best. y: height of the middle of its front edge.</summary>
    public static int SeedFor(HeightField h, Look look, int seed, Vector2[] q, float y)
    {
        if (Of(look) is not { } l) return seed; float up = 0, all = 0; for (int i = 0; i <= 12; i++) for (int j = 0; j <= 12; j++) { float u = i / 12f, v = j / 12f; var p = q[0].Lerp(q[1], u).Lerp(q[3].Lerp(q[2], u), v); float g = l.Lot((u * 2 - 1) * l.Hw, (1 - v * 2) * l.Hd), much = j == 0 ? 4 : 1; /* the edge on the street above all */ up += much * g * (h.Sample(p.X, p.Y) - y); all += much * g * g; }
        int k = Math.Clamp((int)MathF.Round(up / MathF.Max(all, 0.01f) * Steps), -Steps, Steps); return k >= 0 ? k : Steps - k;
    }

    /// <summary>Picks the version for the land a campus has just been put on.</summary>
    public static void Fit(City c, Building b) { if (Of(b.Look) != null) b.Spec = b.Spec with { Seed = SeedFor(c.Hf, b.Look, b.Spec.Seed, b.Ground, b.Y) }; }

    // ------------------------------------------------------------ the places, in meters around the middle of the school on the map (x to the east, z to the south)

    static Land Dieguito() => new(48, 46, 7, -68, 73.1f, new Pad[]
    {
        new(-199, 69.5f, -106.2f, 252, 68.8f), // track and field with its stand
        new(-195, 11.5f, -106.2f, 51, 72), new(-144, 51, -106.2f, 66.5f, 72), // tennis
        new(-197, -116, -118, 6, 74.65f, 0, -0.0287f), new(-118, -14, -99.8f, -4, 73.33f, 0, -0.0287f), // parking off Nardo Road and the way to it
        new(-105.4f, -4, -99.8f, 158, 72.2f, 0, -0.012f), new(-105.4f, 158, -94, 252, 70.4f, 0, -0.018f), // the lane past the stand
        new(-114, -108, -16, -18, 77.2f), new(0, -112, 80, -18, 83.6f), // baseball
        new(-90, 10, -42, 85, 75.2f), new(-42, 35, -3, 85, 75.2f), new(-40, -10, 34, 32, 78.4f), // courts and gyms, the halls behind
        new(-1, 42, 80, 117, 77.6f), new(-98.5f, 88, -57, 158, 72.8f), // the paved square with the L-shaped building, the round hall
        new(-23.5f, 120, 72, 200, 76.2f), new(-23.5f, 200, 47, 217, 76.2f), // the old main building with its courts
        new(75, 162, 145, 238, 79.6f), new(48, 209, 75, 238, 79.6f), // the new building on Santa Fe Drive and its square
        new(114, 83, 150, 153, 84), new(86, 46, 120, 97, 82.6f), new(91, -4, 122, 41, 85.2f), // classrooms and shops up the hill
        new(130, -110, 183, -62, 92), new(124, -14, 183, 68, 85.9f), // the yard of the school buses
        new(153, 88, 183, 172, 84.9f, 0, -0.016f), new(147.5f, 178, 172, 252, 83.3f, 0, -0.016f), new(-94, 171, -27.5f, 249, 71.47f, 0.035f, -0.018f), new(152.5f, 68, 166, 88, 85.74f, 0, -0.0167f), new(135, -62, 165, -14, 88.95f, 0, -0.127f), // staff parking, the big lot
    }, new[]
        {
            "772 773 777 783 789 795 805 818 832 847 861 876 894 913 931 944 952",
            "768 762 766 769 775 782 789 796 825 837 841 845 878 906 917 923 947",
            "762 759 763 765 768 772 776 779 819 836 837 839 870 894 917 921 944",
            "752 756 761 762 765 770 774 778 816 836 838 839 870 886 918 923 941",
            "732 729 741 756 763 768 774 777 808 832 836 840 863 873 894 924 939",
            "714 717 722 733 749 763 771 776 785 792 798 829 855 862 861 888 935",
            "702 711 718 725 734 750 756 772 782 790 791 812 838 853 856 869 927",
            "692 708 714 725 733 745 747 754 762 772 790 807 828 841 854 865 921",
            "686 694 694 710 725 744 746 750 755 769 780 784 819 841 851 864 914",
            "684 688 688 687 715 732 738 747 751 766 781 784 815 841 846 858 906",
            "684 688 688 688 712 728 735 745 750 760 779 788 797 821 846 859 899",
            "682 688 688 687 710 727 734 740 747 759 779 788 799 820 845 865 892",
            "682 688 688 687 710 721 727 733 745 757 775 786 796 807 836 858 881",
            "682 688 688 687 705 712 721 729 741 754 768 784 786 793 828 842 872",
            "681 688 688 687 697 702 713 724 738 751 767 789 789 791 824 836 861",
            "676 685 686 686 689 695 707 721 734 749 765 782 788 797 821 831 850",
            "670 671 674 677 682 690 702 716 729 742 755 768 782 795 809 823 838"
        }, -216, -133);
    // La Costa Canyon High School: x to the right and z to the front, which looks to the north-west down Maverick Way
    static Land Costa() => new(84, 48, -6, -63, 71.3f, new Pad[]
    {
        new(160, 47, 342, 146, 57.8f), new(133, 165, 342, 212, 68.9f), new(100, 184, 133, 212, 68.9f), // 0 the track, 1-2 tennis and ball courts
        new(56, 93, 130, 181, 68.5f), new(14, 130, 56, 196, 68.5f), new(24, 196, 64, 255, 69.9f, 0, 0.0475f), // 3 gym, 4 the circle, 5 Maverick Way
        new(-90, 55, 14, 118, 68.5f), new(-58, 118, 14, 150, 68.5f), // 6-7 offices
        new(-165, 122, -70, 200, 72.06f, -0.035f, 0.033f), new(-106, 156, 12, 255, 71.06f, -0.035f, 0.033f), new(-305, 123.5f, -165, 172, 76.22f, -0.042f, 0.033f), // 8-9 the big lot, 10 the lot on the hill
        new(-332, -97, -206, 117, 71), new(-206, -105, -128, 117, 71), // 11 classrooms, 12 the round halls
        new(-124, -57, -57, 15, 66.8f), new(-57, -26, 20, 24, 65.2f), // 13 food hall, 14 theater
        new(56, -33, 190, 72, 58.2f), new(38, -33, 54, 90, 63.9f, 0, 0.075f), new(216, -90, 342, 43, 56.6f), new(-57, 24, 20, 55, 66.85f, 0, 0.1065f), new(226, 146, 294, 163.6f, 62.2f, 0, 0.5f), // 15 soccer and softball, 16 the way down, 17 baseball, 18 the lawn before the theater, 19 the seats
    }, new[]
        {
            "921 898 855 806 750 711 697 702 718 742 785 820 853 855 835 814 783 743 697 657 614 565 502 458 452 459 468 463 455",
            "867 866 829 764 707 672 668 666 676 693 739 775 804 809 793 771 748 715 677 638 593 546 516 525 502 458 442 435 426",
            "799 819 782 709 699 695 685 674 663 654 686 720 735 738 737 718 697 672 646 607 571 536 545 554 550 535 505 472 441",
            "739 741 726 708 711 709 701 693 688 664 651 657 661 647 654 649 612 589 593 574 549 551 562 559 558 556 554 545 524",
            "754 741 730 722 711 710 706 699 695 670 662 648 613 601 600 605 608 577 547 550 560 568 566 563 561 561 562 562 559",
            "772 744 738 727 715 712 708 701 690 666 666 665 646 634 630 615 596 579 572 573 574 572 569 565 564 564 564 564 562",
            "783 753 737 727 722 711 708 706 705 683 667 665 648 646 646 641 597 583 581 579 576 574 571 569 568 565 565 564 562",
            "791 767 739 727 720 711 708 707 708 695 666 654 646 645 645 620 589 585 582 579 576 574 572 570 567 564 564 563 559",
            "793 772 738 728 723 716 708 703 697 685 672 662 655 653 653 646 594 585 582 580 578 575 575 573 570 569 569 563 562",
            "797 772 746 736 729 723 709 702 698 693 681 674 667 665 667 663 609 590 593 593 584 578 578 578 578 578 578 578 579",
            "802 771 752 738 733 729 704 701 696 692 686 684 681 673 675 673 627 617 618 592 579 578 578 579 579 579 579 578 591",
            "812 771 765 757 749 741 727 715 704 701 689 683 685 685 682 680 656 642 628 619 587 578 577 578 578 577 576 579 616",
            "834 791 784 778 769 759 748 737 726 712 699 684 683 689 687 690 683 675 658 653 647 636 634 634 637 636 631 637 662",
            "854 831 829 826 813 795 793 774 746 726 713 698 689 687 692 698 693 680 679 681 677 689 689 689 687 688 688 687 683",
            "895 900 899 893 871 876 883 853 794 744 728 713 700 691 694 701 700 683 683 691 693 696 696 697 696 697 695 694 694",
            "979 957 945 944 930 938 938 923 847 774 743 730 715 704 702 705 705 684 698 734 745 743 739 736 735 733 730 727 712",
            "1066 1043 1008 981 940 936 934 934 898 815 763 748 733 721 714 713 714 708 742 750 747 745 743 740 738 735 733 731 721",
            "1070 1058 1042 1009 949 934 923 917 910 854 784 764 749 737 728 726 727 734 750 747 745 746 739 737 735 732 730 727 722"
        }, -350, -150);
}

public sealed partial class City{
    /// <summary>How high the front of a lot stands: at its street, or on the ground when it has none.</summary>
    public float FrontHeight(Vector2[] q) { var m = (q[0] + q[1]) / 2; var e = Net.Nearest(m, 14, out float s, x => x.T.Zonable); return e != null ? e.HeightAt(s) + 0.08f : Math.Max(Hf.Sample(m.X, m.Y), W.Water + 0.6f) + 0.08f; }
}
