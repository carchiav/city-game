using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// More poses for the baked people, worked out from the ones they have: sitting, sitting with a phone, both hands on a railing, and talking with the hands.
/// The animation texture holds, for every frame and bone, the matrix that takes a corner of the mesh from its rest pose to where it belongs. Hips, knees,
/// ankles, shoulders, elbows and wrists are the points where two such matrices always agree; bending happens around them.
/// </summary>
static class PedPoses
{
    const int Pelvis = 1, Spine = 2, Bones = 53; const float Seat = 0.455f;
    /// <summary>Upper arm, forearm, hand with its fingers up to Last; thigh, shin, foot, toes. Side: +1 for the left, which is +x for somebody who looks along +z.</summary>
    readonly record struct Limb(int Root, int Upper, int Lower, int End, int Last, float Side);
    static readonly Limb[] Arms = { new(7, 8, 9, 10, 25, 1), new(26, 27, 28, 29, 44, -1) }, Legs = { new(Pelvis, 45, 46, 47, 48, 1), new(Pelvis, 49, 50, 51, 52, -1) };
    static Texture2DArray _made;

    /// <summary>The same texture with rows for the made poses below the baked ones.</summary>
    public static Texture2DArray With(Texture2DArray baked)
    {
        if (_made != null && GodotObject.IsInstanceValid(_made)) return _made; int layers = baked.GetLayers(), w = baked.GetWidth(); var all = new Godot.Collections.Array<Image>(); if (w != Bones * 3 || baked.GetHeight() != PedRenderer.AnimRows) return baked;
        var work = new Maker[layers]; for (int a = 0; a < layers; a++)
        {
            var img = baked.GetLayerData(a); if (img == null || img.IsEmpty() || img.GetFormat() != Image.Format.Rgbah) return baked; // no graphics card, as in headless tests
            var old = img.GetData(); var data = new byte[w * 8 * PedRenderer.AllRows]; Array.Copy(old, data, w * 8 * PedRenderer.AnimRows); work[a] = new Maker(data, a);
        }
        System.Threading.Tasks.Parallel.ForEach(work, m => m.Make()); foreach (var m in work) all.Add(Image.CreateFromData(w, PedRenderer.AllRows, false, Image.Format.Rgbah, m.Data)); var t = new Texture2DArray(); t.CreateFromImages(all); return _made = t;
    }

    sealed class Maker
    {
        readonly byte[] _d; public byte[] Data => _d; readonly Vector3[] _v; readonly byte[] _b, _w; readonly Transform3D[] _m = new Transform3D[Bones]; readonly Dictionary<(int, int), Vector3> _joint = new();
        public Maker(byte[] data, int avatar)
        {
            _d = data; var arr = GD.Load<Mesh>($"res://assets/people/ped_{avatar:00}_1.res").SurfaceGetArrays(0); _v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); _b = arr[(int)Mesh.ArrayType.Custom0].AsByteArray(); _w = arr[(int)Mesh.ArrayType.Custom1].AsByteArray();
        }
        void Joints()
        {
            var v = _v; var b = _b; var w = _w; foreach (var l in Arms) { Find(l.Root, l.Upper); Find(l.Upper, l.Lower); Find(l.Lower, l.End); } foreach (var l in Legs) { Find(l.Root, l.Upper); Find(l.Upper, l.Lower); Find(l.Lower, l.End); }

            // The point that both bones carry to the same place in every frame. Where that leaves a line open, as in a knee, the skin around the joint decides.
            void Find(int p, int c)
            {
                var guess = Vector3.Zero; float sum = 0; for (int i = 0; i < v.Length; i++) { float x = 0, y = 0; for (int k = 0; k < 4; k++) { if (b[i * 4 + k] == p) x += w[i * 4 + k] / 255f; if (b[i * 4 + k] == c) y += w[i * 4 + k] / 255f; } guess += v[i] * (x * y); sum += x * y; } if (sum > 0) guess /= sum;
                const float hold = 0.02f; var ata = new Basis(Vector3.Right * hold, Vector3.Up * hold, Vector3.Back * hold); var atb = guess * hold; for (int row = 0; row < PedRenderer.AnimRows; row += 3) { var m = Read(p, row); var n = Read(c, row); var a = new Basis(m.Basis.X - n.Basis.X, m.Basis.Y - n.Basis.Y, m.Basis.Z - n.Basis.Z); var at = a.Transposed(); var q = at * a; ata = new Basis(ata.X + q.X, ata.Y + q.Y, ata.Z + q.Z); atb += at * (n.Origin - m.Origin); }
                _joint[(p, c)] = ata.Inverse() * atb;
            }
        }

        Transform3D Read(int bone, int row)
        {
            int o = (row * Bones * 3 + bone * 3) * 8; float F(int k) => (float)BitConverter.ToHalf(_d, o + k * 2); return new Transform3D(new Basis(new Vector3(F(0), F(4), F(8)), new Vector3(F(1), F(5), F(9)), new Vector3(F(2), F(6), F(10))), new Vector3(F(3), F(7), F(11)));
        }
        void Write(int row)
        {
            for (int b = 0; b < Bones; b++) { int o = (row * Bones * 3 + b * 3) * 8; ref var m = ref _m[b]; void P(int k, float x) => BitConverter.TryWriteBytes(_d.AsSpan(o + k * 2, 2), (Half)x); var (x, y, z, t) = (m.Basis.X, m.Basis.Y, m.Basis.Z, m.Origin); P(0, x.X); P(1, y.X); P(2, z.X); P(3, t.X); P(4, x.Y); P(5, y.Y); P(6, z.Y); P(7, t.Y); P(8, x.Z); P(9, y.Z); P(10, z.Z); P(11, t.Z); }
        }
        void Load(int row) { for (int b = 0; b < Bones; b++) _m[b] = Read(b, row); }
        Vector3 At(int parent, int child) => _m[parent] * _joint[(parent, child)];
        void Turn(int from, int to, Vector3 about, Quaternion q) { var t = new Transform3D(new Basis(q), about - q * about); for (int b = from; b <= to; b++) _m[b] = t * _m[b]; }

        /// <summary>Brings a wrist to a point: the elbow goes towards pole, the palm turns by twist degrees around the forearm.</summary>
        void Reach(in Limb l, Vector3 to, Vector3 pole, float twist)
        {
            var s = At(l.Root, l.Upper); var e = At(l.Upper, l.Lower); var h = At(l.Lower, l.End); var elbow = Middle(s, to, s.DistanceTo(e), e.DistanceTo(h), pole, out to); Turn(l.Upper, l.Last, s, new Quaternion((e - s).Normalized(), (elbow - s).Normalized()));
            h = At(l.Lower, l.End); Turn(l.Lower, l.Last, elbow, new Quaternion((h - elbow).Normalized(), (to - elbow).Normalized())); var axis = (to - elbow).Normalized(); float a = Mathf.DegToRad(twist) * l.Side; Turn(l.Lower, l.Lower, elbow, new Quaternion(axis, a * 0.45f)); Turn(l.End, l.Last, to, new Quaternion(axis, a));
        }
        static Vector3 Middle(Vector3 s, Vector3 t, float a, float b, Vector3 pole, out Vector3 end)
        {
            float d = Math.Clamp(s.DistanceTo(t), MathF.Abs(a - b) + 0.02f, a + b - 0.004f); var u = (t - s).Normalized(); end = s + u * d; float h = (a * a - b * b + d * d) / (2 * d), r = MathF.Sqrt(MathF.Max(0, a * a - h * h)); return s + u * h + (pole - u * pole.Dot(u)).Normalized() * r;
        }
        /// <summary>Turns that take a bone from its rest direction to a new one, with the knee's hinge kept across.</summary>
        static Basis Frame(Vector3 along, Vector3 across) { var y = along.Normalized(); var x = (across - y * across.Dot(y)).Normalized(); return new Basis(x, y, x.Cross(y)); }
        static Transform3D Bone(Vector3 rest0, Vector3 rest1, Vector3 now0, Vector3 now1, Vector3 across) { var r = Frame(now1 - now0, across) * Frame(rest1 - rest0, Vector3.Right).Transposed(); return new Transform3D(r, now0 - r * rest0); }

        void SitDown(int row, bool phone)
        {
            Load(row); var hip = (At(Pelvis, Legs[0].Upper) + At(Pelvis, Legs[1].Upper)) * 0.5f; var move = new Vector3(0, Seat + 0.1f, 0) - hip; for (int b = 0; b < Bones; b++) _m[b].Origin += move; var mid = hip + move; Turn(Spine, 44, mid, new Quaternion(Vector3.Right, -0.05f));
            foreach (var l in Legs)
            {
                var j0 = _joint[(l.Root, l.Upper)]; var j1 = _joint[(l.Upper, l.Lower)]; var j2 = _joint[(l.Lower, l.End)]; var s = At(l.Root, l.Upper); var foot = new Vector3(s.X + l.Side * 0.035f, j2.Y, 0.40f + (l.Side > 0 ? 0.03f : -0.02f)); var across = new Vector3(1, 0, -0.1f * l.Side); var knee = Middle(s, foot, j0.DistanceTo(j1), j1.DistanceTo(j2), new Vector3(l.Side * 0.06f, 1, 0.6f), out foot);
                _m[l.Upper] = Bone(j0, j1, s, knee, across); _m[l.Lower] = Bone(j1, j2, knee, foot, across); var flat = new Basis(Vector3.Up, l.Side * 0.12f); _m[l.End] = _m[l.Last] = new Transform3D(flat, new Vector3(foot.X, j2.Y, foot.Z) - flat * j2);
            }
            foreach (var l in Arms)
            {
                if (phone && Up(row, l)) continue; var leg = l.Side > 0 ? Legs[0] : Legs[1]; var s = At(leg.Root, leg.Upper); var knee = At(leg.Upper, leg.Lower); Reach(l, s.Lerp(knee, 0.62f) + new Vector3(l.Side * 0.01f, 0.105f, -0.02f), new Vector3(l.Side * 0.55f, -0.7f, -0.7f), 75);
            }
        }
        /// <summary>Whether this hand is the one that holds the phone up in that frame.</summary>
        bool Up(int row, in Limb l) { var h = Read(l.Lower, row) * _joint[(l.Lower, l.End)]; var e = Read(l.Upper, row) * _joint[(l.Upper, l.Lower)]; return h.Y > e.Y - 0.08f; }

        void Lean(int row, float rail)
        {
            Load(row); var hip = (At(Pelvis, Legs[0].Upper) + At(Pelvis, Legs[1].Upper)) * 0.5f; Turn(Spine, 44, hip, new Quaternion(Vector3.Right, 0.09f)); foreach (var l in Arms) Reach(l, new Vector3(hip.X + l.Side * 0.23f, rail + 0.05f, 0.245f), new Vector3(l.Side * 0.6f, -0.8f, -0.6f), 80);
        }

        void Talk(int row, float t)
        {
            Load(row); foreach (var l in Arms)
            {
                // One hand explains for a while, then the other joins in, and both come to rest again.
                float at = l.Side < 0 ? 0.30f : 0.66f, half = l.Side < 0 ? 0.27f : 0.17f, k = Math.Clamp(1 - MathF.Abs(t - at) / half, 0, 1); k = k * k * (3 - 2 * k) * (l.Side < 0 ? 1 : 0.85f); if (k < 0.001f) continue; float p = t * MathF.Tau;
                var rest = At(l.Lower, l.End); var up = new Vector3(l.Side * (0.235f + 0.035f * MathF.Sin(p * 3)), 1.06f + 0.05f * MathF.Sin(p * 4 + 0.6f), 0.27f + 0.045f * MathF.Cos(p * 3)); Reach(l, rest.Lerp(up, k), new Vector3(l.Side * 0.45f, -0.8f, -0.7f), 0);
                // The palm opens upwards a little.
                var e = At(l.Upper, l.Lower); var h = At(l.Lower, l.End); Turn(l.End, l.Last, h, new Quaternion((h - e).Normalized(), -0.7f * k * l.Side));
            }
        }

        public void Make()
        {
            Joints(); var row = PedRenderer.ClipRow; var len = PedRenderer.ClipFrames; void All(PedAnim clip, PedAnim from, Action<int, int> pose) { int n = len[(int)clip], m = len[(int)from]; for (int i = 0; i <= n; i++) { pose(row[(int)from] + i % m, i); Write(row[(int)clip] + i); } }
            All(PedAnim.Sit, PedAnim.Idle, (r, _) => SitDown(r, false)); All(PedAnim.SitPhone, PedAnim.Phone, (r, _) => SitDown(r, true)); All(PedAnim.Rail, PedAnim.Idle, (r, _) => Lean(r, 1.04f)); All(PedAnim.RailLow, PedAnim.Idle, (r, _) => Lean(r, 0.94f)); All(PedAnim.Talk, PedAnim.Idle, (r, i) => Talk(r, i % 80 / 80f));
        }
    }
}
