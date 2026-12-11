// 裂隙小队 · 特效：粒子池（火花/光晕/烟雾/碎片/地面冲击环）、弹道、弹孔、弹壳、敌人碎裂
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    // 简单的生命周期特效
    public class Fx : MonoBehaviour
    {
        public float life, t; public System.Action<Fx, float, float> update;
        void Update()
        {
            t += Time.deltaTime;
            float k = t / life;
            if (k >= 1) { Destroy(gameObject); return; }
            if (update != null) update(this, k, Time.deltaTime);
        }
        public static Fx Make(GameObject g, float life, System.Action<Fx, float, float> update)
        {
            var f = g.AddComponent<Fx>(); f.life = life; f.update = update; return f;
        }
    }

    // 粒子池：每种粒子一个常驻的世界空间粒子系统，用 Emit 发射
    public static class PFX
    {
        static Transform root;
        public static ParticleSystem sparks, glow, smoke, debris, groundRing, embers;

        static void Init()
        {
            if (root != null) return;
            root = new GameObject("PFX").transform;
            Object.DontDestroyOnLoad(root.gameObject);
            sparks = Make("sparks", Mats.Particle(Tex.Dot(), true, "pfxSpark"), ParticleSystemRenderMode.Stretch, 1.2f, 800);
            var r = sparks.GetComponent<ParticleSystemRenderer>(); r.velocityScale = 0.035f; r.lengthScale = 1.5f;
            var dr = sparks.limitVelocityOverLifetime; dr.enabled = true; dr.drag = 2.5f; dr.limit = 1000;
            glow = Make("glow", Mats.Particle(Tex.Soft(), true, "pfxGlow"), ParticleSystemRenderMode.Billboard, 0, 400);
            SizeCurve(glow, AnimationCurve.EaseInOut(0, 0.6f, 1, 1.4f));
            smoke = Make("smoke", Mats.Particle(Tex.Smoke(), false, "pfxSmoke"), ParticleSystemRenderMode.Billboard, -0.05f, 300);
            SizeCurve(smoke, AnimationCurve.EaseInOut(0, 0.5f, 1, 1.8f));
            var sd = smoke.limitVelocityOverLifetime; sd.enabled = true; sd.drag = 1.8f; sd.limit = 1000;
            var srot = smoke.rotationOverLifetime; srot.enabled = true; srot.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
            embers = Make("embers", Mats.Particle(Tex.Dot(), true, "pfxEmber"), ParticleSystemRenderMode.Billboard, 0.6f, 400);
            var ed = embers.limitVelocityOverLifetime; ed.enabled = true; ed.drag = 1.2f; ed.limit = 1000;
            // 碎片：受光的小方块，会在地面弹跳
            debris = Make("debris", Mats.Lit(GameData.Hex(0x30323c), Color.black, 0, 0.5f, 0.5f), ParticleSystemRenderMode.Mesh, 2.2f, 300);
            var dRen = debris.GetComponent<ParticleSystemRenderer>(); dRen.mesh = MeshGen.BevelBox(1, 1, 1, 0.15f, 1); dRen.alignment = ParticleSystemRenderSpace.World;
            dRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var col = debris.collision; col.enabled = true; col.type = ParticleSystemCollisionType.Planes;
            var plane = new GameObject("groundPlane").transform; plane.SetParent(root, false);
            col.SetPlane(0, plane); col.bounce = 0.35f; col.dampen = 0.4f; col.lifetimeLoss = 0;
            var drot = debris.rotationOverLifetime; drot.enabled = true; drot.separateAxes = true;
            drot.x = new ParticleSystem.MinMaxCurve(-8, 8); drot.y = new ParticleSystem.MinMaxCurve(-8, 8); drot.z = new ParticleSystem.MinMaxCurve(-8, 8);
            var dsz = debris.sizeOverLifetime; dsz.enabled = true; dsz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.75f, 1), new Keyframe(1, 0)));
            groundRing = Make("ring", Mats.Particle(Tex.Ring(), true, "pfxRing"), ParticleSystemRenderMode.HorizontalBillboard, 0, 60);
            SizeCurve(groundRing, AnimationCurve.EaseInOut(0, 0.1f, 1, 1f));
        }

        static ParticleSystem Make(string name, Material m, ParticleSystemRenderMode mode, float gravity, int max)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = gravity;
            main.startLifetime = 1; main.startSpeed = 0; main.startSize = 1;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m; r.renderMode = mode;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.maxParticleSize = 4;
            ps.Play();
            return ps;
        }
        static void SizeCurve(ParticleSystem ps, AnimationCurve c)
        {
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, c);
        }

        public static void Emit(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c, float rot = 0)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = rot, applyShapeToPosition = false };
            ps.Emit(e, 1);
        }
        public static ParticleSystem Sparks { get { Init(); return sparks; } }
        public static ParticleSystem Glow { get { Init(); return glow; } }
        public static ParticleSystem Smoke { get { Init(); return smoke; } }
        public static ParticleSystem Debris { get { Init(); return debris; } }
        public static ParticleSystem GroundRing { get { Init(); return groundRing; } }
        public static ParticleSystem Embers { get { Init(); return embers; } }
    }

    public static class Effects
    {
        static Vector3 RandDir(Vector3 n, float cone)
        {
            var r = Random.onUnitSphere;
            if (Vector3.Dot(r, n) < 0) r = -r;
            return Vector3.Slerp(n, r, cone).normalized;
        }
        static Color HDR(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1); }

        // 弹道：一段快速飞行的亮光 + 迅速淡出的细轨迹
        public static void Tracer(Vector3 from, Vector3 to, Color c, float width, float life)
        {
            var g = new GameObject("Tracer");
            var trail = g.AddComponent<LineRenderer>();
            trail.positionCount = 2; trail.SetPosition(0, from); trail.SetPosition(1, to);
            trail.startWidth = width * 0.5f; trail.endWidth = width * 1.2f;
            var tm = Mats.Particle(null, true, null); trail.material = tm;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; trail.receiveShadows = false;
            var hg = new GameObject("head"); hg.transform.SetParent(g.transform, false);
            var head = hg.AddComponent<LineRenderer>();
            head.positionCount = 2; head.startWidth = width * 1.6f; head.endWidth = width * 2.2f;
            var hm = Mats.Particle(Tex.Soft(), true, null); head.material = hm;
            head.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; head.receiveShadows = false;
            float dist = Vector3.Distance(from, to);
            float travel = Mathf.Clamp(dist / 260f, 0.02f, 0.12f);
            float total = Mathf.Max(life, travel + 0.04f);
            var wc = Color.Lerp(c, Color.white, 0.35f);
            Fx.Make(g, total, (f, k, dt) =>
            {
                float t = f.t;
                float a = Mathf.Clamp01(1 - t / Mathf.Max(0.01f, life));
                Mats.SetFxColor(tm, c, 0.55f * a * a, 1.8f);
                float hk = Mathf.Clamp01(t / travel);
                float tail = Mathf.Clamp01(hk - 3.5f / Mathf.Max(1, dist));
                head.SetPosition(0, Vector3.Lerp(from, to, tail)); head.SetPosition(1, Vector3.Lerp(from, to, hk));
                Mats.SetFxColor(hm, wc, hk >= 1 ? 0 : 1, 4f);
            });
        }

        // 命中墙面/地面：火花 + 光点 + 尘烟 + 弹孔
        public static void Impact(Vector3 p, Vector3 n, Color c, bool decal = true)
        {
            if (n.sqrMagnitude < 0.01f) n = Vector3.up;
            var hot = Color.Lerp(GameData.Hex(0xffc070), c, 0.3f);
            for (int i = 0; i < 7; i++) PFX.Emit(PFX.Sparks, p + n * 0.02f, RandDir(n, 0.75f) * Random.Range(3f, 9f), Random.Range(0.025f, 0.05f), Random.Range(0.12f, 0.35f), HDR(hot, 3f));
            PFX.Emit(PFX.Glow, p + n * 0.05f, Vector3.zero, 0.5f, 0.08f, HDR(hot, 2.5f));
            PFX.Emit(PFX.Smoke, p + n * 0.1f, n * Random.Range(0.6f, 1.2f) + Random.insideUnitSphere * 0.2f, Random.Range(0.35f, 0.6f), Random.Range(0.6f, 1.0f), new Color(0.55f, 0.55f, 0.6f, 0.45f), Random.value * 6);
            if (Random.value < 0.5f) PFX.Emit(PFX.Debris, p + n * 0.05f, RandDir(n, 0.6f) * Random.Range(2f, 4f), Random.Range(0.025f, 0.05f), Random.Range(0.8f, 1.4f), Color.white, Random.value * 6);
            if (decal) Decals.Add(p, n);
        }
        public static void Impact(Vector3 p, Color c) { Impact(p, Vector3.up, c, false); }

        // 命中敌人：彩色飞溅 + 闪光（爆头更大更亮）
        public static void EnemyHit(Vector3 p, Vector3 dir, Color c, bool head)
        {
            var back = -dir.normalized;
            int n = head ? 12 : 6;
            for (int i = 0; i < n; i++) PFX.Emit(PFX.Sparks, p, (RandDir(back, 0.9f) + dir * 0.6f).normalized * Random.Range(3f, head ? 11f : 7f), Random.Range(0.03f, 0.06f), Random.Range(0.15f, 0.4f), HDR(c, 2.5f));
            for (int i = 0; i < (head ? 4 : 2); i++) PFX.Emit(PFX.Embers, p, Random.insideUnitSphere * 2.5f + Vector3.up, Random.Range(0.06f, 0.12f), Random.Range(0.3f, 0.6f), HDR(c, 2f));
            PFX.Emit(PFX.Glow, p, Vector3.zero, head ? 1.1f : 0.6f, 0.09f, HDR(head ? Color.Lerp(c, Color.white, 0.6f) : c, 2.5f));
        }

        public static void Burst(Vector3 p, Color c, int n = 12, float speed = 6, float size = 0.12f, float life = 0.6f)
        {
            for (int i = 0; i < n; i++)
            {
                var v = new Vector3(Random.Range(-1f, 1f), Random.Range(0f, 1.5f), Random.Range(-1f, 1f)).normalized * speed * Random.Range(0.4f, 1.4f);
                PFX.Emit(PFX.Sparks, p, v, size * 0.5f, life * Random.Range(0.4f, 0.9f), HDR(c, 3f));
                if (i % 2 == 0) PFX.Emit(PFX.Embers, p, v * 0.5f, size * 0.8f, life * Random.Range(0.6f, 1.2f), HDR(c, 2f));
                if (i % 3 == 0) PFX.Emit(PFX.Debris, p, v * 0.6f, size * Random.Range(0.6f, 1.4f), Random.Range(1f, 1.8f), Color.white, Random.value * 6);
            }
            PFX.Emit(PFX.Glow, p, Vector3.zero, size * 18, 0.15f, HDR(c, 2f));
            PFX.Emit(PFX.Smoke, p, Vector3.up * 0.5f, size * 8, 0.9f, new Color(c.r * 0.3f + 0.2f, c.g * 0.3f + 0.2f, c.b * 0.3f + 0.2f, 0.4f), Random.value * 6);
        }

        // 爆炸：火球 + 冲击环 + 烟 + 火花 + 闪光灯
        public static void Explosion(Vector3 p, float r, Color c, bool ring)
        {
            var hot = Color.Lerp(c, GameData.Hex(0xffe0a0), 0.4f);
            if (!ring)
            {
                PFX.Emit(PFX.Glow, p, Vector3.zero, r * 2.6f, 0.22f, HDR(Color.Lerp(hot, Color.white, 0.4f), 3f));
                for (int i = 0; i < 10; i++) PFX.Emit(PFX.Glow, p + Random.insideUnitSphere * r * 0.3f, Random.insideUnitSphere * r * 2.5f, r * Random.Range(0.6f, 1.1f), Random.Range(0.25f, 0.45f), HDR(Color.Lerp(c, hot, Random.value), 2.2f));
                for (int i = 0; i < 9; i++) PFX.Emit(PFX.Smoke, p + Random.insideUnitSphere * r * 0.4f, Random.insideUnitSphere * r * 1.4f + Vector3.up * 1.5f, r * Random.Range(0.7f, 1.2f), Random.Range(1.0f, 1.8f), new Color(0.12f, 0.1f, 0.1f, 0.65f), Random.value * 6);
                for (int i = 0; i < 24; i++) PFX.Emit(PFX.Sparks, p, Random.onUnitSphere * Random.Range(6f, 16f) + Vector3.up * 3, Random.Range(0.04f, 0.08f), Random.Range(0.3f, 0.8f), HDR(hot, 3f));
                for (int i = 0; i < 8; i++) PFX.Emit(PFX.Debris, p, Random.onUnitSphere * Random.Range(4f, 9f) + Vector3.up * 4, Random.Range(0.06f, 0.16f), Random.Range(1.2f, 2f), Color.white, Random.value * 6);
                FlashLight(p + Vector3.up * 0.5f, hot, r * 4, 6, 0.25f);
            }
            PFX.Emit(PFX.GroundRing, new Vector3(p.x, 0.08f, p.z), Vector3.zero, r * 2.4f, ring ? 0.55f : 0.4f, HDR(c, 2.5f));
            if (ring) for (int i = 0; i < 18; i++) { float a = i * Mathf.PI * 2 / 18; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); PFX.Emit(PFX.Smoke, new Vector3(p.x, 0.3f, p.z) + d * r * 0.3f, d * r * 2f, r * 0.35f, 0.7f, new Color(0.25f, 0.2f, 0.2f, 0.5f), Random.value * 6); }
        }

        public static void FlashLight(Vector3 p, Color c, float range, float intensity, float life)
        {
            var g = new GameObject("flashLight"); g.transform.position = p;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            Fx.Make(g, life, (f, k, dt) => l.intensity = intensity * (1 - k) * (1 - k));
        }

        public static void Lightning(List<Vector3> pts, Color c)
        {
            var g = new GameObject("Lightning");
            var lr = g.AddComponent<LineRenderer>();
            var list = new List<Vector3>();
            for (int i = 0; i < pts.Count - 1; i++)
                for (int j = 0; j <= 8; j++)
                {
                    float t = j / 8f; float jit = (j == 0 || j == 8) ? 0 : 0.3f;
                    list.Add(Vector3.Lerp(pts[i], pts[i + 1], t) + Random.insideUnitSphere * jit);
                }
            lr.positionCount = list.Count; lr.SetPositions(list.ToArray());
            lr.startWidth = lr.endWidth = 0.07f;
            var m = Mats.Particle(null, true, null); lr.material = m;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var p in pts) PFX.Emit(PFX.Glow, p, Vector3.zero, 0.7f, 0.12f, HDR(c, 2.5f));
            Fx.Make(g, 0.18f, (f, k, dt) => Mats.SetFxColor(m, c, 1 - k, 4f));
        }

        public static void Telegraph(float x, float z, float r, float t)
        {
            var g = new GameObject("Telegraph");
            g.transform.position = new Vector3(x, 0.06f, z);
            var red = GameData.Hex(0xff2a2a);
            Models.Cyl(g.transform, r, 0.02f, 0, 0, 0, Mats.Glow(red, 0.12f));
            Models.Ring(g.transform, r, 0.1f, Vector3.zero, Mats.Glow(red, 1, true, 3), 32);
            var gm = Mats.Glow(GameData.Hex(0xff5a2a), 0.3f, false);
            var grow = Models.Cyl(g.transform, r, 0.03f, 0, 0.01f, 0, gm);
            // 外圈向内收拢的预警环 + 十字刻度，越接近爆发闪得越快
            var sweepM = Mats.Glow(red, 1, false, 2.5f);
            var sweep = Models.Ring(g.transform, 1, 0.07f, new Vector3(0, 0.02f, 0), sweepM, 40);
            for (int i = 0; i < 4; i++) Models.Box(g.transform, 0.12f, 0.02f, r * 0.35f, Mathf.Sin(i * Mathf.PI / 2) * r * 0.8f, 0.01f, Mathf.Cos(i * Mathf.PI / 2) * r * 0.8f, Mats.Glow(red, 0.5f)).localRotation = Quaternion.Euler(0, i * 90, 0);
            Fx.Make(g, t, (f, k, dt) =>
            {
                float sr = Mathf.Lerp(1.5f, 1f, k) * r; sweep.localScale = new Vector3(sr, 1, sr);
                Mats.SetFxColor(sweepM, red, (1 - k * 0.3f) * (0.5f + 0.5f * Mathf.Abs(Mathf.Sin(f.t * (8 + k * 30)))), 2.5f);
                float s = Mathf.Max(0.01f, k) * r * 2; grow.localScale = new Vector3(s, 0.015f, s);
                Mats.SetFxColor(gm, GameData.Hex(0xff5a2a), 0.2f + 0.25f * Mathf.Abs(Mathf.Sin(f.t * 14)), 1.6f);
            });
        }

        // 敌人死亡：模型部件四散飞出、缩小消失
        public static void Gibs(EnemyView v, Vector3 hitDir, Color c)
        {
            if (v == null || v.gibbed) return;
            v.gibbed = true;
            var root = new GameObject("Gibs");
            var parts = new List<Transform>(); var vels = new List<Vector3>(); var spins = new List<Vector3>(); var scales = new List<Vector3>();
            var center = v.inner.position + Vector3.up * 0.6f;
            var rends = v.inner.GetComponentsInChildren<MeshRenderer>();
            int n = 0;
            foreach (var r in rends)
            {
                if (n++ > 22) break;
                var t = r.transform;
                foreach (var cl in t.GetComponents<Collider>()) Object.Destroy(cl);
                t.SetParent(root.transform, true);
                parts.Add(t); scales.Add(t.localScale);
                var dir = (t.position - center); if (dir.sqrMagnitude < 0.01f) dir = Random.onUnitSphere;
                vels.Add(dir.normalized * Random.Range(2f, 6f) + hitDir * Random.Range(1f, 4f) + Vector3.up * Random.Range(2f, 6f));
                spins.Add(Random.insideUnitSphere * 600);
            }
            PFX.Emit(PFX.GroundRing, new Vector3(center.x, 0.06f, center.z), Vector3.zero, 2.2f * Mathf.Max(0.7f, v.baseScale), 0.35f, c * 2.2f);
            PFX.Emit(PFX.Glow, center, Vector3.zero, 2.4f * Mathf.Max(0.7f, v.baseScale), 0.14f, Color.Lerp(c, Color.white, 0.5f) * 3f);
            Fx.Make(root, 1.4f, (f, k, dt) =>
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i] == null) continue;
                    var vv = vels[i]; vv.y -= 20 * dt; vels[i] = vv;
                    var p = parts[i].position + vv * dt;
                    if (p.y < 0.05f) { p.y = 0.05f; vels[i] = new Vector3(vv.x * 0.6f, -vv.y * 0.3f, vv.z * 0.6f); }
                    parts[i].position = p;
                    parts[i].Rotate(spins[i] * dt, Space.World);
                    float s = k < 0.65f ? 1 : 1 - (k - 0.65f) / 0.35f;
                    parts[i].localScale = scales[i] * Mathf.Max(0.001f, s);
                }
            });
        }

        // 弹壳
        public static void Shell(Vector3 p, Vector3 v, Quaternion rot, float groundY, bool shotgun)
        {
            Shells.Spawn(p, v, rot, groundY, shotgun);
        }
    }

    // 弹孔贴花池
    public static class Decals
    {
        static readonly List<Transform> pool = new List<Transform>(); static int next; static Material mat;
        public static void Add(Vector3 p, Vector3 n)
        {
            if (mat == null)
            {
                mat = Mats.Particle(Tex.Hole(), false, "decal");
                mat.SetFloat("_Src", 5); mat.SetFloat("_Dst", 10); mat.color = new Color(1, 1, 1, 0.9f);
                mat.renderQueue = 2450;
            }
            Transform t;
            if (pool.Count < 90)
            {
                var g = new GameObject("decal");
                Object.DontDestroyOnLoad(g);
                g.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad();
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                t = g.transform; pool.Add(t);
            }
            else { t = pool[next]; next = (next + 1) % pool.Count; if (t == null) return; }
            t.gameObject.SetActive(true);
            t.position = p + n * 0.012f;
            t.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0, 0, Random.value * 360);
            t.localScale = Vector3.one * Random.Range(0.12f, 0.2f);
        }
        public static void Clear() { foreach (var t in pool) if (t != null) t.gameObject.SetActive(false); }
    }

    // 弹壳池（自带简易物理）
    public class Shells : MonoBehaviour
    {
        class S { public Transform t; public Vector3 v, spin; public float life, groundY; public bool bounced; }
        static Shells inst; static Material brass, red;
        readonly List<S> list = new List<S>();
        public static int spawned;   // 测试用计数
        // 弹壳审计：换弹期间 / 开火期间分别生成了多少（Game 设置 inReload）
        public static System.Func<bool> inReload; public static int reloadSpawned, fireSpawned;
        public static void Spawn(Vector3 p, Vector3 v, Quaternion rot, float groundY, bool shotgun)
        {
            if (inReload != null && inReload()) reloadSpawned++; else fireSpawned++;
            spawned++;
            if (inst == null) { var g = new GameObject("Shells"); DontDestroyOnLoad(g); inst = g.AddComponent<Shells>(); }
            if (brass == null)
            {
                brass = Mats.Lit(GameData.Hex(0xd8a84a), GameData.Hex(0xff9a3a), 0.15f, 0.9f, 0.75f);
                red = Mats.Lit(GameData.Hex(0xb02a30), Color.black, 0, 0.2f, 0.5f);
            }
            S s = null;
            foreach (var q in inst.list) if (q.life <= 0) { s = q; break; }
            if (s == null)
            {
                if (inst.list.Count >= 18) {   // 同时最多 18 个（以前 40 个、每个留 2.5 秒：扫完一梭子再换弹，脚下一大堆弹壳）
                    s = inst.list[0]; inst.list.RemoveAt(0); inst.list.Add(s); }
                else
                {
                    var go = new GameObject("shell"); go.transform.SetParent(inst.transform, false);
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    s = new S { t = go.transform }; inst.list.Add(s);
                }
            }
            s.t.GetComponent<MeshFilter>().sharedMesh = shotgun ? MeshGen.Prism(8, 0.012f, 0.06f) : MeshGen.Prism(8, 0.006f, 0.03f);
            s.t.GetComponent<MeshRenderer>().sharedMaterial = shotgun ? red : brass;
            s.t.gameObject.SetActive(true); s.t.localScale = Vector3.one;
            s.t.position = p; s.t.rotation = rot * Quaternion.Euler(0, 0, 90);
            s.v = v; s.spin = new Vector3(Random.Range(-900, 900), Random.Range(-900, 900), Random.Range(-1400, 1400));
            s.life = 1.6f; s.groundY = groundY; s.bounced = false;
        }
        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var s in list)
            {
                if (s.life <= 0) continue;
                s.life -= dt;
                if (s.life <= 0) { s.t.gameObject.SetActive(false); continue; }
                s.v.y -= 18 * dt;
                var p = s.t.position + s.v * dt;
                if (p.y < s.groundY + 0.01f)
                {
                    p.y = s.groundY + 0.01f;
                    if (s.v.y < -1.5f) { s.v = new Vector3(s.v.x * 0.5f, -s.v.y * 0.35f, s.v.z * 0.5f); s.spin *= 0.5f; if (!s.bounced) { s.bounced = true; Sfx.Play("shell", 0.25f); s.life = Mathf.Min(s.life, 0.7f); } }
                    else { s.v = new Vector3(s.v.x * 0.9f, 0, s.v.z * 0.9f); s.spin *= 0.9f; }
                }
                s.t.position = p;
                s.t.Rotate(s.spin * dt, Space.Self);
                s.t.localScale = Vector3.one * Mathf.Clamp01(s.life / 0.25f);   // 最后 0.25 秒缩小消失
            }
        }
    }
}
