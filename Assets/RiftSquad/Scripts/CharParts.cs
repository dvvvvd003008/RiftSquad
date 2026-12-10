// 裂隙小队 · 角色身体部件：车削的胸甲 / 骨盆、分段腹甲环、锥管四肢、分层肩甲片、圆角护板。
// 让角色不再是一堆方块：轮廓有收腰、胸廓、肩甲层次。
using UnityEngine;

namespace RiftSquad
{
    public static partial class Models
    {
        // 绕 y 轴车削：yr = (y, 半径) 成对，sx / sz 把截面压成椭圆（身体前后比左右薄）
        public static Transform LatheY(Transform p, string name, Vector3 pos, float sx, float sz, Material m, params float[] yr)
        {
            var b = new KM.B(1);
            KM.Lathe(b, 0, KM.Prof(yr), 22, Vector3.zero, Quaternion.Euler(-90, 0, 0), sx, sz);
            var t = KM.Obj(p, name, b, new[] { m }); t.localPosition = pos; Shadows(t);
            return t;
        }
        // 绕 z 轴车削（横着的身体段：虫子的胸节 / 腹节、头）
        public static Transform LatheZ(Transform p, string name, Vector3 pos, float sx, float sy, Material m, params float[] zr)
        {
            var b = new KM.B(1);
            KM.Lathe(b, 0, KM.Prof(zr), 20, Vector3.zero, Quaternion.identity, sx, sy);
            var t = KM.Obj(p, name, b, new[] { m }); t.localPosition = pos; Shadows(t);
            return t;
        }
        // 只保留碰撞体（命中判定不变），把方块外观藏起来，换成新的造型
        public static Transform Hid(Transform t) { var r = t.GetComponent<Renderer>(); if (r != null) r.enabled = false; return t; }
        // 侧面轮廓挤出（outline 是 (z, y) 平面里的侧视轮廓，沿 x 挤出 w 宽）：头盔、兜帽这类不是圆的东西
        public static Transform Profile(Transform p, string name, Vector3 pos, float w, float bevel, Material m, params float[] zy)
        {
            var pts = new Vector2[zy.Length / 2]; for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(zy[i * 2], zy[i * 2 + 1]);
            var b = new KM.B(1); KM.Slab(b, 0, pts, w, bevel, Vector3.zero, Quaternion.identity);
            var t = KM.Obj(p, name, b, new[] { m }); t.localPosition = pos; Shadows(t); return t;
        }
        // 锥管（四肢）
        public static Transform TubeObj(Transform p, Vector3 a, Vector3 c, float r0, float r1, Material m, float sx = 1, int sides = 14)
        {
            var b = new KM.B(1); KM.Tube(b, 0, a, c, r0, r1, sx, sides);
            KM.Capsule(b, 0, a, a, r0 * 0.98f, sides); KM.Capsule(b, 0, c, c, r1 * 0.98f, sides);
            var t = KM.Obj(p, "limb", b, new[] { m }); Shadows(t); return t;
        }
        // 圆角护板：w = 宽，h = 高，t = 厚；默认面朝 +z（厚度沿 z）
        public static Transform PlateObj(Transform p, float w, float h, float t, float r, Vector3 pos, Vector3 euler, Material m, bool faceX = false)
        {
            var b = new KM.B(1);
            KM.Slab(b, 0, KM.RoundRect(w, h, r), t, Mathf.Min(t * 0.45f, r), Vector3.zero, faceX ? Quaternion.identity : Quaternion.Euler(0, 90, 0));
            var o = KM.Obj(p, "plate", b, new[] { m }); o.localPosition = pos; o.localRotation = Quaternion.Euler(euler); Shadows(o);
            return o;
        }
        static void Shadows(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; }
        }

        // 分层肩甲：顶部圆壳 + n 片向外下方叠的甲片（每片比上一片更斜）
        public static Transform Pauldron(Transform parent, Vector3 pos, int s, float size, int lames, Material shell, Material trim, Material glow, float tilt = -16)
        {
            var sp = new GameObject("pauldron").transform; sp.SetParent(parent, false); sp.localPosition = pos; sp.localRotation = Quaternion.Euler(0, 0, tilt * s);
            LatheY(sp, "cap", new Vector3(0.015f * s * size, -0.02f, 0), 1, 1.15f, shell, -0.05f * size, 0.125f * size, 0.0f, 0.13f * size, 0.04f * size, 0.115f * size, 0.075f * size, 0.075f * size, 0.092f * size, 0.0f);
            for (int k = 0; k < lames; k++)
            {
                float a = (8 + k * 8) * s;
                PlateObj(sp, (0.27f - k * 0.025f) * size, 0.1f * size, 0.026f, 0.035f,
                    new Vector3((0.122f + k * 0.012f) * s * size, (-0.05f - k * 0.07f) * size, 0), new Vector3(0, 0, -a), k % 2 == 0 ? trim : shell, true);
            }
            PlateObj(sp, 0.18f * size, 0.012f, 0.008f, 0.004f, new Vector3(0.118f * s * size, 0.022f * size, 0), new Vector3(0, 0, -20 * s), glow, true);
            return sp;
        }
    }
}
