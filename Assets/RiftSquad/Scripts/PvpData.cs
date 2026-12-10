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
        public float dmg, head = 4, leg = 0.75f, pen, r10;          // 伤害 / 部位倍率 / 护甲穿透 / 每 10 米衰减
        public float rate, reload; public int mag, pellets = 1, burst; public float burstGap = 0.07f; public bool auto;
        public float zoom = 1.25f, speed = 1;                        // 开镜倍率 / 移速倍率
        public float spread, moveSpread, airSpread, sprayGrow, sprayMax;   // 精准度（弧度）
        public float kickUp, kickYaw; public int climb = 8;          // 后坐：固定弹道
        public float range = 200;
        public GunDef gun;                                           // 给客户端通用射击代码用
    }

    public class PvpKit { public UtilKind q, e; public int qPrice, qMax; public string qName, qDesc, eName, eDesc; public float eCd = 40; }

    public static partial class GameData
    {
        public static readonly string[] PvpModeNames = { "", "团队竞技 5v5", "单挑 1v1", "死斗（各自为战）" };
        public static readonly string[] TeamNames = { "观战", "赤焰", "苍蓝" };
        public static readonly Color[] TeamColors = { Hex(0x8890a4), Hex(0xff5a3d), Hex(0x3da8ff) };
        public static readonly string[] PvpMapNames = { "霓虹裂谷", "冷却塔", "方舟甲板" };
        public static readonly string[] PvpMapDesc = { "三条通道的城市街区，中路高台控场", "工业厂区，中央天桥 + 两侧长廊", "小型对称竞技场，适合单挑和死斗" };

        // ---------------- 经济（数字参考竞技射击的常见规则） ----------------
        public const int StartMoney = 800, MaxMoney = 16000, WinReward = 3250, LossBase = 1400, LossStep = 500, LossMax = 3400, KnifeKill = 1500, UtilKill = 300;
        public const int KevlarPrice = 650, HelmetPrice = 1000, HelmetUpgrade = 350;
        public const float BuyTime = 15, RoundTime = 100, RoundEndTime = 5, DuelBuyTime = 10, DuelRoundTime = 60;
        public const float FfaTime = 480, FfaRespawn = 2.5f, SpawnProtect = 2.0f;
        public const float PvpBaseSpeed = 6.6f;

        public static readonly WeaponDef[] Weapons = BuildWeapons();
        static WeaponDef[] BuildWeapons()
        {
            var L = new List<WeaponDef>
            {
                new WeaponDef { id = 0, name = "P9「信标」", cls = "手枪", blurb = "每回合自带的手枪。弹匣大、点射准，爆头很致命。", price = 200, kill = 300, pistol = true, style = WStyle.Starter, kind = GunKind.Deagle,
                    dmg = 30, head = 4, pen = 0.5f, r10 = 0.9f, rate = 6.5f, mag = 13, reload = 2.2f, spread = 0.006f, moveSpread = 0.03f, airSpread = 0.08f, sprayGrow = 0.006f, sprayMax = 0.03f, kickUp = 0.012f, kickYaw = 0.004f, climb = 3, speed = 1.0f, range = 120 },
                new WeaponDef { id = 1, name = "R50「雷鸣」", cls = "手枪", blurb = "重型手枪。爆头一枪带走（含头盔），移动射击会飘。", price = 700, kill = 300, pistol = true, style = WStyle.Deagle, kind = GunKind.Deagle,
                    dmg = 54, head = 4, pen = 0.93f, r10 = 0.86f, rate = 3.3f, mag = 7, reload = 2.2f, spread = 0.004f, moveSpread = 0.07f, airSpread = 0.15f, sprayGrow = 0.02f, sprayMax = 0.06f, kickUp = 0.045f, kickYaw = 0.01f, climb = 2, speed = 0.98f, range = 150 },
                new WeaponDef { id = 2, name = "M6「荒原」左轮", cls = "手枪", blurb = "单动左轮。近距离身体两枪、爆头一枪；远了伤害掉得快。", price = 750, kill = 300, pistol = true, style = WStyle.Revolver, kind = GunKind.Deagle,
                    dmg = 86, head = 3, pen = 0.86f, r10 = 0.78f, rate = 1.6f, mag = 6, reload = 3.0f, spread = 0.003f, moveSpread = 0.06f, airSpread = 0.15f, sprayGrow = 0.03f, sprayMax = 0.06f, kickUp = 0.06f, kickYaw = 0.012f, climb = 1, speed = 0.98f, range = 120 },
                new WeaponDef { id = 3, name = "K9「蜂刺」", cls = "冲锋枪", blurb = "射速极快，移动射击也稳；击杀奖励高，适合经济局。", price = 1250, kill = 600, style = WStyle.Smg, kind = GunKind.Smg, auto = true,
                    dmg = 26, head = 4, pen = 0.6f, r10 = 0.82f, rate = 14, mag = 30, reload = 2.1f, spread = 0.008f, moveSpread = 0.014f, airSpread = 0.08f, sprayGrow = 0.0018f, sprayMax = 0.035f, kickUp = 0.006f, kickYaw = 0.004f, climb = 10, speed = 0.98f, range = 120 },
                new WeaponDef { id = 4, name = "S12「破门者」", cls = "霰弹枪", blurb = "泵动霰弹，近身一枪；一发一发装填，可随时开火打断。", price = 1100, kill = 900, style = WStyle.Pump, kind = GunKind.Shotgun,
                    dmg = 24, head = 2, pen = 0.55f, r10 = 0.55f, rate = 1.15f, mag = 7, reload = 0.48f, pellets = 9, spread = 0.055f, moveSpread = 0.01f, airSpread = 0.03f, sprayGrow = 0, sprayMax = 0, kickUp = 0.05f, kickYaw = 0.01f, climb = 1, speed = 0.95f, range = 60 },
                new WeaponDef { id = 5, name = "AK-7「动能」", cls = "步枪", blurb = "穿透力最强的步枪：爆头一枪（含头盔）；后坐力大，需要压枪。", price = 2700, kill = 300, style = WStyle.AK, kind = GunKind.Rifle, auto = true,
                    dmg = 36, head = 4, pen = 0.775f, r10 = 0.98f, rate = 10, mag = 30, reload = 2.5f, spread = 0.0035f, moveSpread = 0.09f, airSpread = 0.2f, sprayGrow = 0.0025f, sprayMax = 0.03f, kickUp = 0.0135f, kickYaw = 0.0065f, climb = 9, speed = 0.86f, range = 220 },
                new WeaponDef { id = 6, name = "R4「游侠」", cls = "步枪", blurb = "后坐力更柔和、射速更快的步枪，移动中也更稳。爆头对头盔两枪。", price = 3100, kill = 300, style = WStyle.M4, kind = GunKind.Rifle, auto = true,
                    dmg = 32, head = 4, pen = 0.7f, r10 = 0.97f, rate = 11, mag = 30, reload = 3.0f, spread = 0.003f, moveSpread = 0.075f, airSpread = 0.2f, sprayGrow = 0.002f, sprayMax = 0.025f, kickUp = 0.0105f, kickYaw = 0.0045f, climb = 9, speed = 0.88f, range = 220 },
                new WeaponDef { id = 7, name = "F3「死神」", cls = "步枪", blurb = "无托三连发：每次扣扳机打出精准的三发点射。价格便宜。", price = 2250, kill = 300, style = WStyle.Burst, kind = GunKind.Rifle,
                    dmg = 33, head = 4, pen = 0.72f, r10 = 0.97f, rate = 2.9f, mag = 24, reload = 2.9f, burst = 3, burstGap = 0.065f, spread = 0.0025f, moveSpread = 0.07f, airSpread = 0.2f, sprayGrow = 0.0015f, sprayMax = 0.012f, kickUp = 0.008f, kickYaw = 0.003f, climb = 3, speed = 0.9f, range = 220 },
                new WeaponDef { id = 8, name = "SR-2「飞鸟」", cls = "狙击枪", blurb = "轻型栓动狙击。跳到最高点也能精准射击；爆头一枪，身体两枪。", price = 1700, kill = 300, style = WStyle.Scout, kind = GunKind.Sniper,
                    dmg = 88, head = 2.5f, pen = 0.85f, r10 = 0.99f, rate = 0.85f, mag = 10, reload = 3.4f, zoom = 2.6f, spread = 0.0008f, moveSpread = 0.04f, airSpread = 0.15f, sprayGrow = 0, sprayMax = 0, kickUp = 0.05f, kickYaw = 0.008f, climb = 1, speed = 0.95f, range = 300 },
                new WeaponDef { id = 9, name = "HX-50「天星重炮」", cls = "狙击枪", blurb = "重型狙击。打中身体就倒（含护甲），打腿不行；很贵，移动很慢。", price = 4750, kill = 100, style = WStyle.Awp, kind = GunKind.Sniper,
                    dmg = 115, head = 4, pen = 0.975f, r10 = 0.99f, rate = 0.68f, mag = 5, reload = 3.6f, zoom = 3.4f, spread = 0.0005f, moveSpread = 0.12f, airSpread = 0.25f, sprayGrow = 0, sprayMax = 0, kickUp = 0.075f, kickYaw = 0.01f, climb = 1, speed = 0.8f, range = 300 },
                new WeaponDef { id = 10, name = "M240「熔炉」", cls = "机枪", blurb = "100 发弹链的轻机枪：压制火力，换弹很久，移动很慢。", price = 5000, kill = 300, style = WStyle.Lmg, kind = GunKind.Rifle, auto = true,
                    dmg = 32, head = 4, pen = 0.75f, r10 = 0.97f, rate = 12.5f, mag = 100, reload = 5.4f, spread = 0.009f, moveSpread = 0.12f, airSpread = 0.25f, sprayGrow = 0.0015f, sprayMax = 0.04f, kickUp = 0.009f, kickYaw = 0.007f, climb = 12, speed = 0.78f, range = 220 },
            };
            foreach (var w in L)
            {
                float hipSpread = w.style == WStyle.Scout ? 0.05f : w.style == WStyle.Awp ? 0.08f : w.spread;
                w.gun = new GunDef { name = w.name, kind = w.kind, dmg = w.dmg, rate = w.rate, mag = w.mag, reload = w.reload, spread = hipSpread, pellets = w.pellets, auto = w.auto, pierce = 0, zoom = w.zoom, range = w.range };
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

        // ---------------- 伤害 ----------------
        // zone：0 头 1 身体 2 腿。armor：剩余护甲值（0–100），helmet：是否有头盔
        public static float Falloff(WeaponDef w, float dist) { return Mathf.Pow(w.r10, Mathf.Max(0, dist) / 10f); }
        public static void PvpDamage(WeaponDef w, int zone, float dist, int armor, bool helmet, out float hpDmg, out float armorDmg)
        {
            float d = w.dmg * Falloff(w, dist) * (zone == 0 ? w.head : zone == 2 ? w.leg : 1);
            bool armored = armor > 0 && (zone == 1 || (zone == 0 && helmet));
            if (!armored) { hpDmg = d; armorDmg = 0; return; }
            float hp = d * w.pen, ad = (d - hp) * 0.5f;
            if (ad > armor) { ad = armor; hp = d - armor * 2; }
            hpDmg = hp; armorDmg = ad;
        }
        // 达到致死需要的命中次数（满血 100）
        public static int ShotsToKill(WeaponDef w, int zone, float dist, bool armor, bool helmet)
        {
            float hp = 100; int a = armor ? 100 : 0, n = 0;
            while (hp > 0 && n < 50)
            {
                float hd, ad; PvpDamage(w, zone, dist, a, helmet, out hd, out ad);
                hp -= hd * w.pellets; a = Mathf.Max(0, a - Mathf.RoundToInt(ad * w.pellets)); n++;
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
            float half = id == 0 ? 44 : id == 1 ? 40 : 25;
            m.half = half;
            float T = 2, H = 9;
            m.obs.Add(new Obstacle { x = 0, z = -half - T / 2, w = half * 2 + T * 2, d = T, h = H, kind = "wall" });
            m.obs.Add(new Obstacle { x = 0, z = half + T / 2, w = half * 2 + T * 2, d = T, h = H, kind = "wall" });
            m.obs.Add(new Obstacle { x = -half - T / 2, z = 0, w = T, d = half * 2, h = H, kind = "wall" });
            m.obs.Add(new Obstacle { x = half + T / 2, z = 0, w = T, d = half * 2, h = H, kind = "wall" });
            // 只写一半（z < 0 那边），另一半做中心对称：两队看到的地形完全一样
            var halfObs = new List<Obstacle>();
            System.Action<string, float, float, float, float, float> O = (k, x, z, w, d, h) => halfObs.Add(new Obstacle { kind = k, x = x, z = z, w = w, d = d, h = h });
            switch (id)
            {
                case 0: // 霓虹裂谷：左 / 中 / 右三条路，中路高台
                    // 出生区前的掩体墙（留三个出口）
                    O("lowwall", -17, -31, 12, 1, 1.25f); O("lowwall", 17, -31, 12, 1, 1.25f);
                    O("crate", -6, -28, 2, 2, 1.2f); O("crate", 6, -27, 2, 2, 1.2f);
                    // 中间两栋楼把地图切成三条路
                    O("building", -14, -16, 10, 14, 8); O("building", 14, -14, 10, 10, 7.5f);
                    O("building", -30, -4, 8, 6, 6); O("building", 30, -22, 8, 8, 6);
                    // 左路掩体
                    O("crate", -27, -18, 2, 2, 1.2f); O("crate", -25.2f, -18, 1.6f, 1.6f, 2.4f); O("lowwall", -36, -12, 5, 1, 1.25f);
                    O("pillar", -22, -8, 1.6f, 1.6f, 4);
                    // 右路掩体
                    O("crate", 25, -10, 2.4f, 2.4f, 1.2f); O("lowwall", 34, -8, 1, 6, 1.25f); O("pillar", 22, -30, 1.6f, 1.6f, 4);
                    // 中路
                    O("crate", -3, -18, 2, 2, 1.2f); O("crate", 3.5f, -12, 2, 2, 2.2f); O("lowwall", 0, -7.5f, 5, 1, 1.25f);
                    O("planter", -6, -4, 2.4f, 2.4f, 0.9f);
                    // 中央高台 + 四面楼梯
                    O("step", 0, -5.2f, 3, 1.2f, 0.7f); O("step", -5.2f, 0, 1.2f, 3, 0.7f);
                    break;
                case 1: // 冷却塔：两座大塔 + 中央天桥 + 两侧长廊
                    O("lowwall", -12, -27, 10, 1, 1.25f); O("lowwall", 12, -27, 10, 1, 1.25f);
                    O("pillar", -16, -12, 7, 7, 9); O("pillar", 16, -14, 6, 6, 9);
                    O("building", -32, -18, 6, 12, 6); O("building", 32, -6, 6, 10, 6);
                    O("crate", -24, -6, 2, 2, 1.2f); O("crate", -2, -18, 2.4f, 2.4f, 1.2f); O("crate", 4, -21, 2, 2, 2.2f);
                    O("lowwall", 26, -24, 1, 6, 1.25f); O("crate", 24, -12, 2, 2, 1.2f);
                    O("crate", -8, -6, 2, 2, 1.2f); O("lowwall", 6, -6, 4, 1, 1.25f);
                    // 天桥（东西向，中间截断成两段，两端有台阶）
                    O("deck", -11, 0, 10, 3, 2.4f); O("step", -17, 0, 2, 3, 1.2f);
                    O("tank", -26, -30, 3, 3, 3);
                    break;
                default: // 方舟甲板：小型对称竞技场
                    O("lowwall", -6, -18, 6, 1, 1.25f); O("lowwall", 6, -18, 6, 1, 1.25f);
                    O("pillar", -9, -9, 2.4f, 2.4f, 5); O("pillar", 9, -9, 2.4f, 2.4f, 5);
                    O("crate", 0, -11, 2, 2, 1.2f); O("crate", -16, -6, 2, 2, 1.2f); O("crate", 16, -4, 2, 2, 2.2f);
                    O("platform", -17, -17, 5, 5, 1.6f); O("step", -13.9f, -17, 1.2f, 2.4f, 0.8f);
                    O("lowwall", -4, -3.5f, 3, 1, 1.25f);
                    O("monolith", 0, 0, 2, 2, 3);
                    break;
            }
            foreach (var o in halfObs)
            {
                m.obs.Add(o);
                if (Mathf.Abs(o.x) < 0.01f && Mathf.Abs(o.z) < 0.01f) continue;   // 正中心的物体只放一个
                m.obs.Add(new Obstacle { kind = o.kind, x = -o.x, z = -o.z, w = o.w, d = o.d, h = o.h });
            }
            if (id == 0) m.obs.Add(new Obstacle { kind = "deck", x = 0, z = 0, w = 8, d = 8, h = 1.4f });
            if (id == 1) m.obs.Add(new Obstacle { kind = "deck", x = 0, z = 0, w = 6, d = 6, h = 2.4f });
            // 出生点：A 队在 z < 0，B 队在 z > 0；死斗点分布在全图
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
