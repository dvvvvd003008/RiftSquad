// 裂隙小队 · PVP 音效：11 把枪各自的枪声配方（每把 3 个变体）、投掷物 / 技能 / 回合提示音。
using UnityEngine;

namespace RiftSquad
{
    public static partial class Sfx
    {
        static float nextPan;
        public static string PvpGun(int wid) { return "pw" + wid; }
        // 带左右声道的播放（pan ∈ [-1, 1]）
        public static void PlayPan(string name, float vol, float pan) { nextPan = Mathf.Clamp(pan, -1, 1); Play(name, vol); nextPan = 0; }

        static void InitPvp()
        {
            for (int v = 0; v < 3; v++)
            {
                float j = 1 + (v - 1) * 0.04f;
                // P9 信标：轻脆的小口径「啪」+ 套筒复进
                Make("pw0_" + v, 0.45f, (t, d) => HiCrack(t, 0.004f) * 0.7f + Body(t, 210 * j, 90, 0.04f) * 0.6f + Click(t - 0.03f, 2600) * 0.25f + Tail(t, 0.12f) * 0.2f, 10000, 0.2f, 0.4f);
                // R50 雷鸣：低沉的重击 + 金属嗡鸣
                Make("pw1_" + v, 1.1f, (t, d) => Crack(t, 0.012f) * 0.8f + Body(t, 105 * j, 40, 0.13f) * 1.1f + (Sine(1900 * j, t) * 0.1f + Sine(2870, t) * 0.05f) * Env(t, 0.001f, 0.14f)
                    + Click(t - 0.035f, 1400) * 0.3f + Tail(t, 0.35f) * 0.3f, 0, 0.35f, 0.35f);
                // M6 荒原：击锤「咔」→ 爆响 → 长长的金属余音（西部回声）
                Make("pw2_" + v, 1.6f, (t, d) => Click(t, 1200) * 0.25f + Crack(t - 0.006f, 0.015f) * 0.85f + Body(t - 0.006f, 95 * j, 35, 0.16f) * 1.1f
                    + Sine(2800 * j, t) * Env(t, 0.001f, 0.3f) * 0.05f + Tail(t - 0.32f, 0.2f) * 0.12f + Tail(t, 0.5f) * 0.3f, 0, 0.42f, 0.3f);
                // K9 蜂刺：高、短、嗡（像蜂鸣）
                Make("pw3_" + v, 0.28f, (t, d) => HiCrack(t, 0.003f) * 0.8f + Body(t, 340 * j, 170, 0.018f) * 0.3f + Saw(620 * j, t) * Env(t, 0.0005f, 0.01f) * 0.18f
                    + Click(t - 0.02f, 3800) * 0.18f + Tail(t, 0.045f) * 0.13f, 12000, 0.08f, 0.45f);
                // S12 破门者：非常低沉的轰 + 长尾
                Make("pw4_" + v, 1.4f, (t, d) => Crack(t, 0.03f) * 0.6f + Body(t, 70 * j, 26, 0.3f) * 1.2f + Body(t, 140, 55, 0.07f) * 0.4f + Tail(t, 0.7f) * 0.4f, 2400, 0.45f, 0.16f);
                // AK-7 动能：粗粝、低一点的「咚」+ 枪机重击
                Make("pw5_" + v, 0.6f, (t, d) => HiCrack(t, 0.006f) * 0.6f + Body(t, 150 * j, 62, 0.07f) * 0.9f + Saw(240 * j, t) * Env(t, 0.0005f, 0.03f) * 0.12f
                    + Click(t - 0.05f, 1500) * 0.25f + Tail(t, 0.18f) * 0.25f, 8000, 0.25f, 0.3f);
                // R4 游侠：更紧、更脆、更高
                Make("pw6_" + v, 0.5f, (t, d) => HiCrack(t, 0.005f) * 0.65f + Body(t, 190 * j, 85, 0.05f) * 0.7f + Sine(960 * j, t) * Env(t, 0.0005f, 0.015f) * 0.2f
                    + Click(t - 0.04f, 2300) * 0.2f + Tail(t, 0.13f) * 0.2f, 10000, 0.2f, 0.35f);
                // F3 死神：利落的金属感
                Make("pw7_" + v, 0.5f, (t, d) => HiCrack(t, 0.004f) * 0.7f + Body(t, 175 * j, 78, 0.05f) * 0.75f + Sine(1300 * j, t) * Env(t, 0.0005f, 0.02f) * 0.15f
                    + Tail(t, 0.14f) * 0.22f, 9500, 0.22f, 0.35f);
                // SR-2 飞鸟：清脆的超音速「啪」+ 回声
                Make("pw8_" + v, 1.5f, (t, d) => NWave(t, 0.0009f) * 0.7f + HiCrack(t, 0.004f) * 0.6f + Body(t, 160 * j, 55, 0.09f) * 0.7f
                    + (Tail(t - 0.25f, 0.15f) + Body(t - 0.25f, 110, 50, 0.08f) * 0.5f) * 0.22f + Tail(t, 0.45f) * 0.2f, 0, 0.3f, 0.3f);
                // HX-50 天星重炮：巨大的炮响，两次远处回声，长混响
                Make("pw9_" + v, 2.2f, (t, d) => NWave(t, 0.0014f) * 0.9f + Crack(t, 0.01f) * 0.7f + Body(t, 95 * j, 30, 0.2f) * 1.2f
                    + (Tail(t - 0.24f, 0.2f) + Body(t - 0.24f, 80, 35, 0.12f) * 0.6f) * 0.3f + (Tail(t - 0.55f, 0.3f) + Body(t - 0.55f, 60, 30, 0.14f) * 0.5f) * 0.16f
                    + Tail(t, 0.8f) * 0.3f, 0, 0.45f, 0.28f);
                // M240 熔炉：厚重的「突」+ 链条供弹的金属声
                Make("pw10_" + v, 0.6f, (t, d) => HiCrack(t, 0.006f) * 0.6f + Body(t, 130 * j, 55, 0.08f) * 1.0f + Saw(180 * j, t) * Env(t, 0.0005f, 0.03f) * 0.15f
                    + Click(t - 0.06f, 1200) * 0.25f + Click(t - 0.075f, 2600) * 0.12f + Tail(t, 0.2f) * 0.3f, 7000, 0.3f, 0.3f);
            }
            // 投掷物 / 技能
            Make("nadeBounce", 0.15f, (t, d) => Click(t, 900) * 0.5f + Body(t, 420, 260, 0.02f) * 0.3f + Click(t - 0.04f, 1300) * 0.18f, 6000);
            Make("flashBang", 1.4f, (t, d) => Noise() * Env(t, 0.001f, 0.22f) * 1.0f + Body(t, 190, 60, 0.1f) * 0.8f + Sine(3500, t) * Env(t, 0.002f, 1.2f) * 0.08f, 0, 0.4f, 0.4f);
            Make("ring", 3.0f, (t, d) => Sine(4100, t) * Env(t, 0.05f, 2.4f) * 0.16f + Sine(4150, t) * Env(t, 0.05f, 2.4f) * 0.08f);
            Make("smokePop", 1.6f, (t, d) => Noise() * Env(t, 0.01f, 0.9f) * 0.5f + Body(t, 120, 60, 0.05f) * 0.5f, 1600, 0.2f);
            Make("fireIgnite", 1.3f, (t, d) => Noise() * Env(t, 0.005f, 0.6f) * 0.75f + Body(t, 90, 40, 0.2f) * 0.6f + Click(t, 2500) * 0.3f, 1900, 0.25f);
            Make("extinguish", 0.8f, (t, d) => Noise() * Env(t, 0.01f, 0.45f) * 0.55f, 5000, 0.1f);
            Make("wallUp", 1.0f, (t, d) => Saw(110 + t * 400, t) * Env(t, 0.02f, 0.4f) * 0.28f + Sine(880, t) * Env(t, 0.01f, 0.5f) * 0.2f + Body(t, 80, 50, 0.15f) * 0.5f, 5000, 0.3f);
            Make("mineArm", 0.3f, (t, d) => Sine(1500, t) * Env(t, 0.001f, 0.05f) * 0.3f + Sine(2200, t - 0.1f) * Env(t - 0.1f, 0.001f, 0.06f) * 0.3f);
            Make("dartPing", 0.8f, (t, d) => Sine(1800, t) * Env(t, 0.002f, 0.4f) * 0.3f + Sine(2700, t) * Env(t, 0.002f, 0.3f) * 0.15f + Sine(1800, t - 0.3f) * Env(t - 0.3f, 0.002f, 0.3f) * 0.15f, 0, 0.3f);
            // 回合
            Make("roundStart", 1.2f, (t, d) => (Saw(220, t) * 0.5f + Saw(221.5f, t) * 0.5f) * Env(t, 0.01f, 0.3f) * 0.25f + (Saw(330, t - 0.22f) + Saw(331.5f, t - 0.22f)) * 0.5f * Env(t - 0.22f, 0.01f, 0.6f) * 0.25f, 3000, 0.3f);
            Make("roundWin", 1.6f, (t, d) => (Tri(523, t) + Tri(659, t - 0.12f) * (t > 0.12f ? 1 : 0) + Tri(784, t - 0.24f) * (t > 0.24f ? 1 : 0)) * Env(t, 0.01f, 1.0f) * 0.18f, 6000, 0.35f);
            Make("roundLose", 1.6f, (t, d) => (Tri(392, t) + Tri(311, t - 0.18f) * (t > 0.18f ? 1 : 0) + Tri(262, t - 0.36f) * (t > 0.36f ? 1 : 0)) * Env(t, 0.01f, 1.0f) * 0.18f, 4000, 0.35f);
            Make("tick", 0.06f, (t, d) => Click(t, 3000) * 0.35f);
        }
    }
}
