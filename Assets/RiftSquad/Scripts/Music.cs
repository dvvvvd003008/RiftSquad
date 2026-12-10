// 裂隙小队 · 程序合成背景音乐：每首曲子由一份「乐谱参数」在后台线程里合成（鼓 / 贝斯 / 铺底 / 琶音 / 主旋律），
// 无缝循环；切换时两条音轨交叉淡入淡出。主菜单、每章的每种地图布局、每个首领、PVP 购买 / 交战都不一样。
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace RiftSquad
{
    public static class Music
    {
        const int SR = 22050;
        static AudioSource srcA, srcB; static bool aActive = true;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float[]> done = new Dictionary<string, float[]>();
        static readonly HashSet<string> working = new HashSet<string>();
        static string want, playing;
        static float fadeK = 1;
        public static float volume = 0.5f;
        public static string Current { get { return playing; } }

        public static void Init(GameObject host)
        {
            srcA = host.AddComponent<AudioSource>(); srcB = host.AddComponent<AudioSource>();
            foreach (var s in new[] { srcA, srcB }) { s.loop = true; s.playOnAwake = false; s.spatialBlend = 0; s.volume = 0; s.priority = 0; }
            volume = PlayerPrefs.GetFloat("rift_music", 0.5f);
            Request("menu");
        }

        public static void Play(string key) { if (key == want) return; want = key; if (key != null) Request(key); }
        public static void Prefetch(string key) { Request(key); }

        static void Request(string key)
        {
            if (key == null || clips.ContainsKey(key)) return;
            lock (done) { if (done.ContainsKey(key) || working.Contains(key)) return; working.Add(key); }
            var spec = SpecFor(key);
            var th = new Thread(() =>
            {
                float[] data;
                try { data = Compose(spec); } catch { data = new float[SR]; }
                lock (done) { done[key] = data; working.Remove(key); }
            });
            th.IsBackground = true; th.Priority = System.Threading.ThreadPriority.BelowNormal; th.Start();
        }

        public static void Tick(float dt)
        {
            if (srcA == null) return;
            lock (done)
            {
                foreach (var kv in done)
                {
                    var c = AudioClip.Create("music_" + kv.Key, kv.Value.Length, 1, SR, false);
                    c.SetData(kv.Value, 0); clips[kv.Key] = c;
                }
                done.Clear();
            }
            var on = aActive ? srcA : srcB; var off = aActive ? srcB : srcA;
            if (want != playing && (want == null || clips.ContainsKey(want)))
            {
                // 交叉淡化：新曲在另一条音轨上从 0 开始淡入
                aActive = !aActive; var t = on; on = off; off = t;
                if (want != null) { on.clip = clips[want]; on.time = 0; on.volume = 0; on.Play(); }
                else on.Stop();
                playing = want; fadeK = 0;
            }
            fadeK = Mathf.Min(1, fadeK + dt / 2.2f);
            float v = volume * 0.55f;
            on.volume = playing != null ? v * Mathf.SmoothStep(0, 1, fadeK) : 0;
            off.volume = v * (1 - Mathf.SmoothStep(0, 1, Mathf.Min(1, fadeK * 1.4f)));
            if (off.volume <= 0.001f && off.isPlaying) off.Stop();
        }

        // ================= 乐谱参数 =================
        public class Spec
        {
            public int seed, root = 45, bars = 16, drums, bassStyle, arp, lead, padWave;
            public float bpm = 110, pad = 0.5f, dist, swing, bright = 0.5f, leadAmt = 0.5f, hatAmt = 0.5f, rev = 0.3f;
            public int[] scale, prog;
        }
        static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 }, Dorian = { 0, 2, 3, 5, 7, 9, 10 }, Phryg = { 0, 1, 3, 5, 7, 8, 10 },
            HarmMin = { 0, 2, 3, 5, 7, 8, 11 }, Lydian = { 0, 2, 4, 6, 7, 9, 11 }, Mixo = { 0, 2, 4, 5, 7, 9, 10 };

        static Spec SpecFor(string key)
        {
            var s = new Spec { seed = key.GetHashCode() & 0x7fffffff };
            var r = new System.Random(s.seed);
            if (key == "menu")
            {
                s.bpm = 84; s.root = 50; s.scale = Lydian; s.prog = new[] { 0, 4, 5, 3 }; s.drums = 0; s.bassStyle = 0; s.arp = 3; s.lead = 1; s.pad = 0.8f; s.leadAmt = 0.35f; s.rev = 0.55f; s.bright = 0.35f;
            }
            else if (key == "lobby")
            {
                s.bpm = 96; s.root = 48; s.scale = Dorian; s.prog = new[] { 0, 3, 6, 4 }; s.drums = 4; s.bassStyle = 1; s.arp = 1; s.lead = 0; s.pad = 0.6f; s.hatAmt = 0.3f; s.rev = 0.4f;
            }
            else if (key == "end")
            {
                s.bpm = 72; s.root = 45; s.scale = Minor; s.prog = new[] { 0, 5, 2, 6 }; s.drums = 0; s.bassStyle = 0; s.arp = 3; s.lead = 1; s.pad = 0.9f; s.leadAmt = 0.3f; s.rev = 0.6f; s.bars = 8;
            }
            else if (key == "pvpbuy")
            {
                s.bpm = 120; s.root = 40; s.scale = Phryg; s.prog = new[] { 0, 0, 1, 0 }; s.drums = 5; s.bassStyle = 2; s.arp = 0; s.lead = 0; s.pad = 0.45f; s.hatAmt = 0.7f; s.bars = 8; s.bright = 0.3f;
            }
            else if (key.StartsWith("pvp"))
            {
                int m = key[3] - '0';
                s.bpm = new[] { 128, 132, 140 }[m % 3]; s.root = new[] { 43, 41, 44 }[m % 3]; s.scale = new[] { Minor, HarmMin, Dorian }[m % 3];
                s.prog = new[] { new[] { 0, 5, 3, 4 }, new[] { 0, 1, 0, 4 }, new[] { 0, 6, 5, 6 } }[m % 3];
                s.drums = 1 + m % 2; s.bassStyle = 1 + m % 2; s.arp = 1 + m % 2; s.lead = 2; s.dist = 0.3f; s.pad = 0.4f; s.leadAmt = 0.4f; s.hatAmt = 0.65f; s.bright = 0.6f;
            }
            else if (key.StartsWith("boss"))
            {
                int b = key[4] - '0';
                s.bpm = new[] { 144, 150, 136 }[b % 3]; s.root = new[] { 38, 40, 36 }[b % 3]; s.scale = new[] { HarmMin, Phryg, HarmMin }[b % 3];
                s.prog = new[] { new[] { 0, 5, 6, 4 }, new[] { 0, 1, 0, 6 }, new[] { 0, 3, 5, 4, 0, 6, 5, 4 } }[b % 3];
                s.drums = 3; s.bassStyle = b == 1 ? 2 : 1; s.arp = b == 2 ? 2 : 1; s.lead = 2; s.dist = 0.6f + 0.15f * b; s.pad = 0.55f; s.leadAmt = 0.55f; s.hatAmt = 0.8f; s.bright = 0.7f; s.padWave = 1;
            }
            else
            {
                // act{A}_L{n}：每章的音色基调不同，每种地图布局再换调 / 速度 / 节奏型 / 旋律
                int a = key[3] - '0'; int lay = 0; int.TryParse(key.Substring(key.IndexOf('L') + 1), out lay);
                if (a == 0)
                {
                    s.bpm = 108 + lay * 4; s.root = new[] { 45, 47, 43, 48, 46 }[lay % 5]; s.scale = lay % 2 == 0 ? Minor : Dorian;
                    s.prog = new[] { new[] { 0, 5, 2, 6 }, new[] { 0, 3, 4, 3 }, new[] { 5, 3, 0, 4 }, new[] { 0, 6, 5, 4 }, new[] { 0, 2, 3, 4 } }[lay % 5];
                    s.drums = 1; s.bassStyle = 1; s.arp = 1 + lay % 2; s.lead = 1; s.pad = 0.6f; s.bright = 0.55f;
                }
                else if (a == 1)
                {
                    s.bpm = 122 + lay * 3; s.root = new[] { 40, 42, 38, 41, 39 }[lay % 5]; s.scale = lay % 2 == 0 ? Phryg : Minor;
                    s.prog = new[] { new[] { 0, 0, 1, 0 }, new[] { 0, 5, 6, 5 }, new[] { 0, 3, 1, 0 }, new[] { 0, 6, 0, 5 }, new[] { 0, 1, 3, 1 } }[lay % 5];
                    s.drums = 2; s.bassStyle = 2; s.arp = 2; s.lead = lay % 2 == 0 ? 2 : 1; s.dist = 0.35f; s.pad = 0.4f; s.hatAmt = 0.7f; s.swing = 0.08f; s.bright = 0.45f;
                }
                else
                {
                    s.bpm = 96 + lay * 4; s.root = new[] { 44, 46, 42, 45, 43 }[lay % 5]; s.scale = lay % 2 == 0 ? HarmMin : Mixo;
                    s.prog = new[] { new[] { 0, 5, 3, 4 }, new[] { 0, 6, 3, 4 }, new[] { 0, 2, 5, 4 }, new[] { 0, 4, 5, 6 }, new[] { 0, 3, 6, 4 } }[lay % 5];
                    s.drums = 4; s.bassStyle = 3; s.arp = 3; s.lead = 1; s.pad = 0.85f; s.rev = 0.55f; s.bright = 0.4f; s.padWave = 1;
                }
                s.leadAmt = 0.4f + (float)r.NextDouble() * 0.15f;
            }
            return s;
        }

        // ================= 合成 =================
        static float Mtof(float m) { return 440f * Mathf.Pow(2, (m - 69) / 12f); }
        static int Deg(Spec s, int d, int oct = 0) { int n = s.scale.Length; int o = Mathf.FloorToInt(d / (float)n); int i = ((d % n) + n) % n; return s.root + s.scale[i] + 12 * (o + oct); }

        static float[] Compose(Spec s)
        {
            var rnd = new System.Random(s.seed);
            float beat = 60f / s.bpm; int totalBeats = s.bars * 4;
            int N = Mathf.RoundToInt(totalBeats * beat * SR);
            var buf = new float[N]; var pad = new float[N];
            int chords = s.prog.Length;
            float chordBeats = 8;                             // 每个和弦 2 小节
            int nChords = Mathf.Max(1, totalBeats / 8);
            System.Func<float, int> At = t => Mathf.RoundToInt(t * SR);
            // ---- 铺底 / 和弦 ----
            for (int c = 0; c < nChords; c++)
            {
                int dgr = s.prog[c % chords];
                float t0 = c * chordBeats * beat, len = chordBeats * beat;
                foreach (int k in new[] { 0, 2, 4, 6 })
                {
                    if (k == 6 && s.pad < 0.6f) continue;
                    float f = Mtof(Deg(s, dgr + k, 1));
                    Pad(pad, At(t0), At(len + beat * 1.5f), f, s.pad * (k == 6 ? 0.06f : 0.1f), s.padWave, s.bright, rnd);
                }
            }
            // ---- 贝斯 ----
            for (int c = 0; c < nChords; c++)
            {
                int dgr = s.prog[c % chords]; float t0 = c * chordBeats * beat;
                float f = Mtof(Deg(s, dgr, -1));
                switch (s.bassStyle)
                {
                    case 0: Bass(buf, At(t0), At(chordBeats * beat * 0.98f), f, 0.22f, 0.25f, s.dist, false); break;
                    case 1: for (int i = 0; i < chordBeats * 2; i++) Bass(buf, At(t0 + i * beat * 0.5f), At(beat * 0.45f), f * (i % 8 == 7 ? 2 : 1), 0.2f, 0.55f, s.dist, true); break;
                    case 2: for (int i = 0; i < chordBeats * 4; i++) if (i % 4 != 0) Bass(buf, At(t0 + i * beat * 0.25f), At(beat * 0.22f), f * (i % 16 == 14 ? 1.5f : 1), 0.2f, 0.7f, s.dist, true); break;
                    default:
                        for (int i = 0; i < chordBeats; i++) { int dd = new[] { 0, 4, 7, 4 }[i % 4]; Bass(buf, At(t0 + i * beat), At(beat * 0.9f), Mtof(Deg(s, dgr, -1)) * Mathf.Pow(2, dd / 12f), 0.18f, 0.35f, s.dist, false); }
                        break;
                }
            }
            // ---- 鼓 ----
            for (int b = 0; b < totalBeats; b++)
            {
                float t = b * beat; int bar = b / 4, inBar = b % 4;
                bool fill = bar % 4 == 3 && inBar >= 2;
                switch (s.drums)
                {
                    case 1:   // 四拍底鼓
                        Kick(buf, At(t), 0.55f);
                        if (inBar % 2 == 1) Snare(buf, At(t), 0.32f, rnd);
                        for (int h = 0; h < 2; h++) Hat(buf, At(t + h * beat * 0.5f + (h == 1 ? s.swing * beat : 0)), h == 1 ? 0.12f * s.hatAmt * 2 : 0.06f * s.hatAmt * 2, rnd, h == 1 && inBar == 3);
                        if (fill) Snare(buf, At(t + beat * 0.75f), 0.18f, rnd);
                        break;
                    case 2:   // 碎拍
                        if (inBar == 0 || (inBar == 2 && rnd.NextDouble() < 0.5)) Kick(buf, At(t), 0.55f);
                        if (inBar == 1 || inBar == 3) Snare(buf, At(t), 0.34f, rnd);
                        Kick(buf, At(t + beat * 0.75f), inBar == 1 ? 0.4f : 0);
                        for (int h = 0; h < 4; h++) Hat(buf, At(t + h * beat * 0.25f + (h % 2 == 1 ? s.swing * beat : 0)), (h % 2 == 0 ? 0.07f : 0.04f) * s.hatAmt * 2, rnd, false);
                        if (fill) for (int q = 0; q < 4; q++) Snare(buf, At(t + q * beat * 0.25f), 0.1f + q * 0.04f, rnd);
                        break;
                    case 3:   // 首领：双踩 + 重军鼓
                        Kick(buf, At(t), 0.6f); Kick(buf, At(t + beat * 0.5f), 0.45f);
                        if (inBar % 2 == 1) { Snare(buf, At(t), 0.42f, rnd); Tom(buf, At(t + beat * 0.75f), 110, 0.2f); }
                        for (int h = 0; h < 4; h++) Hat(buf, At(t + h * beat * 0.25f), (h % 2 == 0 ? 0.08f : 0.05f) * s.hatAmt * 2, rnd, h == 2);
                        if (fill) for (int q = 0; q < 4; q++) Tom(buf, At(t + q * beat * 0.25f), 160 - q * 25, 0.25f);
                        if (bar % 8 == 0 && inBar == 0) Crash(buf, At(t), 0.22f, rnd);
                        break;
                    case 4:   // 半速：大底鼓 + 第三拍军鼓 + 稀疏镲
                        if (inBar == 0) Kick(buf, At(t), 0.6f);
                        if (inBar == 2) Snare(buf, At(t), 0.3f, rnd);
                        if (inBar == 3 && bar % 2 == 1) Kick(buf, At(t + beat * 0.5f), 0.4f);
                        Hat(buf, At(t + beat * 0.5f), 0.07f * s.hatAmt * 2, rnd, false);
                        break;
                    case 5:   // 购买阶段：心跳般的底鼓 + 秒表滴答
                        if (inBar == 0 || inBar == 2) Kick(buf, At(t), inBar == 0 ? 0.5f : 0.3f);
                        Hat(buf, At(t), 0.09f * s.hatAmt, rnd, false); Hat(buf, At(t + beat * 0.5f), 0.05f * s.hatAmt, rnd, false);
                        break;
                }
            }
            // ---- 琶音 ----
            if (s.arp > 0)
            {
                int[] pat = s.arp == 1 ? new[] { 0, 2, 4, 7, 4, 2, 0, 4 } : s.arp == 2 ? new[] { 0, 4, 2, 7, 0, 5, 2, 4 } : new[] { 0, 4, 7, 9, 7, 4 };
                float step = s.arp == 3 ? beat * 0.5f : beat * 0.25f;
                int steps = Mathf.RoundToInt(totalBeats * beat / step);
                for (int i = 0; i < steps; i++)
                {
                    float t = i * step; int c = Mathf.FloorToInt(t / (chordBeats * beat)) % nChords; int dgr = s.prog[c % chords];
                    int note = Deg(s, dgr + pat[i % pat.Length], s.arp == 3 ? 1 : 2);
                    float acc = i % 4 == 0 ? 1 : 0.7f;
                    Pluck(buf, At(t + (i % 2 == 1 ? s.swing * beat : 0)), At(step * (s.arp == 3 ? 2.5f : 1.6f)), Mtof(note), 0.075f * acc, s.bright, s.arp == 2);
                }
            }
            // ---- 主旋律（在音阶上随机游走，乐句 2 小节、第二遍重复变奏）----
            if (s.lead > 0)
            {
                float lt = 0; int deg = 4; var phrase = new List<KeyValuePair<float, int>>();
                float phraseLen = 8 * beat;
                while (lt < phraseLen - 0.01f)
                {
                    float d = beat * new[] { 0.5f, 0.5f, 1, 1, 1.5f, 2 }[rnd.Next(6)];
                    if (s.lead == 2) d = beat * new[] { 0.25f, 0.5f, 0.5f, 1 }[rnd.Next(4)];
                    d = Mathf.Min(d, phraseLen - lt);
                    deg += rnd.Next(-2, 3); deg = Mathf.Clamp(deg, 0, 9);
                    phrase.Add(new KeyValuePair<float, int>(d, rnd.NextDouble() < 0.12 ? -99 : deg));
                    lt += d;
                }
                int reps = Mathf.Max(1, Mathf.RoundToInt(totalBeats * beat / phraseLen));
                for (int rp = 0; rp < reps; rp++)
                {
                    if (s.lead == 1 && rp % 4 == 0 && s.drums != 0) continue;   // 每 4 段留一段空白，别太吵
                    float t = rp * phraseLen; int c0 = Mathf.FloorToInt(t / (chordBeats * beat)) % nChords; int shift = s.prog[c0 % chords] % 3 == 0 ? 0 : (rp % 2);
                    foreach (var kv in phrase)
                    {
                        if (kv.Value != -99) Lead(buf, At(t), At(kv.Key * 0.95f), Mtof(Deg(s, kv.Value + shift, 2)), 0.09f * s.leadAmt, s.lead == 2);
                        t += kv.Key;
                    }
                }
            }
            // ---- 混音：铺底加混响，整体软削波，结尾和开头无缝衔接 ----
            Reverb(pad, s.rev + 0.15f);
            var outb = new float[N];
            var wet = (float[])buf.Clone(); Reverb(wet, s.rev * 0.6f);
            float peak = 0.001f;
            for (int i = 0; i < N; i++) { float v = buf[i] * 0.75f + wet[i] * 0.25f + pad[i]; v = (float)System.Math.Tanh(v * 1.3f) * 0.85f; outb[i] = v; peak = Mathf.Max(peak, Mathf.Abs(v)); }
            float g = 0.9f / peak; for (int i = 0; i < N; i++) outb[i] *= g;
            // 循环接缝：把结尾最后 ~10ms 平滑拉到开头的值，避免“咔”一声
            int seam = Mathf.Min(256, N / 4); float jump = outb[0] - outb[N - 1];
            for (int j = 0; j < seam; j++) outb[N - 1 - j] += jump * (1 - j / (float)seam) * (1 - j / (float)seam);
            return outb;
        }

        // 写入（超出结尾的部分绕回开头，保证循环无缝）
        static void Add(float[] b, int i, float v) { int n = b.Length; if (i >= n) i %= n; if (i >= 0) b[i] += v; }

        static void Kick(float[] b, int s0, float amp)
        {
            if (amp <= 0) return;
            int len = SR / 3; double ph = 0;
            for (int i = 0; i < len; i++) { float t = i / (float)SR; float f = 45 + 110 * Mathf.Exp(-t * 28); ph += f / SR; Add(b, s0 + i, (float)System.Math.Sin(ph * 6.2832) * Mathf.Exp(-t * 9) * amp + (i < 60 ? amp * 0.3f * (1 - i / 60f) : 0)); }
        }
        static void Snare(float[] b, int s0, float amp, System.Random r)
        {
            int len = SR / 5; float lp = 0;
            for (int i = 0; i < len; i++) { float t = i / (float)SR; float n = (float)(r.NextDouble() * 2 - 1); lp += 0.5f * (n - lp); Add(b, s0 + i, ((n - lp * 0.6f) * Mathf.Exp(-t * 18) + Mathf.Sin(t * 190 * 6.2832f) * Mathf.Exp(-t * 30) * 0.6f) * amp); }
        }
        static void Hat(float[] b, int s0, float amp, System.Random r, bool open)
        {
            int len = open ? SR / 6 : SR / 25; float prev = 0;
            for (int i = 0; i < len; i++) { float t = i / (float)SR; float n = (float)(r.NextDouble() * 2 - 1); float hp = n - prev; prev = n; Add(b, s0 + i, hp * Mathf.Exp(-t * (open ? 14 : 80)) * amp); }
        }
        static void Crash(float[] b, int s0, float amp, System.Random r)
        {
            int len = SR * 2; float prev = 0;
            for (int i = 0; i < len; i++) { float t = i / (float)SR; float n = (float)(r.NextDouble() * 2 - 1); float hp = n - prev; prev = n; Add(b, s0 + i, hp * Mathf.Exp(-t * 2.2f) * amp); }
        }
        static void Tom(float[] b, int s0, float f0, float amp)
        {
            int len = SR / 4; double ph = 0;
            for (int i = 0; i < len; i++) { float t = i / (float)SR; ph += (f0 * (1 + Mathf.Exp(-t * 20) * 0.5f)) / SR; Add(b, s0 + i, (float)System.Math.Sin(ph * 6.2832) * Mathf.Exp(-t * 12) * amp); }
        }
        static void Bass(float[] b, int s0, int len, float f, float amp, float env, float dist, bool pluck)
        {
            double ph = 0; float lp = 0, lp2 = 0;
            int rel = SR / 60;
            for (int i = 0; i < len + rel; i++)
            {
                float t = i / (float)SR;
                ph += f / SR; float saw = (float)(2 * (ph - System.Math.Floor(ph + 0.5)));
                float sq = (ph - System.Math.Floor(ph)) < 0.5 ? 1 : -1;
                float x = saw * 0.7f + sq * 0.3f;
                float cut = 0.03f + (pluck ? 0.25f * Mathf.Exp(-t * 14) * env : 0.08f * env);
                lp += cut * (x - lp); lp2 += cut * (lp - lp2);
                float v = lp2 * 1.6f + Mathf.Sin((float)(ph * 6.2832)) * 0.5f;
                if (dist > 0) v = (float)System.Math.Tanh(v * (1 + dist * 4)) / (1 + dist);
                float e = Mathf.Min(1, i / 80f) * (i > len ? 1 - (i - len) / (float)rel : 1);
                Add(b, s0 + i, v * e * amp);
            }
        }
        static void Pad(float[] b, int s0, int len, float f, float amp, int wave, float bright, System.Random r)
        {
            double p1 = r.NextDouble(), p2 = r.NextDouble(), p3 = r.NextDouble(); float lp = 0;
            float att = SR * 0.6f, rel = SR * 1.2f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                p1 += f * 0.997f / SR; p2 += f * 1.003f / SR; p3 += f * 0.5f / SR;
                float x;
                if (wave == 1) x = (float)(System.Math.Sin(p1 * 6.2832) + System.Math.Sin(p2 * 6.2832) * 0.8 + System.Math.Sin(p1 * 12.566) * 0.25 + System.Math.Sin(p3 * 6.2832) * 0.4);
                else x = (float)(2 * (p1 - System.Math.Floor(p1 + 0.5)) + 2 * (p2 - System.Math.Floor(p2 + 0.5)) + System.Math.Sin(p3 * 6.2832) * 0.6);
                float cut = 0.02f + 0.04f * bright + 0.015f * Mathf.Sin(t * 0.7f);
                lp += cut * (x - lp);
                float e = Mathf.Min(1, i / att) * Mathf.Clamp01((len - i) / rel);
                Add(b, s0 + i, lp * e * amp);
            }
        }
        static void Pluck(float[] b, int s0, int len, float f, float amp, float bright, bool square)
        {
            double ph = 0; float lp = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR; ph += f / SR;
                float x = square ? ((ph - System.Math.Floor(ph)) < 0.5 ? 1f : -1f) : (float)(2 * (ph - System.Math.Floor(ph + 0.5)));
                lp += (0.08f + 0.3f * bright * Mathf.Exp(-t * 20)) * (x - lp);
                Add(b, s0 + i, lp * Mathf.Exp(-t * 9) * Mathf.Min(1, i / 30f) * amp);
            }
        }
        static void Lead(float[] b, int s0, int len, float f, float amp, bool aggressive)
        {
            double ph = 0, ph2 = 0; float lp = 0;
            int rel = SR / 10;
            for (int i = 0; i < len + rel; i++)
            {
                float t = i / (float)SR;
                float vib = 1 + (t > 0.15f ? 0.006f * Mathf.Sin(t * 33) : 0);
                ph += f * vib / SR; ph2 += f * 1.005f * vib / SR;
                float x = aggressive ? (float)(2 * (ph - System.Math.Floor(ph + 0.5)) + 2 * (ph2 - System.Math.Floor(ph2 + 0.5))) * 0.5f
                                     : (float)(System.Math.Sin(ph * 6.2832) * 0.7 + (2 * System.Math.Abs(2 * (ph - System.Math.Floor(ph + 0.5))) - 1) * 0.4);
                lp += (aggressive ? 0.18f : 0.3f) * (x - lp);
                float e = Mathf.Min(1, i / 200f) * (i > len ? 1 - (i - len) / (float)rel : 1) * (0.8f + 0.2f * Mathf.Exp(-t * 6));
                Add(b, s0 + i, lp * e * amp);
            }
        }
        // 简易混响：4 条带阻尼的梳状延迟（循环缓冲，尾巴绕回开头）
        static void Reverb(float[] b, float amt)
        {
            if (amt <= 0) return;
            int n = b.Length; var wet = new float[n];
            foreach (int d in new[] { 1557, 1617, 1491, 1422 })
            {
                var line = new float[d]; int idx = 0; float lp = 0;
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < n; i++)
                    {
                        float y = line[idx];
                        lp += 0.4f * (y - lp);
                        line[idx] = b[i] + lp * 0.78f;
                        idx = (idx + 1) % d;
                        if (pass == 1) wet[i] += y * 0.25f;
                    }
            }
            for (int i = 0; i < n; i++) b[i] = b[i] * (1 - amt * 0.3f) + wet[i] * amt;
        }

        public static float[] Render(string key) { return Compose(SpecFor(key)); }
        public static string[] AllKeys()
        {
            var l = new List<string> { "menu", "lobby", "end", "pvpbuy", "pvp0", "pvp1", "pvp2", "boss0", "boss1", "boss2" };
            for (int a = 0; a < 3; a++) for (int i = 0; i < GameData.LayoutNames[a].Length; i++) l.Add("act" + a + "_L" + i);
            return l.ToArray();
        }
        // 导出 wav（测试用）
        public static void Dump(string dir, string[] keys)
        {
            System.IO.Directory.CreateDirectory(dir);
            foreach (var k in keys)
            {
                var data = Compose(SpecFor(k));
                using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(dir, "music_" + k + ".wav"))))
                {
                    int bytes = data.Length * 2;
                    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                    w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
                    w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                    foreach (var s in data) w.Write((short)Mathf.Clamp(s * 32767, -32768, 32767));
                }
            }
        }
    }

    public partial class Game
    {
        // 根据当前界面 / 阶段选曲
        string MusicKey()
        {
            if (screen != UiScreen.InGame || latest == null) return "menu";
            var ph = latest.ph;
            if (ph == Phase.Lobby) return "lobby";
            if (Pvp)
            {
                if (ph == Phase.MatchEnd) return "end";
                if (ph == Phase.Buy) return "pvpbuy";
                return "pvp" + Mathf.Clamp(map != null ? map.pvp : 0, 0, 9);
            }
            if (ph == Phase.GameOver || ph == Phase.Victory) return "end";
            if (map == null) return "lobby";
            if (map.boss) return "boss" + map.act;
            return "act" + map.act + "_L" + map.layoutId;
        }
        void TickMusic()
        {
            var k = MusicKey(); Music.Play(k);
            if (k == "pvpbuy" && map != null) Music.Prefetch("pvp" + Mathf.Clamp(map.pvp, 0, 9));
            if (k == "lobby") Music.Prefetch("act0_L0");
            Music.Tick(Time.unscaledDeltaTime);
        }
    }
}