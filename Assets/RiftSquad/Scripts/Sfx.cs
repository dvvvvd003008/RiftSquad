// 裂隙小队 · 程序合成音效（启动时生成 AudioClip，不需要任何音频文件）
// 枪声分三层：瞬态（咔哒/爆裂）+ 主体（低频冲击）+ 尾音（带简易混响的衰减）
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static partial class Sfx
    {
        const int SR = 44100;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly List<AudioSource> pool = new List<AudioSource>(); static int next;
        public static float volume = 0.5f;
        static System.Random rnd = new System.Random(7);
        static readonly HashSet<string> noPitch = new HashSet<string> { "upgrade", "win", "lose", "banner", "revive", "pickup", "heartbeat", "killConfirm", "headKill", "bossRoar", "bossDie", "coin", "buy", "uiClick" };

        public static void Init(GameObject host)
        {
            for (int i = 0; i < 16; i++)
            {
                var s = host.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0;
                pool.Add(s);
            }
            volume = PlayerPrefs.GetFloat("rift_vol", 0.5f);
            InitPvp();
            // ---- 枪声 ----
            // ---- 枪声：五把枪各有独立的音色配方，每把 3 个随机变体（噪声种子不同），播放时再随机音高 / 音量 ----
            for (int v = 0; v < 3; v++)
            {
                float j = 1 + (v - 1) * 0.04f;   // 变体之间的细微差异
                // 突击步枪：干脆的中频爆裂 + 紧实的低频冲击 + 枪机复进「咔」+ 短房间尾音
                Make("rifle_" + v, 0.55f, (t, d) => HiCrack(t, 0.005f) * 0.55f + Body(t, 170 * j, 72, 0.055f) * 0.75f + Sine(820 * j, t) * Env(t, 0.0005f, 0.018f) * 0.22f
                    + Click(t - 0.045f, 1900) * 0.22f + Tail(t, 0.14f) * 0.22f, 9000, 0.2f, 0.35f);
                // 冲锋枪：很轻、很短、偏高的「啪」，带一点嗡嗡的锯齿 + 高频枪机声
                Make("smg_" + v, 0.3f, (t, d) => HiCrack(t, 0.004f) * 0.8f + Body(t, 300 * j, 150, 0.022f) * 0.32f + Sine(1650 * j, t) * Env(t, 0.0005f, 0.01f) * 0.14f + Saw(540 * j, t) * Env(t, 0.0005f, 0.012f) * 0.16f
                    + Click(t - 0.022f, 3400) * 0.2f + Tail(t, 0.05f) * 0.14f, 11000, 0.08f, 0.45f);
                // 霰弹枪：深沉的低频轰鸣 + 被闷住的爆炸噪声 + 很长的低频尾音
                Make("shotgun_" + v, 1.3f, (t, d) => Crack(t, 0.02f) * 0.55f + Body(t, 82 * j, 30, 0.24f) * 1.1f + Body(t, 160, 60, 0.06f) * 0.35f
                    + Tail(t, 0.55f) * 0.38f, 2600, 0.42f, 0.18f);
                // 狙击枪：超音速的尖锐「啪」（N 波）+ 沉重主体 + 远处两次回声 + 长混响
                Make("sniper_" + v, 1.8f, (t, d) => NWave(t, 0.0011f) * 0.8f + HiCrack(t, 0.004f) * 0.55f + Body(t, 130 * j, 38, 0.13f) * 0.9f
                    + (Tail(t - 0.21f, 0.18f) + Body(t - 0.21f, 90, 40, 0.1f) * 0.6f) * 0.28f + (Tail(t - 0.47f, 0.25f) + Body(t - 0.47f, 70, 35, 0.12f) * 0.5f) * 0.14f
                    + Tail(t, 0.6f) * 0.22f, 0, 0.38f, 0.3f);
                // 沙漠之鹰：厚重的爆裂 + 金属套筒的高频「铮」+ 套筒前后两声碰撞
                Make("deagle_" + v, 1.0f, (t, d) => Crack(t, 0.009f) * 0.75f + Body(t, 125 * j, 46, 0.11f) * 1.0f
                    + (Sine(2350 * j, t) * 0.12f + Sine(3480 * j, t) * 0.07f + Sine(5100, t) * 0.03f) * Env(t, 0.001f, 0.16f)
                    + Click(t - 0.028f, 1500) * 0.3f + Click(t - 0.07f, 2200) * 0.26f + Tail(t, 0.32f) * 0.3f, 0, 0.3f, 0.4f);
            }
            // 每把枪的空仓击发与换弹声（换弹动画里的 magOut / magIn 会自动换成当前枪的版本）
            Make("empty_rifle", 0.08f, (t, d) => Click(t, 2600) * 0.32f + Click(t - 0.012f, 1400) * 0.12f);
            Make("empty_smg", 0.05f, (t, d) => Click(t, 3600) * 0.3f);
            Make("empty_shotgun", 0.1f, (t, d) => Click(t, 1300) * 0.4f + Body(t, 300, 200, 0.02f) * 0.1f);
            Make("empty_sniper", 0.12f, (t, d) => Click(t, 2100) * 0.35f + Click(t - 0.03f, 1000) * 0.18f);
            Make("empty_deagle", 0.1f, (t, d) => Click(t, 1700) * 0.45f + Sine(2350, t) * Env(t, 0.001f, 0.05f) * 0.06f);
            Make("magOut_smg", 0.14f, (t, d) => Click(t, 2800) * 0.35f + Click(t - 0.03f, 1600) * 0.2f, 6000);
            Make("magIn_smg", 0.16f, (t, d) => Click(t, 2400) * 0.45f + Click(t - 0.02f, 4200) * 0.3f);
            Make("magOut_sniper", 0.22f, (t, d) => Click(t, 1300) * 0.45f + Noise() * Env(t - 0.05f, 0.01f, 0.1f) * 0.12f + Click(t - 0.08f, 700) * 0.25f, 3500);
            Make("magIn_sniper", 0.25f, (t, d) => Click(t, 1100) * 0.55f + Click(t - 0.05f, 2600) * 0.4f + Sine(180, t) * Env(t, 0.001f, 0.06f) * 0.3f);
            Make("magOut_deagle", 0.16f, (t, d) => Click(t, 2000) * 0.4f + Sine(2350, t) * Env(t - 0.02f, 0.001f, 0.06f) * 0.08f);
            Make("magIn_deagle", 0.2f, (t, d) => Click(t, 1600) * 0.55f + Click(t - 0.025f, 3000) * 0.3f + Sine(260, t) * Env(t, 0.001f, 0.04f) * 0.25f);
            // ---- 命中 / 击杀 ----
            Make("hit", 0.09f, (t, d) => (Sine(1200, t) * 0.25f + Noise() * 0.15f) * Env(t, 0.001f, 0.04f) + Sine(320, t) * Env(t, 0.001f, 0.05f) * 0.25f);
            Make("headshot", 0.28f, (t, d) => (Sine(2100, t) * 0.3f + Sine(3150, t) * 0.15f) * Env(t, 0.001f, 0.2f) + Noise() * Env(t, 0.001f, 0.02f) * 0.3f + Sine(420, t) * Env(t, 0.001f, 0.06f) * 0.3f);
            Make("kill", 0.35f, (t, d) => (Sine(880, t) * (t < 0.06f ? 1 : 0) + Sine(1320, t) * (t >= 0.06f ? 1 : 0)) * Env(t, 0.002f, 0.25f) * 0.28f + Noise() * Env(t, 0.001f, 0.03f) * 0.25f + Sine(140 - 60 * t, t) * Env(t, 0.001f, 0.12f) * 0.4f);
            Make("enemyDie", 0.45f, (t, d) => Noise() * Env(t, 0.003f, 0.25f) * 0.45f + Sine(160 - 120 * t, t) * Env(t, 0.002f, 0.2f) * 0.5f, 900);
            Make("hurt", 0.3f, (t, d) => Body(t, 90, 40, 0.08f) * 0.8f + Noise() * Env(t, 0.002f, 0.08f) * 0.35f + Saw(160 - 300 * t, t) * Env(t, 0.003f, 0.12f) * 0.12f, 1200);
            Make("boom", 1.6f, (t, d) => Noise() * Env(t, 0.003f, 0.8f) * 0.9f + Body(t, 70, 25, 0.35f) * 1.0f + Tail(t, 0.6f) * 0.4f, 700, 0.4f, 0.5f);
            // ---- 换弹 / 机械 ----
            Make("reload", 0.08f, (t, d) => Click(t, 2600) * 0.3f);
            Make("magOut", 0.18f, (t, d) => Click(t, 1800) * 0.4f + Click(t - 0.05f, 900) * 0.25f + Noise() * Env(t - 0.04f, 0.01f, 0.08f) * 0.1f, 4000);
            Make("magIn", 0.2f, (t, d) => Click(t, 1500) * 0.5f + Click(t - 0.03f, 3200) * 0.35f + Sine(220, t) * Env(t, 0.001f, 0.05f) * 0.25f);
            Make("bolt", 0.3f, (t, d) => Click(t, 2200) * 0.35f + Noise() * Env(t - 0.02f, 0.02f, 0.06f) * 0.15f + Click(t - 0.14f, 1700) * 0.45f, 5000);
            Make("pump", 0.4f, (t, d) => Noise() * Env(t, 0.01f, 0.06f) * 0.2f + Click(t - 0.06f, 1400) * 0.45f + Noise() * Env(t - 0.16f, 0.01f, 0.06f) * 0.2f + Click(t - 0.22f, 1100) * 0.55f, 4500);
            Make("shellIn", 0.12f, (t, d) => Click(t, 1600) * 0.35f + Sine(500, t) * Env(t, 0.001f, 0.03f) * 0.15f);
            Make("shell", 0.25f, (t, d) => (Sine(4200, t) * 0.25f + Sine(6300, t) * 0.15f) * Env(t, 0.001f, 0.06f) + (Sine(4400, t) * 0.15f) * Env(t - 0.09f, 0.001f, 0.04f));
            Make("reloadDone", 0.08f, (t, d) => Click(t, 2000) * 0.3f);
            Make("empty", 0.06f, (t, d) => Click(t, 3000) * 0.3f);
            // ---- 移动 / 技能 ----
            Make("dash", 0.35f, (t, d) => Noise() * Env(t, 0.02f, 0.2f) * 0.4f * (0.5f + 0.5f * Mathf.Sin(t * 30)), 3500);
            Make("jump", 0.12f, (t, d) => Noise() * Env(t, 0.005f, 0.05f) * 0.15f + Sine(180 + 300 * t, t) * Env(t, 0.003f, 0.06f) * 0.15f, 2500);
            Make("skill", 0.6f, (t, d) => (Saw(300 + 1500 * t, t) * 0.12f + Sine(600 + 3000 * t, t) * 0.1f) * Env(t, 0.005f, 0.4f) + Body(t, 80, 40, 0.15f) * 0.4f, 0, 0.2f, 0.3f);
            Make("zap", 0.18f, (t, d) => (Noise() * 0.3f + Saw(1800 - 9000 * t, t) * 0.1f) * Env(t, 0.002f, 0.1f), 6000);
            Make("pickup", 0.3f, (t, d) => (Sine(t < 0.07f ? 660 : 990, t) + Sine(t < 0.07f ? 1320 : 1980, t) * 0.3f) * Env(t, 0.003f, 0.22f) * 0.22f);
            Make("enemyShot", 0.2f, (t, d) => Tri(700 - 2500 * t, t) * Env(t, 0.003f, 0.12f) * 0.1f + Noise() * Env(t, 0.002f, 0.04f) * 0.08f);
            Make("upgrade", 0.7f, (t, d) => (Tri(t < 0.08f ? 523 : t < 0.16f ? 659 : t < 0.24f ? 784 : 1046, t) * 0.15f + Sine(t < 0.24f ? 1046 : 2093, t) * 0.05f) * Env(t, 0.003f, 0.5f), 0, 0.2f, 0.3f);
            Make("downed", 0.8f, (t, d) => Saw(400 - 500 * t, t) * Env(t, 0.003f, 0.55f) * 0.25f + Body(t, 60, 30, 0.2f) * 0.4f, 2000);
            Make("revive", 0.5f, (t, d) => Sine(t < 0.08f ? 440 : t < 0.16f ? 660 : 880, t) * Env(t, 0.003f, 0.35f) * 0.22f, 0, 0.15f, 0.3f);
            Make("banner", 0.9f, (t, d) => (Saw(110 + 110 * t, t) * 0.1f + Saw(165 + 165 * t, t) * 0.07f) * Env(t, 0.01f, 0.6f) + Body(t, 55, 30, 0.3f) * 0.5f, 2500, 0.3f, 0.4f);
            Make("roar", 1.0f, (t, d) => Saw(80 - 40 * t + Mathf.Sin(t * 40) * 6, t) * Env(t, 0.02f, 0.7f) * 0.35f + Noise() * Env(t, 0.01f, 0.5f) * 0.3f, 600);
            Make("tele", 0.4f, (t, d) => Tri(200 + 1300 * t, t) * Env(t, 0.003f, 0.28f) * 0.15f);
            Make("win", 1.4f, (t, d) => Tri(new[] { 523f, 659f, 784f, 1046f, 1318f }[Mathf.Min(4, (int)(t / 0.12f))], t) * Env(t, 0.003f, 1.0f) * 0.2f, 0, 0.3f, 0.35f);
            Make("lose", 1.4f, (t, d) => Saw(new[] { 400f, 330f, 260f, 200f }[Mathf.Min(3, (int)(t / 0.18f))], t) * Env(t, 0.003f, 1.0f) * 0.15f, 2500, 0.3f, 0.35f);
            // ---- 第三轮：更多层次 ----
            // 脚步（3 个变体，金属地板）/ 落地
            for (int v = 0; v < 3; v++) { float f0 = 90 + v * 18; float hf = 2200 + v * 500; Make("step" + v, 0.16f, (t, d) => Body(t, f0, 50, 0.04f) * 0.5f + Noise() * Env(t, 0.001f, 0.025f) * 0.35f + Sine(hf, t) * Env(t, 0.001f, 0.02f) * 0.06f, 3000); }
            Make("land", 0.3f, (t, d) => Body(t, 80, 35, 0.1f) * 0.8f + Noise() * Env(t, 0.002f, 0.06f) * 0.4f + Click(t - 0.01f, 1600) * 0.25f, 2500);
            // 换弹开始：衣料摩擦 + 握把碰撞
            Make("reloadStart", 0.3f, (t, d) => Noise() * Env(t, 0.03f, 0.12f) * 0.18f * (0.6f + 0.4f * Mathf.Sin(t * 60)) + Click(t - 0.12f, 1200) * 0.3f, 3500);
            // 击杀确认：低频重击 + 上扬双音；爆头击杀再加一层清脆“叮”
            Make("killConfirm", 0.45f, (t, d) => Body(t, 160, 45, 0.12f) * 0.6f + (Sine(t < 0.05f ? 740 : 1110, t) + Sine(t < 0.05f ? 1480 : 2220, t) * 0.3f) * Env(t, 0.002f, 0.22f) * 0.22f + Noise() * Env(t, 0.001f, 0.015f) * 0.3f, 0, 0.12f, 0.4f);
            Make("headKill", 0.6f, (t, d) => (Sine(2637, t) * 0.25f + Sine(3951, t) * 0.12f + Sine(5274, t) * 0.06f) * Env(t, 0.001f, 0.4f) + Body(t, 200, 60, 0.08f) * 0.4f, 0, 0.25f, 0.5f);
            Make("headTick", 0.15f, (t, d) => (Sine(3200, t) * 0.3f + Sine(4800, t) * 0.12f) * Env(t, 0.001f, 0.08f));
            // 碎裂：湿冷的碎块噼啪
            Make("gib", 0.5f, (t, d) => Noise() * (Env(t, 0.002f, 0.06f) + Env(t - 0.07f, 0.002f, 0.05f) * 0.6f + Env(t - 0.16f, 0.002f, 0.08f) * 0.4f) * 0.45f + Body(t, 120, 40, 0.1f) * 0.4f, 1800);
            // 首领咆哮：多层锯齿 + 次声 + 颤音
            Make("bossRoar", 1.8f, (t, d) => (Saw(62 + Mathf.Sin(t * 33) * 5 - 15 * t, t) * 0.3f + Saw(93 + Mathf.Sin(t * 27) * 7 - 20 * t, t) * 0.22f + Saw(124 + Mathf.Sin(t * 45) * 9, t) * 0.12f) * Env(t, 0.12f, 1.2f) + Sine(38, t) * Env(t, 0.1f, 1.3f) * 0.5f + Noise() * Env(t, 0.05f, 0.9f) * 0.25f, 900, 0.35f, 0.4f);
            Make("bossCharge", 1.0f, (t, d) => (Saw(70 + 260 * t, t) * 0.15f + Sine(140 + 520 * t, t) * 0.12f) * Mathf.Clamp01(t * 2) * Env(t, 0.6f, 0.6f) + Noise() * 0.06f * t, 1600);
            Make("bossDie", 2.6f, (t, d) => Noise() * Env(t, 0.003f, 1.4f) * 0.8f + Body(t, 60, 20, 0.6f) * 1.0f + Saw(90 - 50 * t, t) * Env(t, 0.05f, 1.0f) * 0.2f + Tail(t, 1.2f) * 0.3f, 650, 0.45f, 0.4f);
            // 环境音（可无缝循环）：0 霓虹城市嗡鸣；1 熔炉轰鸣 + 噼啪；2 虚空低吟
            MakeLoop("amb0", 8f, (t) => Sine(60, t) * 0.12f + Sine(120, t) * 0.05f + Sine(180.5f, t) * 0.02f + Noise() * 0.05f + Sine(0.25f, t) * Sine(440, t) * 0.012f, 900);
            MakeLoop("amb1", 8f, (t) => Sine(45, t) * 0.14f * (0.8f + 0.2f * Sine(0.5f, t)) + Noise() * 0.12f + (rnd.NextDouble() < 0.0004 ? 0.8f : 0) * Noise(), 700);
            MakeLoop("amb2", 8f, (t) => (Sine(110, t) * 0.05f + Sine(165.25f, t) * 0.04f + Sine(220.5f, t) * 0.025f) * (0.6f + 0.4f * Sine(0.125f, t)) + Sine(55, t) * 0.08f + Noise() * 0.025f, 1400);            // 换弹 / 检视 / 近战
            Make("whoosh", 0.3f, (t, d) => Noise() * Env(t, 0.08f, 0.12f) * 0.35f, 2200);
            Make("whooshFast", 0.18f, (t, d) => Noise() * Env(t, 0.03f, 0.08f) * 0.4f, 3800);
            Make("breakOpen", 0.3f, (t, d) => Click(t, 900) * 0.6f + Click(t - 0.05f, 1400) * 0.4f + Body(t, 160, 90, 0.05f) * 0.35f + Sine(320, t) * Env(t - 0.06f, 0.001f, 0.08f) * 0.12f);
            Make("breakShut", 0.25f, (t, d) => Click(t, 1200) * 0.7f + Body(t, 220, 110, 0.04f) * 0.5f + Click(t - 0.02f, 2600) * 0.3f, 0, 0.1f, 0.2f);
            Make("slideRel", 0.2f, (t, d) => Click(t, 2600) * 0.55f + Click(t - 0.035f, 1800) * 0.45f + Sine(900, t) * Env(t, 0.001f, 0.03f) * 0.12f);
            Make("magFlip", 0.15f, (t, d) => Click(t, 3000) * 0.25f + Sine(1800 + 2000 * t, t) * Env(t, 0.002f, 0.04f) * 0.08f);
            Make("knifeDraw", 0.35f, (t, d) => (Sine(3200, t) * 0.12f + Sine(4700, t) * 0.08f + Noise() * 0.12f) * Env(t, 0.03f, 0.2f), 7000);
            Make("knifeSwing", 0.22f, (t, d) => Noise() * Env(t, 0.04f, 0.09f) * 0.45f, 3000 + 0);
            Make("knifeHeavy", 0.35f, (t, d) => Noise() * Env(t, 0.08f, 0.14f) * 0.5f + Body(t, 90, 60, 0.08f) * 0.15f, 1800);
            Make("knifeHit", 0.3f, (t, d) => Body(t, 180, 70, 0.06f) * 0.7f + Noise() * Env(t, 0.001f, 0.04f) * 0.4f + Sine(2600, t) * Env(t, 0.001f, 0.05f) * 0.15f, 0, 0.1f, 0.25f);
            Make("knifeHitHeavy", 0.4f, (t, d) => Body(t, 120, 45, 0.1f) * 0.9f + Noise() * Env(t, 0.001f, 0.06f) * 0.5f + Sine(1900, t) * Env(t, 0.001f, 0.08f) * 0.15f, 0, 0.15f, 0.3f);
            Make("saberOn", 0.6f, (t, d) => (Saw(90 + 140 * Mathf.Min(1, t * 4), t) * 0.2f + Sine(180, t) * 0.15f) * Env(t, 0.05f, 0.35f) + Noise() * Env(t, 0.01f, 0.08f) * 0.2f, 2500, 0.15f, 0.3f);
            Make("saberSwing", 0.35f, (t, d) => (Saw(110 + 80 * Mathf.Sin(t * 9), t) * 0.25f + Sine(220, t) * 0.12f) * Env(t, 0.05f, 0.18f), 2200, 0.1f, 0.3f);
            Make("metalRing", 0.6f, (t, d) => (Sine(2100, t) * 0.12f + Sine(3170, t) * 0.08f + Sine(5230, t) * 0.04f) * Env(t, 0.001f, 0.4f));
            Make("flick", 0.12f, (t, d) => Click(t, 3400) * 0.4f + Click(t - 0.04f, 2400) * 0.35f);
            Make("coin", 0.4f, (t, d) => (Sine(1800, t) * 0.2f + Sine(2700, t) * 0.15f) * Env(t, 0.002f, 0.12f) + (Sine(2400, t) * 0.2f + Sine(3600, t) * 0.1f) * Env(t - 0.08f, 0.002f, 0.2f));
            Make("buy", 0.6f, (t, d) => (Sine(660, t) + Sine(990, t) * 0.5f) * Env(t, 0.005f, 0.12f) * 0.2f + (Sine(880, t) + Sine(1320, t) * 0.5f) * Env(t - 0.1f, 0.005f, 0.3f) * 0.22f);
            Make("uiClick", 0.06f, (t, d) => Click(t, 2600) * 0.3f);            Make("heartbeat", 0.5f, (t, d) => Sine(55, t) * (Env(t, 0.005f, 0.06f) + Env(t - 0.18f, 0.005f, 0.07f) * 0.8f) * 0.8f);
        }

        // ---- 合成积木 ----
        static float Env(float t, float a, float dec) { if (t < 0) return 0; if (t < a) return t / a; return Mathf.Exp(-(t - a) / (dec * 0.3f)); }
        static float Noise() { return (float)(rnd.NextDouble() * 2 - 1); }
        static float Sine(float f, float t) { return Mathf.Sin(2 * Mathf.PI * f * t); }
        static float Saw(float f, float t) { float p = f * t; return 2 * (p - Mathf.Floor(p + 0.5f)); }
        static float Tri(float f, float t) { return 2 * Mathf.Abs(Saw(f, t)) - 1; }
        // 瞬态：非常短的高频噪声爆裂
        static float Crack(float t, float len) { return Noise() * Env(t, 0.0005f, len); }
        // 主体：频率快速下滑的正弦“砰”
        static float Body(float t, float f0, float f1, float len)
        {
            float f = f1 + (f0 - f1) * Mathf.Exp(-t / (len * 0.4f));
            return Mathf.Sin(2 * Mathf.PI * f * t) * Env(t, 0.001f, len) * (1 + 0.3f * Noise() * Env(t, 0, 0.02f));
        }
        // 尾音：较长的噪声衰减（之后再过低通+混响）
        static float Tail(float t, float len) { return Noise() * Env(t, 0.004f, len); }
        // 高通的爆裂（相邻噪声相减 → 更亮更尖）
        static float hcPrev;
        static float HiCrack(float t, float len) { float n = Noise(); float v = (n - hcPrev) * 0.6f; hcPrev = n; return v * Env(t, 0.0003f, len); }
        // 超音速 N 波：极短的正负方波
        static float NWave(float t, float w) { if (t < 0 || t > w * 2) return 0; return t < w ? 1 : -1; }
        static float Click(float t, float f) { if (t < 0) return 0; return (Sine(f, t) * 0.6f + Noise() * 0.4f) * Env(t, 0.0003f, 0.012f); }

        // lowpass > 0：一阶低通；reverb > 0：几条梳状延迟的简易混响
        static void Make(string name, float dur, System.Func<float, float, float> fn, float lowpass = 0, float reverb = 0, float tailLP = 0)
        {
            int n = (int)(SR * dur);
            var data = new float[n];
            float a = lowpass > 0 ? Mathf.Clamp01(2 * Mathf.PI * lowpass / SR) : 1, prev = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float v = fn(t, dur);
                prev += a * (v - prev);
                data[i] = prev;
            }
            if (reverb > 0)
            {
                int[] dl = { 1116, 1356, 1557, 1813, 2111 };
                var wet = new float[n];
                foreach (int dd in dl)
                {
                    int dly = (int)(dd * 1.6f);
                    var buf = new float[n];
                    float fb = 0.55f, lp = 0, la = tailLP > 0 ? tailLP : 0.35f;
                    for (int i = 0; i < n; i++)
                    {
                        float x = data[i] + (i >= dly ? buf[i - dly] * fb : 0);
                        lp += la * (x - lp);
                        buf[i] = lp;
                        wet[i] += lp;
                    }
                }
                for (int i = 0; i < n; i++) data[i] = data[i] + wet[i] * reverb / dl.Length;
            }
            // 末尾淡出，归一化防止爆音
            float peak = 0.0001f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float g = peak > 0.95f ? 0.95f / peak : 1;
            int fade = Mathf.Min(n / 4, SR / 50);
            for (int i = 0; i < n; i++)
            {
                float f = i > n - fade ? (n - i) / (float)fade : 1;
                data[i] = Mathf.Clamp(data[i] * g * f, -1, 1);
            }
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            clips[name] = clip;
        }

        // 无缝循环：多生成一段，尾部与开头交叉淡化
        static void MakeLoop(string name, float dur, System.Func<float, float> fn, float lowpass)
        {
            int n = (int)(SR * dur), x = SR / 2;
            var raw = new float[n + x];
            float a = Mathf.Clamp01(2 * Mathf.PI * lowpass / SR), prev = 0;
            for (int i = 0; i < n + x; i++) { prev += a * (fn(i / (float)SR) - prev); raw[i] = prev; }
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < x; i++) { float k = i / (float)x; data[i] = raw[i] * k + raw[n + i] * (1 - k); }
            float peak = 0.0001f; foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.6f;
            var clip = AudioClip.Create(name, n, 1, SR, false); clip.SetData(data, 0); clips[name] = clip;
        }

        static AudioSource amb; static float ambTarget, ambVol;
        // 切换环境音（null 关掉），在 Tick 里淡入淡出
        public static void Ambient(string name, float vol = 0.35f)
        {
            if (pool.Count == 0) return;
            if (amb == null) { amb = pool[0].gameObject.AddComponent<AudioSource>(); amb.loop = true; amb.playOnAwake = false; amb.spatialBlend = 0; }
            AudioClip c = null;
            if (name != null) clips.TryGetValue(name, out c);
            if (c != null && amb.clip != c) { amb.clip = c; amb.volume = 0; ambVol = 0; amb.Play(); }
            ambTarget = c != null ? vol : 0;
        }
        public static void Tick(float dt)
        {
            if (amb == null) return;
            ambVol = Mathf.MoveTowards(ambVol, ambTarget, dt * 0.4f);
            amb.volume = ambVol * volume;
            if (ambVol <= 0 && ambTarget <= 0 && amb.isPlaying) amb.Stop();
        }
        // 当前枪的后缀（rifle / smg / shotgun / sniper / deagle）：magOut / magIn / empty 有该枪专属版本时自动替换
        public static string gunCtx = "rifle";
        static readonly string[] gunNames = { "rifle", "smg", "shotgun", "sniper", "deagle" };
        public static void Play(string name, float vol = 1)
        {
            AudioClip c;
            if (pool.Count == 0) return;
            bool gun = System.Array.IndexOf(gunNames, name) >= 0 || (name.Length <= 4 && name.StartsWith("pw"));
            if (name == "step") name = "step" + Random.Range(0, 3);
            if (gun) name = name + "_" + Random.Range(0, 3);
            else if (gunCtx != null && clips.ContainsKey(name + "_" + gunCtx)) name = name + "_" + gunCtx;
            if (!clips.TryGetValue(name, out c)) return;
            var s = pool[next]; next = (next + 1) % pool.Count;
            if (s == null) return;
            s.pitch = noPitch.Contains(name) ? 1 : gun ? Random.Range(0.96f, 1.04f) : Random.Range(0.93f, 1.07f);
            s.panStereo = nextPan; nextPan = 0;
            s.PlayOneShot(c, Mathf.Clamp01(vol * (gun ? Random.Range(0.9f, 1f) : 1)) * volume);
        }

        // 把枪声导出成 wav（测试 / 给人试听用）
        public static void DumpGuns(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            foreach (var g in gunNames) foreach (var pre in new[] { "", "empty_" })
            {
                string n = pre == "" ? g + "_0" : pre + g; AudioClip c; if (!clips.TryGetValue(n, out c)) continue;
                var data = new float[c.samples]; c.GetData(data, 0);
                using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(dir, n + ".wav"))))
                {
                    int bytes = data.Length * 2;
                    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                    w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
                    w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                    foreach (var s in data) w.Write((short)Mathf.Clamp(s * 32767, -32768, 32767));
                }
            }
        }

        public static string GunSound(GunKind k)
        {
            switch (k) { case GunKind.Shotgun: return "shotgun"; case GunKind.Sniper: return "sniper"; case GunKind.Smg: return "smg"; case GunKind.Deagle: return "deagle"; default: return "rifle"; }
        }
    }
}
