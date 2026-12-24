using System;
using Godot;

namespace CityGame;

/// <summary>
/// Draws every visible person. All avatars share one material; each avatar has a near mesh, a far mesh
/// (also used as the shadow caster) and its poses in one animation texture, so there are no per-person nodes.
/// </summary>
public partial class PedRenderer : Node3D
{
    const string Dir = "res://assets/people/";
    static readonly float[] NaturalSpeed = { 1.012f, 1.495f, 0, 0, 1.214f, 1.530f, 0, 0 }; // m/s: male walk, fast, idle, phone, then female

    InstanceBatch[] _near, _far, _shadow, _well, _below; InstanceBatch _contact; ShaderMaterial _wellMat;
    float[] _speed, _length;
    readonly float[] _tint = new float[18 * 256 * 2];

    /// <summary>Natural ground speed of a clip in m/s. Advance Phase by dt * actualSpeed / AnimSpeed (by dt when it is 0).</summary>
    public static float AnimSpeed(PedAnim a, bool female) => NaturalSpeed[(female ? 4 : 0) + (int)a];

    public override void _Ready()
    {
        var info = GD.Load<Resource>(Dir + "ped_info.res");
        _speed = (float[])info.GetMeta("speed"); _length = (float[])info.GetMeta("length");
        var color = GD.Load<Texture2DArray>(Dir + "ped_color.res"); var anim = PedPoses.With(GD.Load<Texture2DArray>(Dir + "ped_anim.res"));
        var near = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ped_near.gdshader") };
        var far = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ped_far.gdshader") };
        foreach (var m in new[] { near, far }) { m.SetShaderParameter("color_tex", color); m.SetShaderParameter("anim_tex", anim); }
        near.SetShaderParameter("normal_tex", GD.Load<Texture2DArray>(Dir + "ped_normal.res"));
        near.SetShaderParameter("hair_tex", GD.Load<Texture2DArray>(Dir + "ped_hair.res")); _wellMat = (ShaderMaterial)near.Duplicate(); _wellMat.Shader = GD.Load<Shader>("res://shaders/ped_well.gdshader"); var below = (ShaderMaterial)far.Duplicate(); below.Shader = GD.Load<Shader>("res://shaders/ped_below.gdshader"); below.RenderPriority = 21; foreach (var m in new[] { _wellMat, below }) { m.SetShaderParameter("color_tex", color); m.SetShaderParameter("anim_tex", anim); } _wellMat.SetShaderParameter("normal_tex", near.GetShaderParameter("normal_tex")); _wellMat.SetShaderParameter("hair_tex", near.GetShaderParameter("hair_tex"));

        int n = Avatars.Length; _near = new InstanceBatch[n]; _far = new InstanceBatch[n]; _shadow = new InstanceBatch[n]; _well = new InstanceBatch[n]; _below = new InstanceBatch[n];
        for (int i = 0; i < n; i++)
        {
            var m0 = GD.Load<Mesh>($"{Dir}ped_{i:00}_0.res"); var m1 = GD.Load<Mesh>($"{Dir}ped_{i:00}_1.res");
            _near[i] = new InstanceBatch(this, $"Near{i}", m0, near, GeometryInstance3D.ShadowCastingSetting.Off, 2f);
            _far[i] = new InstanceBatch(this, $"Far{i}", m1, far, GeometryInstance3D.ShadowCastingSetting.Off, 2f);
            _shadow[i] = new InstanceBatch(this, $"Shadow{i}", m1, far, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, 2f); _well[i] = new InstanceBatch(this, $"Well{i}", m0, _wellMat, GeometryInstance3D.ShadowCastingSetting.Off, 2f); _below[i] = new InstanceBatch(this, $"Below{i}", m1, below, GeometryInstance3D.ShadowCastingSetting.Off, 2f);
        }
        _contact = new InstanceBatch(this, "Contact", new PlaneMesh { Size = Vector2.One }, new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/veh_contact.gdshader") },
            GeometryInstance3D.ShadowCastingSetting.Off, 1f);
        for (int a = 0; a < n; a++) for (int t = 0; t < 256; t++) MakeTint(a, t);
    }

    /// <summary>Clothing colour changes that suit the outfit. Tint 0 is the original.</summary>
    void MakeTint(int avatar, int t)
    {
        uint h = (uint)t * 2654435761u ^ (uint)avatar * 40503u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
        float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xffff) / 65535f; }
        float hu = 0, su = 1, vu = 1, hl = 0, sl = 1, vl = 1;
        if (t != 0)
            switch (Avatars[avatar].Style)
            {
                case AvatarStyle.Business: vu = vl = 0.8f + 1.1f * R() * R(); su = sl = 0.5f + R(); hu = hl = 0.12f * (R() - 0.5f); break;
                case AvatarStyle.Construction: hu = hl = R() < 0.35f ? 0.47f + 0.05f * R() : 0.08f * (R() - 0.5f); su = sl = 0.55f + 0.5f * R(); vu = vl = 0.7f + 0.5f * R(); break;
                case AvatarStyle.Medical: float k = R(); vu = vl = 0.86f + 0.12f * k; break;
                case AvatarStyle.Delivery: hu = R() < 0.5f ? 0 : R(); su = 0.5f + 0.5f * R(); vu = 0.7f + 0.5f * R(); sl = 0.3f + 0.9f * R(); vl = 0.5f + 0.7f * R(); break;
                default: hu = R(); su = 0.25f + 0.8f * R(); vu = 0.65f + 0.75f * R(); hl = 0.1f * (R() - 0.5f); sl = 0.2f + 1.0f * R(); vl = 0.45f + 0.9f * R(); break;
            }
        static float Pack(float h, float s, float v) => (int)(Mathf.PosMod(h, 1f) * 255f) + 256 * (int)Math.Clamp(s * 127.5f, 0, 255) + 65536 * (int)Math.Clamp(v * 127.5f, 0, 255);
        _tint[(avatar * 256 + t) * 2] = Pack(hu, su, vu); _tint[(avatar * 256 + t) * 2 + 1] = Pack(hl, sl, vl);
    }

    /// <summary>The openings of the subway stations near the camera.</summary>
    public void Wells(Vector4[] at, Vector4[] dir, int n) { if (_wellMat == null) return; _wellMat.SetShaderParameter("wells", n); if (n > 0) { _wellMat.SetShaderParameter("well_at", at); _wellMat.SetShaderParameter("well_dir", dir); } }

    public void SetFrame(ReadOnlySpan<PedInst> peds, Vector3 cameraPos)
    {
        if (_near == null) return;
        for (int i = 0; i < _near.Length; i++) { _near[i].Begin(); _far[i].Begin(); _shadow[i].Begin(); _well[i].Begin(); _below[i].Begin(); }
        _contact.Begin();
        int q = (int)Gfx.Preset; var cull = ViewCull.From(this);
        float nearD = (q switch { 0 => 7f, 1 => 16f, 2 => 35f, _ => 90f }) / cull.Zoom, farD = (q switch { 0 => 220f, 1 => 350f, 2 => 500f, _ => 950f }) / Math.Max(0.5f, cull.Zoom), shadowD = q switch { 0 => 25f, 1 => 60f, 2 => 120f, _ => 320f };
        foreach (ref readonly var p in peds)
        {
            float d = p.Pos.DistanceTo(cameraPos);
            if (d > farD && p.Where != 2 || p.Where == 1 && d > 260) continue;
            int a = p.Avatar % Avatars.Length, clip = (int)p.Anim, made = clip < 4 ? clip : p.Anim == PedAnim.SitPhone ? 3 : 2; bool female = Avatars[a].Female;
            float s = p.Scale <= 0 ? 1 : p.Scale;
            // walking: correct for this person's own stride so the feet stay planted
            float phase = p.Phase, own = _speed[a * 4 + made];
            if (own > 0) phase *= NaturalSpeed[(female ? 4 : 0) + clip] / (own * s);
            float u = phase / (_length[a * 4 + made] * (p.Anim == PedAnim.Talk ? 2 : 1)); u -= MathF.Floor(u);
            float row = ClipRow[clip] + Math.Min(u * ClipFrames[clip], ClipFrames[clip] - 0.002f);
            float id = a + (p.Highlight ? 32 : 0) + (made == 3 ? 64 : 0);
            int ti = (a * 256 + p.Tint) * 2;
            var z = new Vector3(p.Dir.X, 0, p.Dir.Z).Normalized() * s; var x = new Vector3(z.Z, 0, -z.X); var y = new Vector3(0, s, 0);
            if (p.Where > 0) { if (cull.Sees(p.Pos + new Vector3(0, 0.9f, 0), 1.2f)) (p.Where == 1 ? _well[a] : _below[a]).Add(x, y, z, p.Pos, row, id, _tint[ti], _tint[ti + 1]); continue; }
            if (cull.Sees(p.Pos + new Vector3(0, 0.9f, 0), 1.2f))
            {
                (d < nearD || p.Fade > 0 ? _near[a] : _far[a]).Add(x, y, z, p.Pos, row, id + 256 * (int)(p.Fade * 15 + 0.5f), _tint[ti], _tint[ti + 1]);
                if (d < 90f) _contact.Add(x * 0.75f, y, z * 0.75f, p.Pos + new Vector3(0, 0.005f, 0), 0.42f, 0.95f * (1 - p.Fade), 0, 0);
            }
            if (d < shadowD && p.Fade < 0.5f) _shadow[a].Add(x, y, z, p.Pos, row, id + 128, 0, 0);
        }
        for (int i = 0; i < _near.Length; i++) { _near[i].End(); _far[i].End(); _shadow[i].End(); _well[i].End(); _below[i].End(); }
        _contact.End();
    }
}

