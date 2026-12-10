// 裂隙小队 · 刀具网格生成：刀身截面放样（刀背 / 刀面 / 斜磨刃口）、车削（手柄 / 护手 / 柄头）、
// 带倒角的轮廓挤出（护手 / 斧头 / 蝴蝶刀柄）、圆环（指环）以及金属反射环境。全部程序生成。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static class KM
    {
        // ---------------- 网格构建器（多子网格 = 多材质） ----------------
        public class B
        {
            public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>();
            public List<List<int>> sub = new List<List<int>>();
            public B(int subs) { for (int i = 0; i < subs; i++) sub.Add(new List<int>()); }
            public int V(Vector3 p, Vector2 t) { v.Add(p); uv.Add(t); return v.Count - 1; }
            // 按期望外法线方向自动决定绕序
            public void Quad(int s, int a, int b, int c, int d, Vector3 dir)
            {
                var n = Vector3.Cross(v[c] - v[a], v[d] - v[b]);
                var L = sub[s];
                if (Vector3.Dot(n, dir) >= 0) { L.Add(a); L.Add(b); L.Add(c); L.Add(a); L.Add(c); L.Add(d); }
                else { L.Add(a); L.Add(c); L.Add(b); L.Add(a); L.Add(d); L.Add(c); }
            }
            public void Tri(int s, int a, int b, int c, Vector3 dir)
            {
                var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                var L = sub[s];
                if (Vector3.Dot(n, dir) >= 0) { L.Add(a); L.Add(b); L.Add(c); } else { L.Add(a); L.Add(c); L.Add(b); }
            }
            // 两条折线之间的条带（条带自带顶点：与相邻条带之间是硬边，沿长度方向平滑）
            public void Strip(int s, Vector3[] A, Vector3[] C, System.Func<int, Vector3> dir)
            {
                int n = A.Length, b0 = v.Count; float acc = 0;
                for (int i = 0; i < n; i++)
                {
                    if (i > 0) acc += Vector3.Distance(A[i], A[i - 1]);
                    V(A[i], new Vector2(acc * 6, 0)); V(C[i], new Vector2(acc * 6, Vector3.Distance(A[i], C[i]) * 6));
                }
                for (int i = 0; i < n - 1; i++) { int a = b0 + i * 2; Quad(s, a, a + 1, a + 3, a + 2, dir(i)); }
            }
            public void Fan(int s, Vector3[] P, Vector3 dir)
            {
                var c = Vector3.zero; foreach (var p in P) c += p; c /= P.Length;
                int ci = V(c, Vector2.zero), b0 = v.Count;
                foreach (var p in P) V(p, new Vector2(p.z * 6, p.y * 6));
                for (int i = 0; i < P.Length; i++) Tri(s, ci, b0 + i, b0 + (i + 1) % P.Length, dir);
            }
            public Mesh Build()
            {
                var m = new Mesh();
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = sub.Count;
                for (int i = 0; i < sub.Count; i++) m.SetTriangles(sub[i], i);
                m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }
        }

        public static Transform Obj(Transform p, string name, Mesh mesh, Material[] mats, Vector3 pos, Quaternion rot)
        {
            var g = new GameObject(name); g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localRotation = rot;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }
        public static Transform Obj(Transform p, string name, B b, Material[] mats) { return Obj(p, name, b.Build(), mats, Vector3.zero, Quaternion.identity); }

        // ---------------- 刀身：截面放样 ----------------
        // 刀面在 y-z 平面，厚度沿 x。S = 刀背中心点，E = 刃口点；h = 刀背半厚，hb = 磨线处半厚，bev = 磨线位置（0 刀背 → 1 刃口）
        // tb > 0：刀背一侧的假刃（上斜磨）位置；hs = 刀背本身半厚（假刃处可磨到很薄）
        public struct BS { public Vector3 S, E; public float h, hb, bev, tb, hs; }
        public static BS[] Stations(int n, System.Func<float, BS> f) { var a = new BS[n + 1]; for (int i = 0; i <= n; i++) a[i] = f(i / (float)n); return a; }

        const float EDGE = 0.00022f;
        static Vector3 X(Vector3 p, float x) { p.x = x; return p; }

        // 子网格：sBody 刀背与刀面，sBevel 斜磨刃面
        public static void Blade(B b, int sBody, int sBevel, BS[] st, bool capStart = true, bool capEnd = false)
        {
            int n = st.Length;
            var SL = new Vector3[n]; var SR = new Vector3[n]; var TL = new Vector3[n]; var TR = new Vector3[n]; var BL = new Vector3[n]; var BR = new Vector3[n]; var EL = new Vector3[n]; var ER = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var s = st[i]; var bp = Vector3.Lerp(s.S, s.E, s.bev); var tp = Vector3.Lerp(s.S, s.E, s.tb);
                float hs = s.hs > 0 ? Mathf.Min(s.hs, s.h) : s.h; if (s.tb <= 0.0001f) hs = s.h;
                SL[i] = X(s.S, -hs); SR[i] = X(s.S, hs); TL[i] = X(tp, -s.h); TR[i] = X(tp, s.h); BL[i] = X(bp, -s.hb); BR[i] = X(bp, s.hb);
                float e = Mathf.Min(EDGE, s.hb); EL[i] = X(s.E, -e); ER[i] = X(s.E, e);
            }
            System.Func<int, Vector3> up = i => { var d = st[i].S - st[i].E + st[Mathf.Min(n - 1, i + 1)].S - st[Mathf.Min(n - 1, i + 1)].E; d.x = 0; return d.sqrMagnitude < 1e-12f ? Vector3.up : d; };
            System.Func<int, Vector3> dn = i => -up(i);
            b.Strip(sBody, SL, SR, up);
            b.Strip(sBevel, SR, TR, i => Vector3.right + up(i).normalized * 0.3f);
            b.Strip(sBevel, TL, SL, i => Vector3.left + up(i).normalized * 0.3f);
            b.Strip(sBody, TR, BR, i => Vector3.right);
            b.Strip(sBody, BL, TL, i => Vector3.left);
            b.Strip(sBevel, BR, ER, i => Vector3.right);
            b.Strip(sBevel, EL, BL, i => Vector3.left);
            b.Strip(sBevel, ER, EL, dn);
            if (capStart) b.Fan(sBody, new[] { SL[0], SR[0], TR[0], BR[0], ER[0], EL[0], BL[0], TL[0] }, st[0].S - st[1].S);
            if (capEnd) b.Fan(sBody, new[] { SL[n - 1], SR[n - 1], TR[n - 1], BR[n - 1], ER[n - 1], EL[n - 1], BL[n - 1], TL[n - 1] }, st[n - 1].S - st[n - 2].S);
        }

        // 刀身表面上的贴面条带（血槽 / 刃文 / 刃口高光线），f0/f1 为截面位置（0 刀背 → 1 刃口），两面都贴
        public static void SurfaceStrip(B b, int s, BS[] st, System.Func<float, float> f0, System.Func<float, float> f1, float u0, float u1, float lift = 0.00025f)
        {
            int n = st.Length; var list = new List<int>();
            for (int i = 0; i < n; i++) { float u = i / (float)(n - 1); if (u >= u0 - 1e-4f && u <= u1 + 1e-4f) list.Add(i); }
            if (list.Count < 2) return;
            foreach (int side in new[] { -1, 1 })
            {
                var A = new Vector3[list.Count]; var C = new Vector3[list.Count];
                for (int k = 0; k < list.Count; k++)
                {
                    var t = st[list[k]]; float u = list[k] / (float)(n - 1);
                    A[k] = SurfP(t, f0(u), side, lift); C[k] = SurfP(t, f1(u), side, lift);
                }
                b.Strip(s, A, C, i => Vector3.right * side);
            }
        }
        static Vector3 SurfP(BS t, float f, int side, float lift)
        {
            var p = Vector3.Lerp(t.S, t.E, f);
            float hs = t.tb > 0.0001f && t.hs > 0 ? Mathf.Min(t.hs, t.h) : t.h;
            float x = f < t.tb ? Mathf.Lerp(hs, t.h, f / Mathf.Max(0.001f, t.tb))
                    : f <= t.bev ? Mathf.Lerp(t.h, t.hb, (f - t.tb) / Mathf.Max(0.001f, t.bev - t.tb))
                    : Mathf.Lerp(t.hb, Mathf.Min(EDGE, t.hb), (f - t.bev) / Mathf.Max(0.001f, 1 - t.bev));
            p.x = side * (x + lift);
            return p;
        }

        // ---------------- 车削体：沿 z 轴 ----------------
        // prof: (z, r)；sx/sy 椭圆截面；整体再经 pos/rot 变换
        public static void Lathe(B b, int s, Vector2[] prof, int sides, Vector3 pos, Quaternion rot, float sx = 1, float sy = 1, bool caps = true)
        {
            int n = prof.Length, b0 = b.v.Count;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2;
                    var lp = new Vector3(Mathf.Cos(a) * prof[i].y * sx, Mathf.Sin(a) * prof[i].y * sy, prof[i].x);
                    b.V(pos + rot * lp, new Vector2(j / (float)sides, prof[i].x * 6));
                }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    float a = (j + 0.5f) / sides * Mathf.PI * 2;
                    float dr = prof[i + 1].y - prof[i].y, dz = prof[i + 1].x - prof[i].x;
                    var nl = new Vector3(Mathf.Cos(a) * dz, Mathf.Sin(a) * dz, -dr);
                    if (nl.sqrMagnitude < 1e-12f) nl = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    b.Quad(s, b0 + i * sides + j, b0 + i * sides + j1, b0 + (i + 1) * sides + j1, b0 + (i + 1) * sides + j, rot * nl);
                }
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : n - 1; if (prof[i].y < 1e-5f) continue;
                var P = new Vector3[sides];
                for (int j = 0; j < sides; j++) P[j] = b.v[b0 + i * sides + j];
                float dz = e == 0 ? prof[0].x - prof[1].x : prof[n - 1].x - prof[n - 2].x;
                b.Fan(s, P, rot * new Vector3(0, 0, Mathf.Sign(dz)));
            }
        }
        public static Vector2[] Prof(params float[] zr) { var a = new Vector2[zr.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new Vector2(zr[i * 2], zr[i * 2 + 1]); return a; }

        // 胶囊体（手指 / 拇指）
        public static void Capsule(B b, int s, Vector3 a, Vector3 c, float r, int sides = 10)
        {
            var d = c - a; float L = d.magnitude; if (L < 1e-5f) return; var dn = d / L;
            var rot = Quaternion.LookRotation(dn, Mathf.Abs(dn.y) > 0.95f ? Vector3.right : Vector3.up);
            float h = L / 2;
            Lathe(b, s, Prof(-h - r, 0, -h - r * 0.92f, r * 0.4f, -h - r * 0.71f, r * 0.71f, -h - r * 0.38f, r * 0.92f, -h, r, h, r, h + r * 0.38f, r * 0.92f, h + r * 0.71f, r * 0.71f, h + r * 0.92f, r * 0.4f, h + r, 0), sides, (a + c) / 2, rot);
        }

        // 锥管（前臂）：a → c，半径 r0 → r1，带圆润两端
        public static void Tube(B b, int s, Vector3 a, Vector3 c, float r0, float r1, float sx = 1, int sides = 16)
        {
            var d = c - a; float L = d.magnitude; if (L < 1e-5f) return; var dn = d / L;
            var rot = Quaternion.LookRotation(dn, Mathf.Abs(dn.y) > 0.95f ? Vector3.right : Vector3.up);
            Lathe(b, s, Prof(0, r0 * 0.8f, r0 * 0.15f, r0, L * 0.5f, (r0 + r1) * 0.52f, L - r1 * 0.15f, r1, L, r1 * 0.85f), sides, a, rot, sx, 1);
        }

        // ---------------- 圆环（指环 / 枢轴环） ----------------
        public static void Torus(B b, int s, float R, float r, int segs, int sides, Vector3 pos, Quaternion rot)
        {
            int b0 = b.v.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2; var c = new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0);
                for (int j = 0; j < sides; j++)
                {
                    float t = j / (float)sides * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(t), Mathf.Sin(a) * Mathf.Cos(t), Mathf.Sin(t));
                    b.V(pos + rot * (c + d * r), new Vector2(i / (float)segs, j / (float)sides));
                }
            }
            for (int i = 0; i < segs; i++)
                for (int j = 0; j < sides; j++)
                {
                    int i1 = (i + 1) % segs, j1 = (j + 1) % sides;
                    float a = (i + 0.5f) / segs * Mathf.PI * 2, t = (j + 0.5f) / sides * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(t), Mathf.Sin(a) * Mathf.Cos(t), Mathf.Sin(t));
                    b.Quad(s, b0 + i * sides + j, b0 + i1 * sides + j, b0 + i1 * sides + j1, b0 + i * sides + j1, rot * d);
                }
        }

        // ---------------- 轮廓挤出（带倒角） ----------------
        // outline：二维点 (z, y)；厚度沿 x；ch 为倒角宽度
        public static void Extrude(B b, int sFace, int sSide, Vector2[] o, float t, float ch, Vector3 pos, Quaternion rot)
        {
            int n = o.Length;
            float area = 0; for (int i = 0; i < n; i++) { var p = o[i]; var q = o[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
            if (area < 0) { var r = new Vector2[n]; for (int i = 0; i < n; i++) r[i] = o[n - 1 - i]; o = r; }
            // 逆时针：外法线 = (dy, -dz)
            var nrm = new Vector2[n]; var ins = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var a = o[(i + n - 1) % n]; var p = o[i]; var c = o[(i + 1) % n];
                var e0 = (p - a).normalized; var e1 = (c - p).normalized;
                var n0 = new Vector2(e0.y, -e0.x); var n1 = new Vector2(e1.y, -e1.x);
                var m = (n0 + n1); if (m.sqrMagnitude < 1e-8f) m = n1; m.Normalize();
                float k = Mathf.Max(0.35f, Vector2.Dot(m, n1));
                nrm[i] = m; ins[i] = p - m * (ch / k);
            }
            float hw = t / 2, hi = Mathf.Max(0.0002f, hw - ch);
            System.Func<Vector2, float, Vector3> P3 = (p, x) => pos + rot * new Vector3(x, p.y, p.x);
            var tris = Triangulate(ins);
            foreach (int side in new[] { 1, -1 })
            {
                int f0 = b.v.Count;
                for (int i = 0; i < n; i++) b.V(P3(ins[i], side * hw), new Vector2(ins[i].x * 6, ins[i].y * 6));
                for (int i = 0; i < tris.Count; i += 3) b.Tri(sFace, f0 + tris[i], f0 + tris[i + 1], f0 + tris[i + 2], rot * (Vector3.right * side));
                // 倒角
                int c0 = b.v.Count;
                for (int i = 0; i < n; i++) { b.V(P3(ins[i], side * hw), new Vector2(i, 0)); b.V(P3(o[i], side * hi), new Vector2(i, 1)); }
                for (int i = 0; i < n; i++)
                {
                    int i1 = (i + 1) % n; var em = (nrm[i] + nrm[i1]).normalized;
                    b.Quad(sSide, c0 + i * 2, c0 + i * 2 + 1, c0 + i1 * 2 + 1, c0 + i1 * 2, rot * (new Vector3(side * 0.7f, em.y, em.x)));
                }
            }
            // 侧壁（平滑）
            int w0 = b.v.Count;
            for (int i = 0; i < n; i++) { b.V(P3(o[i], hi), new Vector2(i * 0.2f, 0)); b.V(P3(o[i], -hi), new Vector2(i * 0.2f, 1)); }
            for (int i = 0; i < n; i++)
            {
                int i1 = (i + 1) % n; var e = o[i1] - o[i]; var en = new Vector2(e.y, -e.x);
                b.Quad(sSide, w0 + i * 2, w0 + i * 2 + 1, w0 + i1 * 2 + 1, w0 + i1 * 2, rot * new Vector3(0, en.y, en.x));
            }
        }
        static float Cr(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c) { return Cr(b - a, p - a) >= 0 && Cr(c - b, p - b) >= 0 && Cr(a - c, p - c) >= 0; }
        static List<int> Triangulate(Vector2[] p)
        {
            var idx = new List<int>(); for (int i = 0; i < p.Length; i++) idx.Add(i);
            var tris = new List<int>(); int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (Cr(p[b] - p[a], p[c] - p[b]) <= 1e-10f) continue;
                    bool inside = false;
                    for (int j = 0; j < idx.Count; j++) { int q = idx[j]; if (q == a || q == b || q == c) continue; if (InTri(p[q], p[a], p[b], p[c])) { inside = true; break; } }
                    if (inside) continue;
                    tris.Add(a); tris.Add(b); tris.Add(c); idx.RemoveAt(i); cut = true; break;
                }
                if (!cut) { for (int i = 1; i < idx.Count - 1; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); } idx.Clear(); }
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        // 轮廓向内偏移 d（用于手柄贴片比钢芯略小一圈）
        public static Vector2[] Offset(Vector2[] o, float d)
        {
            int n = o.Length; float area = 0;
            for (int i = 0; i < n; i++) { var p = o[i]; var q = o[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
            float sg = area < 0 ? -1 : 1; var r = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var a = o[(i + n - 1) % n]; var p = o[i]; var c = o[(i + 1) % n];
                var e0 = (p - a).normalized; var e1 = (c - p).normalized;
                var n0 = new Vector2(e0.y, -e0.x) * sg; var n1 = new Vector2(e1.y, -e1.x) * sg;
                var m = n0 + n1; if (m.sqrMagnitude < 1e-8f) m = n1; m.Normalize();
                float k = Mathf.Max(0.4f, Vector2.Dot(m, n1));
                r[i] = p - m * (d / k);
            }
            return r;
        }

        // 闭合 Catmull-Rom 平滑轮廓（控制点 → 顺滑曲线）
        public static Vector2[] Smooth(Vector2[] c, int per = 6)
        {
            int n = c.Length; var l = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = c[(i + n - 1) % n], p1 = c[i], p2 = c[(i + 1) % n], p3 = c[(i + 2) % n];
                for (int k = 0; k < per; k++)
                {
                    float t = k / (float)per, t2 = t * t, t3 = t2 * t;
                    l.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            return l.ToArray();
        }

        // 圆润的板状件（全龙骨刀柄贴片 / 蝴蝶刀柄）：轮廓 o (z,y)，总厚 t（沿 x），边缘圆角半径 r
        public static void Slab(B b, int s, Vector2[] o, float t, float r, Vector3 pos, Quaternion rot, int steps = 4)
        {
            int n = o.Length;
            float area = 0; for (int i = 0; i < n; i++) { var p = o[i]; var q = o[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
            if (area < 0) { var rv = new Vector2[n]; for (int i = 0; i < n; i++) rv[i] = o[n - 1 - i]; o = rv; }
            float hw = t / 2; r = Mathf.Min(r, hw * 0.95f);
            var rings = new List<KeyValuePair<float, float>>();   // (内缩, x)
            for (int k = 0; k <= steps; k++) { float a = k / (float)steps * Mathf.PI / 2; rings.Add(new KeyValuePair<float, float>(r * (1 - Mathf.Sin(a)), hw - r + r * Mathf.Cos(a))); }
            for (int k = steps; k >= 0; k--) { float a = k / (float)steps * Mathf.PI / 2; rings.Add(new KeyValuePair<float, float>(r * (1 - Mathf.Sin(a)), -(hw - r + r * Mathf.Cos(a)))); }
            System.Func<Vector2, float, Vector3> P3 = (p, x) => pos + rot * new Vector3(x, p.y, p.x);
            var starts = new int[rings.Count]; var pts = new Vector2[rings.Count][];
            for (int k = 0; k < rings.Count; k++)
            {
                pts[k] = rings[k].Key > 1e-6f ? Offset(o, rings[k].Key) : o; starts[k] = b.v.Count;
                for (int i = 0; i < n; i++) b.V(P3(pts[k][i], rings[k].Value), new Vector2(pts[k][i].x * 6, pts[k][i].y * 6 + rings[k].Value * 6));
            }
            for (int k = 0; k < rings.Count - 1; k++)
            {
                float xm = (rings[k].Value + rings[k + 1].Value) / (2 * hw);
                for (int i = 0; i < n; i++)
                {
                    int i1 = (i + 1) % n; var e = pts[k][i1] - pts[k][i]; var en = new Vector2(e.y, -e.x).normalized;
                    b.Quad(s, starts[k] + i, starts[k + 1] + i, starts[k + 1] + i1, starts[k] + i1, rot * new Vector3(xm, en.y, en.x));
                }
            }
            var tris = Triangulate(pts[0]);
            int last = rings.Count - 1;
            for (int i = 0; i < tris.Count; i += 3)
            {
                b.Tri(s, starts[0] + tris[i], starts[0] + tris[i + 1], starts[0] + tris[i + 2], rot * Vector3.right);
                b.Tri(s, starts[last] + tris[i], starts[last] + tris[i + 1], starts[last] + tris[i + 2], rot * Vector3.left);
            }
        }

        // ---------------- 轮廓工具 ----------------
        public static List<Vector2> Bez(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int n, bool skipFirst = false)
        {
            var l = new List<Vector2>();
            for (int i = skipFirst ? 1 : 0; i <= n; i++) { float t = i / (float)n, u = 1 - t; l.Add(u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d); }
            return l;
        }
        // 圆角矩形（z 方向长 len、y 方向高 hgt，中心在原点）
        public static Vector2[] RoundRect(float len, float hgt, float r, int seg = 4)
        {
            r = Mathf.Min(r, Mathf.Min(len, hgt) / 2 - 1e-4f);
            var l = new List<Vector2>(); float zx = len / 2 - r, yy = hgt / 2 - r;
            var cs = new[] { new Vector2(zx, yy), new Vector2(-zx, yy), new Vector2(-zx, -yy), new Vector2(zx, -yy) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= seg; i++) { float a = (c * 90 + i * 90f / seg) * Mathf.Deg2Rad; l.Add(cs[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            return l.ToArray();
        }

        // ---------------- 金属反射环境：程序生成的「摄影棚」立方体贴图 ----------------
        static Cubemap envCube; static Transform envProbe;
        public static void ApplyEnv(GameObject root)
        {
            if (envProbe == null)
            {
                if (envCube == null) envCube = MakeStudio(64);
                var g = new GameObject("KnifeEnvProbe"); Object.DontDestroyOnLoad(g);
                g.transform.position = new Vector3(0, -5000, 0);
                var p = g.AddComponent<ReflectionProbe>();
                p.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom; p.customBakedTexture = envCube;
                p.size = new Vector3(20, 20, 20); p.importance = 100; p.intensity = 1; p.boxProjection = false;
                envProbe = g.transform;
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is TrailRenderer || r is ParticleSystemRenderer) continue;
                r.probeAnchor = envProbe; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
            }
        }
        static Cubemap MakeStudio(int size)
        {
            var cm = new Cubemap(size, TextureFormat.RGBAHalf, true);
            var px = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2 - 1, v = (y + 0.5f) / size * 2 - 1;
                        Vector3 d;
                        switch (f)
                        {
                            case 0: d = new Vector3(1, -v, -u); break;
                            case 1: d = new Vector3(-1, -v, u); break;
                            case 2: d = new Vector3(u, 1, v); break;
                            case 3: d = new Vector3(u, -1, -v); break;
                            case 4: d = new Vector3(u, -v, 1); break;
                            default: d = new Vector3(-u, -v, -1); break;
                        }
                        px[y * size + x] = Studio(d.normalized);
                    }
                cm.SetPixels(px, (CubemapFace)f);
            }
            cm.Apply(true, false);
            return cm;
        }
        static Color Studio(Vector3 d)
        {
            // 天顶偏亮的冷灰、地平线中灰、地面深色；两块柔光箱 + 一条冷色轮廓光带
            float y = d.y;
            // 深色背景 + 高亮柔光条：钢面才会有明暗对比强烈的「镜面」反射
            Color c = y > 0 ? Color.Lerp(new Color(0.1f, 0.11f, 0.13f), new Color(0.3f, 0.32f, 0.36f), Mathf.Pow(y, 0.7f))
                            : Color.Lerp(new Color(0.09f, 0.09f, 0.1f), new Color(0.02f, 0.02f, 0.025f), Mathf.Pow(-y, 0.6f));
            float az = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float box1 = Mathf.Clamp01(1 - Mathf.Abs(Mathf.DeltaAngle(az, 35)) / 28f) * Mathf.Clamp01(1 - Mathf.Abs(y - 0.45f) / 0.25f);
            float box2 = Mathf.Clamp01(1 - Mathf.Abs(Mathf.DeltaAngle(az, -120)) / 22f) * Mathf.Clamp01(1 - Mathf.Abs(y - 0.2f) / 0.35f);
            float strip = Mathf.Clamp01(1 - Mathf.Abs(y - 0.05f) / 0.06f) * 1.6f;
            float top = Mathf.Clamp01((y - 0.82f) / 0.1f) * Mathf.Clamp01(1 - Mathf.Abs(d.x) / 0.35f);
            float box3 = Mathf.Clamp01(1 - Mathf.Abs(Mathf.DeltaAngle(az, 150)) / 14f) * Mathf.Clamp01(1 - Mathf.Abs(y - 0.3f) / 0.5f);
            c += new Color(1, 0.97f, 0.92f) * Mathf.SmoothStep(0, 1, box1) * 6f;
            c += new Color(0.7f, 0.85f, 1f) * Mathf.SmoothStep(0, 1, box2) * 3.2f;
            c += new Color(1f, 0.95f, 0.88f) * Mathf.SmoothStep(0, 1, box3) * 4f;
            c += new Color(0.9f, 0.95f, 1f) * (strip + top * 2.5f);
            c.a = 1; return c;
        }
    }
}
