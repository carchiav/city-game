using System;
using Godot;

namespace CityGame;

/// <summary>Surface kinds of bld_uber.gdshader.</summary>
enum Kind : byte { Surface, Facade, Lawn, Parking, Sign, Lamp, Water, Beacon, Brand, Well }

/// <summary>How a vertex follows a lot whose corners were moved.</summary>
enum Fit : byte
{
    Warp = 0,      // stretches with the lot: ground, fences, street-wall buildings
    Rigid = 1,     // keeps its shape, moves and turns at the pivot, shrinks if the lot is narrow
    RigidTop = 2,  // same, but heights stay (equipment standing on a warped roof)
}

/// <summary>Everything the shader needs besides position, normal and uv.</summary>
struct Mat
{
    public byte R, G, B; public Tex Tex; public Kind Kind; public byte Style, Trim, Glow; public bool Paint;
    public float Bay, Floor;

    public Mat(Tex tex, uint rgb, bool paint = false)
    {
        this = default; Tex = tex; R = (byte)(rgb >> 16); G = (byte)(rgb >> 8); B = (byte)rgb; Paint = paint;
    }
    public Mat Tint(uint rgb) { var m = this; m.R = (byte)(rgb >> 16); m.G = (byte)(rgb >> 8); m.B = (byte)rgb; return m; }
    public Mat Mul(float k) { var m = this; m.R = Mulb(R, k); m.G = Mulb(G, k); m.B = Mulb(B, k); return m; }
    static byte Mulb(byte v, float k) => (byte)Math.Clamp(v * k, 0, 255);
    public Mat Facade(Fac style, Trim trim) { var m = this; m.Kind = Kind.Facade; m.Style = (byte)style; m.Trim = (byte)trim; return m; }
    public Mat As(Kind k, int style = 0) { var m = this; m.Kind = k; m.Style = (byte)style; return m; }
    public Mat Lit(float glow) { var m = this; m.Glow = (byte)Math.Clamp(glow * 255, 0, 255); return m; }
    public Mat WithTrim(Trim t) { var m = this; m.Trim = (byte)t; return m; }
    public Mat Unpainted() { var m = this; m.Paint = false; return m; }
}

/// <summary>Growable vertex and index arrays for one mesh. 36 bytes per vertex on the GPU.</summary>
sealed class MeshBuf
{
    public Vector3[] P = new Vector3[4096], N = new Vector3[4096];
    public Vector2[] U = new Vector2[4096], G = new Vector2[4096];
    public byte[] C0 = new byte[16384], C1 = new byte[16384], C2 = new byte[16384], C3 = new byte[16384];
    public int[] I = new int[12288];
    public int Verts, Indices; public Action<int> Watch;

    /// <summary>Only the size of what is added counts: corners go round and round in the first few thousand places. Set before Clear.</summary>
    public bool Mute; Vector3 _lo, _hi; bool _any;

    public void Clear() { Verts = Mute ? 64 : 0; Indices = 0; _any = false; }

    public int Add(Vector3 p, Vector3 n, Vector2 uv, Vector2 g, in Mat m, float ao, byte pivotX, byte pivotZ, byte flags, byte bays)
    {
        if (Mute) { if (!_any) { _lo = _hi = p; _any = true; } else { _lo = _lo.Min(p); _hi = _hi.Max(p); } if (Verts > 3000) Verts = 64; }
        if (Verts == P.Length) Widen(Verts * 2);
        int i = Verts++, k = i * 4; Watch?.Invoke(i);
        P[i] = p; N[i] = n; U[i] = uv; G[i] = g;
        C0[k] = m.R; C0[k + 1] = m.G; C0[k + 2] = m.B; C0[k + 3] = (byte)m.Tex;
        C1[k] = (byte)m.Kind; C1[k + 1] = m.Style; C1[k + 2] = (byte)Math.Clamp(m.Bay * 16 + 0.5f, 0, 255); C1[k + 3] = (byte)Math.Clamp(m.Floor * 32 + 0.5f, 0, 255);
        C2[k] = m.Trim; C2[k + 1] = (byte)Math.Clamp(ao * 255, 0, 255); C2[k + 2] = 0; C2[k + 3] = m.Glow;
        C3[k] = pivotX; C3[k + 1] = pivotZ; C3[k + 2] = (byte)(flags | (m.Paint ? 8 : 0)); C3[k + 3] = bays;
        return i;
    }

    void Widen(int c)
    {
        Array.Resize(ref P, c); Array.Resize(ref N, c); Array.Resize(ref U, c); Array.Resize(ref G, c);
        Array.Resize(ref C0, c * 4); Array.Resize(ref C1, c * 4); Array.Resize(ref C2, c * 4); Array.Resize(ref C3, c * 4);
    }
    public void Room(int verts, int indices)
    {
        if (Verts + verts > P.Length) Widen(Math.Max(Verts + verts, P.Length * 2)); if (Indices + indices > I.Length) Array.Resize(ref I, Math.Max(Indices + indices, I.Length * 2));
    }
    /// <summary>Adds a finished corner with its four custom values. Make Room first.</summary>
    public void Put(Vector3 p, Vector3 n, Vector2 uv, Vector2 g, uint c0, uint c1, uint c2, uint c3)
    {
        int i = Verts++, k = i * 4; P[i] = p; N[i] = n; U[i] = uv; G[i] = g; BitConverter.TryWriteBytes(C0.AsSpan(k, 4), c0); BitConverter.TryWriteBytes(C1.AsSpan(k, 4), c1); BitConverter.TryWriteBytes(C2.AsSpan(k, 4), c2); BitConverter.TryWriteBytes(C3.AsSpan(k, 4), c3);
    }

    /// <summary>Counter-clockwise seen from outside; Godot wants clockwise front faces, so the order is flipped here.</summary>
    public void Tri(int a, int b, int c)
    {
        if (Mute) return; if (Indices + 3 > I.Length) Array.Resize(ref I, I.Length * 2);
        I[Indices++] = a; I[Indices++] = c; I[Indices++] = b;
    }

    public Aabb Bounds()
    {
        if (Mute) return _any ? new Aabb(_lo, _hi - _lo) : default; if (Verts == 0) return default;
        Vector3 a = P[0], b = P[0];
        for (int i = 1; i < Verts; i++) { a = a.Min(P[i]); b = b.Max(P[i]); }
        return new Aabb(a, b - a);
    }

    const Mesh.ArrayFormat Format =
        (Mesh.ArrayFormat)((ulong)Mesh.ArrayFormat.FlagCompressAttributes
        | (ulong)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom0Shift
        | (ulong)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom1Shift
        | (ulong)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom2Shift
        | (ulong)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom3Shift);

    /// <summary>Height of a building in one byte, finer for low ones.</summary>
    static byte HeightCode(float height) => (byte)Math.Clamp(MathF.Sqrt(height * 160f) + 0.99f, 1, 255);
    /// <summary>Tells every corner how tall the building is.</summary>
    public void Tall(float height) { byte code = HeightCode(height); for (int i = 0; i < Verts; i++) C2[i * 4 + 2] = code; }

    public ArrayMesh ToMesh(Material mat, Godot.Collections.Dictionary lods = null)
    {
        if (Indices == 0) return new ArrayMesh(); using var arr = new Godot.Collections.Array(); using var _ = lods; // both have to outlive the call below: the engine reads them without holding on to them
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = P.AsSpan(0, Verts);
        arr[(int)Mesh.ArrayType.Normal] = N.AsSpan(0, Verts);
        arr[(int)Mesh.ArrayType.TexUV] = U.AsSpan(0, Verts);
        arr[(int)Mesh.ArrayType.TexUV2] = G.AsSpan(0, Verts);
        arr[(int)Mesh.ArrayType.Custom0] = C0.AsSpan(0, Verts * 4);
        arr[(int)Mesh.ArrayType.Custom1] = C1.AsSpan(0, Verts * 4);
        arr[(int)Mesh.ArrayType.Custom2] = C2.AsSpan(0, Verts * 4);
        arr[(int)Mesh.ArrayType.Custom3] = C3.AsSpan(0, Verts * 4);
        arr[(int)Mesh.ArrayType.Index] = I.AsSpan(0, Indices);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, lods, Format);
        if (mat != null) mesh.SurfaceSetMaterial(0, mat);
        return mesh;
    }
}
