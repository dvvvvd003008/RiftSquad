// 裂隙小队 · PVP 数据：武器、角色投掷物 / 签名技能、经济规则、伤害公式、地图。
// 伤害 / 经济的数字参考了竞技射击游戏的通行做法（护甲穿透、距离衰减、连败补偿），名字和模型全部原创。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public enum PvpMode : byte { None, Team, Duel, FFA }
    public enum WStyle { Starter, Deagle, Revolver, Smg, Pump, AK, M4, Burst, Scout, Awp, Lmg }
    public enum UtilKind { None, Frag, Flash, Smoke, Molotov, Dash, Wall, Dart, Mine, Tempo }

    public class WeaponDef
    {
        public int id; public string name, cls, blurb; public int price, kill; public bool pistol;
        public WStyle style; public GunKind kind;
        // 伤害按距离分段（参考 Valorant 的分段表）：rng = 每段的终点（米），H/B/Lg = 头 / 身 / 腿
        public float[] rng = { 999 }, H, B, Lg;
        public float dmg;                                            // 第一段身体伤害（给通用代码 / 显示用）
        public float rate, reload; public int mag, pellets = 1, burst; public float burstGap = 0.07f; public bool auto;
        public int optic;                                            // 0 无（PVP 不能开镜，靠准星）/ 1 红点 1× / 2 中倍镜 / 3 狙击镜
        public float zoom = 1, speed = 1, adsRate = 0.9f, adsSpread = 0.6f;
        public float spread, moveSpread, airSpread, sprayGrow, sprayMax;   // 精准度（弧度）：首发 / 跑动 / 空中 / 连射扩散
        public float kickUp, kickYaw; public int climb = 8;          // 后坐：固定弹道
        public float range = 200;
        public GunDef gun;                                           // 给客户端通用射击代码用
        public int Bracket(float dist) { int i = 0; while (i < rng.Length - 1 && dist > rng[i]) i++; return i; }
        public float Dmg(int zone, float dist) { int i = Bracket(dist); return zone == 0 ? H[i] : zone == 2 ? Lg[i] : B[i]; }
    }
    public class PvpKit { public UtilKind q, e; public int qPrice, qMax; public string qName, qDesc, eName, eDesc; public float eCd = 40; }

    public static partial class GameData
    {
        public static readonly string[] PvpModeNames = { "", "团队竞技 5v5", "单挑 1v1", "死斗（各自为战）" };
        public static readonly string[] TeamNames = { "观战", "赤焰", "苍蓝" };
        public static readonly Color[] TeamColors = { Hex(0x8890a4), Hex(0xff5a3d), Hex(0x3da8ff) };
        public static readonly string[] PvpMapNames = { "货运码头", "沙漠中转站", "采石场" };
        public static readonly string[] PvpMapDesc = { "三条通道的城市街区，中路高台控场", "工业厂区，中央天桥 + 两侧长廊", "小型对称竞技场，适合单挑和死斗" };

        // ---------------- 经济（数字参考竞技射击的常见规则） ----------------
        public const int StartMoney = 800, MaxMoney = 16000, WinReward = 3250, LossBase = 1400, LossStep = 500, LossMax = 3400, KnifeKill = 1500, UtilKill = 300;
        // 护甲（参考 Valorant）：轻甲 25 / 重甲 50，每次受击吸收 66% 伤害直到护甲耗尽
        public const int KevlarPrice = 400, HelmetPrice = 1000, HelmetUpgrade = 600, LightArmor = 25, HeavyArmor = 50;
        public const float ArmorAbsorb = 0.66f;
        public const float BuyTime = 15, RoundTime = 100, RoundEndTime = 5, DuelBuyTime = 10, DuelRoundTime = 60;
        public const float FfaTime = 480, FfaRespawn = 2.5f, SpawnProtect = 2.0f;
        public const float PvpBaseSpeed = 6.6f;

        public static readonly WeaponDef[] Weapons = BuildWeapons();
        static float[] F(params float[] v) { return v; }
        const float DEG = 0.01745f;
        static WeaponDef[] BuildWeapons()
        {
            // 首发精度（spread）直接用 Valorant 客户端数据的 FSA（度）换成弧度；跑动 / 空中扩散按同类游戏的手感调
            var L = new List<WeaponDef>
            {
                new WeaponDef { id = 0, name = "P9「信标」", cls = "手枪", blurb = "每回合自带的手枪。近距离爆头 78，身体 26。", price = 200, kill = 300, pistol = true, style = WStyle.Starter, kind = GunKind.Deagle,
                    rng = F(30, 999), H = F(78, 66), B = F(26, 22), Lg = F(22, 19), rate = 6.75f, mag = 12, reload = 1.75f, spread = 0.4f * DEG, moveSpread = 1.6f * DEG, airSpread = 4 * DEG, sprayGrow = 0.35f * DEG, sprayMax = 2f * DEG, kickUp = 0.012f, kickYaw = 0.004f, climb = 3, speed = 1.0f, range = 120 },
                new WeaponDef { id = 1, name = "R50「雷鸣」", cls = "手枪", blurb = "重型手枪。爆头 160，一枪带走（含重甲）；身体 55。跑动射击会飘。", price = 700, kill = 300, pistol = true, style = WStyle.Deagle, kind = GunKind.Deagle,
                    rng = F(30, 999), H = F(160, 145), B = F(55, 50), Lg = F(47, 42), rate = 4f, mag = 6, reload = 2.25f, spread = 0.25f * DEG, moveSpread = 3.5f * DEG, airSpread = 6 * DEG, sprayGrow = 0.8f * DEG, sprayMax = 3f * DEG, kickUp = 0.04f, kickYaw = 0.01f, climb = 2, speed = 0.98f, range = 150 },
                new WeaponDef { id = 2, name = "M6「荒原」左轮", cls = "手枪", blurb = "单动左轮，近战之王：15 米内爆头 150、身体 75；远了掉得快。", price = 750, kill = 300, pistol = true, style = WStyle.Revolver, kind = GunKind.Deagle,
                    rng = F(15, 999), H = F(150, 110), B = F(75, 55), Lg = F(62, 45), rate = 1.9f, mag = 6, reload = 2.6f, spread = 0.3f * DEG, moveSpread = 3f * DEG, airSpread = 6 * DEG, sprayGrow = 1.2f * DEG, sprayMax = 3f * DEG, kickUp = 0.055f, kickYaw = 0.012f, climb = 1, speed = 0.98f, range = 120 },
                new WeaponDef { id = 3, name = "K9「蜂刺」", cls = "冲锋枪", blurb = "射速快、跑动也稳的冲锋枪。近距离身体 26 / 爆头 78。", price = 1250, kill = 600, style = WStyle.Smg, kind = GunKind.Smg, auto = true,
                    rng = F(15, 30, 999), H = F(78, 66, 60), B = F(26, 22, 20), Lg = F(22, 19, 17), rate = 13.33f, mag = 30, reload = 2.25f, spread = 0.4f * DEG, moveSpread = 0.9f * DEG, airSpread = 4 * DEG, sprayGrow = 0.12f * DEG, sprayMax = 2.2f * DEG, kickUp = 0.0055f, kickYaw = 0.004f, climb = 10, speed = 0.98f, range = 120 },
                new WeaponDef { id = 4, name = "S12「破门者」", cls = "霰弹枪", blurb = "泵动霰弹，12 颗弹丸：10 米内身体一枪；一发一发装填，可随时开火打断。", price = 1100, kill = 900, style = WStyle.Pump, kind = GunKind.Shotgun,
                    rng = F(10, 15, 999), H = F(34, 20, 14), B = F(17, 10, 7), Lg = F(14, 8, 6), rate = 1.1f, mag = 7, reload = 0.48f, pellets = 12, spread = 0.055f, moveSpread = 0.01f, airSpread = 0.03f, sprayGrow = 0, sprayMax = 0, kickUp = 0.05f, kickYaw = 0.01f, climb = 1, speed = 0.95f, range = 60 },
                new WeaponDef { id = 12, name = "V9「萤火」", cls = "冲锋枪", blurb = "带 1 倍红点镜的冲锋枪：射速极快，右键开镜更准。适合经济局。", price = 1050, kill = 600, style = WStyle.Smg, kind = GunKind.Smg, auto = true, optic = 1, zoom = 1.12f, adsRate = 0.95f, adsSpread = 0.55f,
                    rng = F(15, 999), H = F(68, 57), B = F(27, 23), Lg = F(23, 19), rate = 15f, mag = 25, reload = 2.2f, spread = 0.65f * DEG, moveSpread = 1.0f * DEG, airSpread = 4 * DEG, sprayGrow = 0.15f * DEG, sprayMax = 2.6f * DEG, kickUp = 0.006f, kickYaw = 0.005f, climb = 10, speed = 0.98f, range = 110 },
                new WeaponDef { id = 5, name = "AK-7「动能」", cls = "步枪", blurb = "任何距离爆头 160：一枪带走（含重甲）。身体 40，后坐力大，需要压枪。", price = 2700, kill = 300, style = WStyle.AK, kind = GunKind.Rifle, auto = true,
                    rng = F(999), H = F(160), B = F(40), Lg = F(34), rate = 9.75f, mag = 25, reload = 2.5f, spread = 0.25f * DEG, moveSpread = 4.5f * DEG, airSpread = 9 * DEG, sprayGrow = 0.16f * DEG, sprayMax = 1.9f * DEG, kickUp = 0.019f, kickYaw = 0.0085f, climb = 9, speed = 0.86f, range = 220 },
                new WeaponDef { id = 6, name = "R4「游侠」", cls = "步枪", blurb = "射速更快、后坐更柔和；20 米内爆头 156 一枪，远了 140（重甲两枪）。", price = 3100, kill = 300, style = WStyle.M4, kind = GunKind.Rifle, auto = true,
                    rng = F(20, 999), H = F(156, 140), B = F(39, 35), Lg = F(33, 30), rate = 11f, mag = 30, reload = 2.5f, spread = 0.2f * DEG, moveSpread = 4f * DEG, airSpread = 9 * DEG, sprayGrow = 0.13f * DEG, sprayMax = 1.6f * DEG, kickUp = 0.0145f, kickYaw = 0.006f, climb = 9, speed = 0.88f, range = 220 },
                new WeaponDef { id = 7, name = "F3「死神」", cls = "步枪", blurb = "三连发步枪：每次扣扳机打出精准的三发点射。爆头 116，身体 35。价格便宜。", price = 2250, kill = 300, style = WStyle.Burst, kind = GunKind.Rifle,
                    rng = F(999), H = F(116), B = F(35), Lg = F(30), rate = 2.9f, mag = 24, reload = 2.5f, burst = 3, burstGap = 0.065f, spread = 0.3f * DEG, moveSpread = 3.5f * DEG, airSpread = 8 * DEG, sprayGrow = 0.12f * DEG, sprayMax = 0.8f * DEG, kickUp = 0.011f, kickYaw = 0.004f, climb = 3, speed = 0.9f, range = 220 },
                new WeaponDef { id = 11, name = "AG-3「鹰眼」", cls = "步枪", blurb = "带 1.8 倍镜的无托步枪。爆头 150（含重甲一枪）、身体 38；开镜后更准，但射速下降、后坐力不变，需要压枪。", price = 3300, kill = 300, style = WStyle.M4, kind = GunKind.Rifle, auto = true, optic = 2, zoom = 1.8f, adsRate = 0.8f, adsSpread = 0.6f,
                    rng = F(999), H = F(150), B = F(38), Lg = F(32), rate = 9.5f, mag = 30, reload = 2.7f, spread = 0.22f * DEG, moveSpread = 4.5f * DEG, airSpread = 9 * DEG, sprayGrow = 0.15f * DEG, sprayMax = 1.9f * DEG, kickUp = 0.016f, kickYaw = 0.0065f, climb = 9, speed = 0.84f, range = 240 },
                new WeaponDef { id = 8, name = "SR-2「飞鸟」", cls = "狙击枪", blurb = "轻型栓动狙击：爆头 202、身体 101（无甲一枪）；跳到最高点也能精准射击。", price = 1700, kill = 300, style = WStyle.Scout, kind = GunKind.Sniper, optic = 3, zoom = 3.5f, adsRate = 1, adsSpread = 0,
                    rng = F(999), H = F(202), B = F(101), Lg = F(86), rate = 1.5f, mag = 5, reload = 2.5f, spread = 0.0008f, moveSpread = 2.5f * DEG, airSpread = 8 * DEG, sprayGrow = 0, sprayMax = 0, kickUp = 0.05f, kickYaw = 0.008f, climb = 1, speed = 0.95f, range = 300 },
                new WeaponDef { id = 9, name = "HX-50「天星重炮」", cls = "狙击枪", blurb = "重型狙击：身体 150、爆头 255，打中头或身体必死（含重甲）；腿 120。很贵，移动很慢。", price = 4750, kill = 100, style = WStyle.Awp, kind = GunKind.Sniper, optic = 3, zoom = 3.0f, adsRate = 1, adsSpread = 0,
                    rng = F(999), H = F(255), B = F(150), Lg = F(120), rate = 0.62f, mag = 5, reload = 3.7f, spread = 0.0005f, moveSpread = 6f * DEG, airSpread = 12 * DEG, sprayGrow = 0, sprayMax = 0, kickUp = 0.075f, kickYaw = 0.01f, climb = 1, speed = 0.8f, range = 300 },
                new WeaponDef { id = 10, name = "M240「熔炉」", cls = "机枪", blurb = "100 发弹链的轻机枪：压制火力。爆头 95 —— 永远一枪打不死人；换弹很久，移动很慢。", price = 5000, kill = 300, style = WStyle.Lmg, kind = GunKind.Rifle, auto = true,
                    rng = F(30, 999), H = F(95, 78), B = F(38, 31), Lg = F(32, 26), rate = 12f, mag = 100, reload = 5.0f, spread = 0.8f * DEG, moveSpread = 3f * DEG, airSpread = 9 * DEG, sprayGrow = 0.09f * DEG, sprayMax = 2.6f * DEG, kickUp = 0.011f, kickYaw = 0.0075f, climb = 12, speed = 0.78f, range = 220 },
            };
            L.Sort((x, y) => x.id.CompareTo(y.id));
            foreach (var w in L)
            {
                w.dmg = w.B[0];
                float hipSpread = w.kind == GunKind.Sniper ? (w.style == WStyle.Scout ? 1.0f * DEG : 5f * DEG) : w.spread;
                w.gun = new GunDef { name = w.name, kind = w.kind, dmg = w.dmg, rate = w.rate, mag = w.mag, reload = w.reload, spread = hipSpread, pellets = w.pellets, auto = w.auto, pierce = 0, zoom = w.optic > 0 ? w.zoom : 1, range = w.range };
            }
            return L.ToArray();
        }
        // 每个角色在 PVP 里的技能：Q = 可购买的投掷物，E = 每回合免费一次的签名技能
        public static readonly PvpKit[] Kits =
        {
            new PvpKit { q = UtilKind.Frag, qPrice = 300, qMax = 1, qName = "破片手雷", qDesc = "1.6 秒引信，会弹跳。中心最高 98 伤害，护甲减伤。",
                         e = UtilKind.Dash, eName = "战术冲刺", eDesc = "朝移动方向瞬间冲刺约 7 米，并立刻装满当前武器。" },
            new PvpKit { q = UtilKind.Smoke, qPrice = 300, qMax = 1, qName = "烟雾弹", qDesc = "落地后展开持续 16 秒的烟雾，挡住视线。",
                         e = UtilKind.Wall, eName = "能量护墙", eDesc = "在准星方向立起一面 4 米宽的能量墙，挡子弹和通行，持续 9 秒。" },
            new PvpKit { q = UtilKind.Flash, qPrice = 200, qMax = 2, qName = "闪光弹", qDesc = "1.4 秒后爆闪：面朝它的人最多致盲 3.5 秒（背对只会短暂发白）。",
                         e = UtilKind.Dart, eName = "侦察箭", eDesc = "射出一支侦察箭，落点 14 米内的敌人（无视墙）被标记 2 次，每次 1.5 秒。" },
            new PvpKit { q = UtilKind.Molotov, qPrice = 400, qMax = 1, qName = "燃烧弹", qDesc = "落地燃起 7 秒的火区，每秒 32 伤害（无视护甲），封锁通道。",
                         e = UtilKind.Mine, eName = "电弧地雷", eDesc = "在脚下放置地雷，1 秒后激活；敌人靠近 2 米触发：40 伤害 + 减速 2 秒 + 暴露位置。" },
            new PvpKit { q = UtilKind.Flash, qPrice = 200, qMax = 2, qName = "闪光弹", qDesc = "1.4 秒后爆闪：面朝它的人最多致盲 3.5 秒（背对只会短暂发白）。",
                         e = UtilKind.Tempo, eName = "致命节拍", eDesc = "6 秒内射速 +15%、换弹 / 切枪快 40%；期间击杀会刷新持续时间。" },
        };

        public static WeaponDef Weapon(int id) { return id >= 0 && id < Weapons.Length ? Weapons[id] : null; }

        // ---------------- 伤害（参考 Valorant）----------------
        // zone：0 头 1 身体 2 腿。护甲（轻 25 / 重 50）每次受击吸收 66% 伤害，直到护甲耗尽；头和腿一样受护甲保护。
        public static float Falloff(WeaponDef w, float dist) { return w.Dmg(1, dist) / Mathf.Max(1, w.B[0]); }
        public static void PvpDamage(WeaponDef w, int zone, float dist, int armor, bool helmet, out float hpDmg, out float armorDmg)
        {
            float d = w.Dmg(zone, dist);
            ArmorSplit(d, armor, out hpDmg, out armorDmg);
        }
        public static void ArmorSplit(float d, int armor, out float hpDmg, out float armorDmg)
        {
            float ad = Mathf.Min(armor, d * ArmorAbsorb);
            hpDmg = d - ad; armorDmg = ad;
        }
        // 达到致死需要的命中次数（满血 100；helmet=true 重甲 50，只有 armor=true 轻甲 25）
        public static int ShotsToKill(WeaponDef w, int zone, float dist, bool armor, bool helmet)
        {
            float hp = 100, a = helmet ? HeavyArmor : armor ? LightArmor : 0; int n = 0;
            while (hp > 0.001f && n < 50)
            {
                for (int p = 0; p < w.pellets && hp > 0.001f; p++)
                {
                    float hd, ad; ArmorSplit(w.Dmg(zone, dist), Mathf.RoundToInt(a), out hd, out ad);
                    hp -= hd; a = Mathf.Max(0, a - ad);
                }
                n++;
            }
            return n;
        }
        public static float TTK(WeaponDef w, int zone, float dist, bool armor, bool helmet)
        {
            int n = ShotsToKill(w, zone, dist, armor, helmet);
            if (w.burst > 0) { int bursts = (n - 1) / w.burst; int inBurst = (n - 1) % w.burst; return bursts / w.rate + inBurst * w.burstGap; }
            return (n - 1) / w.rate;
        }
        // 固定弹道：第 n 发（从 0 开始）的视角上抬 / 左右偏
        public static Vector2 RecoilKick(WeaponDef w, int n)
        {
            float up = n < w.climb ? w.kickUp * (0.65f + 0.55f * n / Mathf.Max(1f, w.climb)) : w.kickUp * 0.3f;
            float side;
            if (n < 3) side = (n - 1) * 0.15f * w.kickYaw;
            else if (n < w.climb) side = w.kickYaw * (w.style == WStyle.AK ? 0.6f : -0.4f);
            else side = w.kickYaw * 1.6f * Mathf.Sin((n - w.climb) * 0.55f + 0.8f) * (w.style == WStyle.AK ? 1.2f : 1f);
            return new Vector2(up, side);
        }

        // 经济：连败补偿
        public static int LossBonus(int streak) { return Mathf.Min(LossMax, LossBase + LossStep * Mathf.Max(0, streak - 1)); }
        public static int KillReward(int wid, bool knife, bool util)
        {
            if (knife) return KnifeKill;
            if (util) return UtilKill;
            var w = Weapon(wid); return w != null ? w.kill : 300;
        }

        // ---------------- PVP 地图 ----------------
        public static MapData GenPvpMap(int id)
        {
            id = Mathf.Clamp(id, 0, PvpMapNames.Length - 1);
            var m = new MapData { seed = 900000 + id, floor = 0, pvp = id, layout = PvpMapNames[id] };
            m.act = id == 0 ? 0 : id == 1 ? 1 : 2;
            m.theme = Themes[m.act];
            float half = id == 0 ? 32 : id == 1 ? 28 : 20;
            m.half = half;
            float T = 2, H = 9;
            m.obs.Add(new Obstacle { x = 0, z = -half - T / 2, w = half * 2 + T * 2, d = T, h = H, kind = "wall" });
            m.obs.Add(new Obstacle { x = 0, z = half + T / 2, w = half * 2 + T * 2, d = T, h = H, kind = "wall" });
            m.obs.Add(new Obstacle { x = -half - T / 2, z = 0, w = T, d = half * 2, h = H, kind = "wall" });
            m.obs.Add(new Obstacle { x = half + T / 2, z = 0, w = T, d = half * 2, h = H, kind = "wall" });
            // 只写一半（z < 0 那边），另一半做中心对称：两队看到的地形完全一样。
            // 布局原则（参考竞技射击的经典小图）：出生区被墙围住、出口朝向两侧，两边出生点互相看不见；
            // 左 / 中 / 右三条路，集装箱和矮墙做掩体，中间一个明确的交火点，开局 6–10 秒接敌。
            var halfObs = new List<Obstacle>();
            System.Action<string, float, float, float, float, float> O = (k, x, z, w, d, h) => halfObs.Add(new Obstacle { kind = k, x = x, z = z, w = w, d = d, h = h });
            float sz0 = -(half - 5);   // 出生 / 购买区中心
            switch (id)
            {
                case 0: // 货运码头：集装箱堆场
                    O("concrete", 0, sz0 + 6.6f, 24, 1.2f, 4.5f);                        // 出生区正面墙
                    O("concrete", -12.6f, sz0 - 1, 1.2f, 8, 4.5f); O("concrete", 12.6f, sz0 - 1, 1.2f, 8, 4.5f);   // 两侧墙，前面留门
                    // 左路
                    O("container", -21, -17, 6.1f, 2.5f, 2.6f); O("container", -27, -9, 2.5f, 6.1f, 5.2f);
                    O("crate", -17, -10, 1.4f, 1.4f, 1.4f); O("crate", -17, -8.4f, 1.2f, 1.2f, 1.2f);
                    O("deck", -28, -21.5f, 5, 4, 1.6f); O("step", -28, -18.9f, 2, 1.2f, 0.8f);
                    // 中路
                    O("container", -9, -12, 2.5f, 6.1f, 5.2f); O("container", 9, -8, 2.5f, 6.1f, 2.6f);
                    O("crate", -3, -14, 1.4f, 1.4f, 1.4f); O("crate", 4, -15, 1.2f, 1.2f, 1.2f); O("lowwall", 0, -8, 3.5f, 0.8f, 1.1f);
                    // 右路
                    O("container", 22, -14, 6.1f, 2.5f, 2.6f); O("lowwall", 18, -6, 0.8f, 3.5f, 1.1f);
                    O("crate", 27, -18, 1.6f, 1.6f, 1.6f); O("container", 26, -4, 2.5f, 6.1f, 2.6f);
                    O("container", 0, 0, 6.1f, 2.5f, 2.6f);                                 // 正中央横放一个集装箱
                    break;
                case 1: // 沙漠中转站：仓库 + 中间钢平台
                    O("concrete", 0, sz0 + 6.6f, 20, 1.2f, 4.5f);
                    O("concrete", -10.6f, sz0 - 1, 1.2f, 8, 4.5f); O("concrete", 10.6f, sz0 - 1, 1.2f, 8, 4.5f);
                    // 左路：仓库
                    O("building", -19, -11, 8, 8, 6); O("crate", -13, -5, 1.4f, 1.4f, 1.4f); O("lowwall", -22, -2.5f, 3.5f, 0.8f, 1.1f);
                    // 中路：钢平台 + 台阶
                    O("deck", 0, -7, 8, 2.5f, 1.8f); O("step", -5, -7, 2, 2.5f, 0.9f);
                    O("crate", 3, -12, 1.4f, 1.4f, 1.4f);
                    // 右路：两层集装箱
                    O("container", 16, -13, 2.5f, 6.1f, 5.2f); O("container", 20, -3.5f, 6.1f, 2.5f, 2.6f); O("lowwall", 11.5f, -9, 0.8f, 3, 1.1f);
                    O("crate", 0, 0, 2, 2, 2);
                    break;
                default: // 采石场：小型对称场地（单挑）
                    O("concrete", 0, sz0 + 6.6f, 20, 1.2f, 4);
                    O("concrete", -10.6f, sz0 - 1.25f, 1.2f, 7.5f, 4); O("concrete", 10.6f, sz0 - 1.25f, 1.2f, 7.5f, 4);
                    O("rock", -12, -4, 3, 2.5f, 2.2f); O("rock", 6, -3, 2.2f, 2.2f, 1.3f); O("rock", 14, -9, 2.5f, 4, 3);
                    O("crate", -4, -5, 1.4f, 1.4f, 1.4f); O("rock", -15, -11, 2, 2, 1.2f);
                    O("rock", 0, 0, 2.5f, 2.5f, 2.4f);
                    break;
            }
            foreach (var o in halfObs)
            {
                m.obs.Add(o);
                if (Mathf.Abs(o.x) < 0.01f && Mathf.Abs(o.z) < 0.01f) continue;   // 正中心的物体只放一个
                m.obs.Add(new Obstacle { kind = o.kind, x = -o.x, z = -o.z, w = o.w, d = o.d, h = o.h });
            }            // 出生点：A 队在 z < 0，B 队在 z > 0；死斗点分布在全图
            float sz = half - 5;
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * 2.6f;
                m.spA.Add(new Vector3(x, 0, -sz + (i % 2) * 1.6f)); m.spB.Add(new Vector3(-x, 0, sz - (i % 2) * 1.6f));
            }
            var rng = new Rng(m.seed);
            for (int i = 0; i < 400 && m.spF.Count < 16; i++)
            {
                float x = (rng.Next() * 2 - 1) * (half - 3), z = (rng.Next() * 2 - 1) * (half - 3);
                if (InsideObstacle(x, z, 0.1f, m.obs, 1.2f)) continue;
                bool far = true; foreach (var s in m.spF) if ((s - new Vector3(x, 0, z)).sqrMagnitude < 64) { far = false; break; }
                if (far) m.spF.Add(new Vector3(x, 0, z));
            }
            return m;
        }
    }
}
