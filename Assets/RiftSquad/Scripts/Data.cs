// 裂隙小队 · 共享数据：角色 / 枪械 / 技能 / 强化 / 敌人 / 地图生成
// 服务器与客户端共用，保证数值一致。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public enum GunKind { Rifle, Shotgun, Sniper, Smg, Deagle }

    public class GunDef
    {
        public string name; public GunKind kind;
        public float dmg, rate; public int mag; public float reload, spread; public int pellets;
        public bool auto; public int pierce; public float zoom, range;
    }

    public class CharDef
    {
        public int id; public string name, title, blurb; public Color color;
        public float hp, speed, armor; public GunDef gun;
        public string skillName, skillDesc; public float skillCd, skillDur;
        public string passiveName, passiveDesc;
    }

    // 角色 id
    public static class C { public const int Assault = 0, Shotgun = 1, Sniper = 2, Engineer = 3, Gunslinger = 4; }

    public class Stats
    {
        public float maxHp, speedMul = 1, dmgMul = 1, rateMul = 1, magMul = 1, reloadMul = 1;
        public float crit = 0.05f, critMul = 2, headMul = 2; public int pierce;
        public int extraPellets; public float lifesteal, regen, armor, skillCdMul = 1, dashCdMul = 1;
        public int jumps = 1; public float burn, shieldStart, killHeal, chain;
        public float explosive, berserk, thorns; public int secondLife; public float skillDur, chargePower = 1;
        public int phantomShots = 3, turretBoost; public float pickupHeal = 1;
        public float slow, exec, distBonus, closeBonus, eliteDmg, shieldRegen, lowHpArmor;
        public float banner, skillHeal; public int extraOffer; public float pickupRange = 1, dropBonus, frenzy, corpseBoom;
        public float noncritMul = 1; public bool gamble; public int chainJumps = 2; public float boomR = 1, jumpMul = 1, killRate;
        public float lowHpExec, lowHpExecMul = 0.4f; public int markTargets = 6; public bool overkill; public float dmgTaken = 1;
        public float phantomHeal, everyNth; public bool immortal;
        // 流派扩展
        public float rateRamp, elemBonus, reflect, taunt, hpToDmg, teamHeal, overShield;
        public float lowHpLeech = 1, lowHpDmg, leechShare;
        public float asExtend, asPower, sgFortress, shieldDmg, snHeadCdr, gsReset, ricochet;
        public int turretCount; public float turretRate, turretChain, turretRange = 1;
        // 进阶卡
        public int rampMax = 10, turretMax = 6; public float arc, arcDmg = 0.7f, arcRange = 8, arcSlow, arcRefund; public int arcJumps = 3; public float doubleCrit, burnSpread, snPhantomRate, gsBoom, sgQuake, turretHeal = 1;
    }

    public class UpgradeDef
    {
        public string id, name, desc; public int rarity, max; public int only = -1; public Action<Stats> apply;
        public string tag = "", req = ""; // req：需要先拥有这张卡才会出现（进阶卡）
        public UpgradeDef T(string t) { tag = t; return this; }
        public UpgradeDef Req(string id) { req = id; return this; }
        public UpgradeDef(string id, string name, int r, int max, string desc, Action<Stats> apply, int only = -1)
        { this.id = id; this.name = name; rarity = r; this.max = max; this.desc = desc; this.apply = apply; this.only = only; }
    }

    public class EnemyDef
    {
        public string key, name; public bool boss; public float hp, spd, r, dmg, range, cd, pspd, pref, fly, blast, cost;
        public Color color; public float bodyR, bodyH, headY, headR;
    }

    public class Theme { public string name; public Color ground, grid, wall, accent, fog, light; }

    public class Obstacle { public float x, z, w, d, h; public string kind; public bool Hole { get { return kind == "void" || kind == "lava"; } } }

    public class MapData { public int seed, floor; public float half; public List<Obstacle> obs = new List<Obstacle>(); public Theme theme; public int act; public bool boss;
        public string layout = ""; public int layoutId; public bool hideWalls; public List<Rect> floors; public List<Rim> rims = new List<Rim>();
    public int pvp = -1; public List<Vector3> spA = new List<Vector3>(), spB = new List<Vector3>(), spF = new List<Vector3>(); }

    public static partial class GameData
    {
        public const int MaxFloor = 15;
        public static int BossAt(int floor) { return floor == 5 ? EnemyIndex("colossus") : floor == 10 ? EnemyIndex("queen") : floor == 15 ? EnemyIndex("core") : -1; }

        public static Color Hex(int h) { return new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f); }

        public static readonly CharDef[] Chars = new CharDef[]
        {
            new CharDef { id = 0, name = "C-23", title = "突击枪手", color = Hex(0xff8a3d), hp = 120, speed = 7.6f, armor = 0,
                blurb = "全能的正面火力。持续压制，越打越快。",
                gun = new GunDef { name = "C-23「烈焰」突击步枪", kind = GunKind.Rifle, dmg = 17, rate = 9, mag = 32, reload = 1.6f, spread = 0.016f, pellets = 1, auto = true, pierce = 0, zoom = 1.35f, range = 120 },
                skillName = "火力全开", skillCd = 22, skillDur = 6, skillDesc = "6 秒内射速 ×2、不消耗弹药、移速 +20%。",
                passiveName = "战斗节奏", passiveDesc = "每次击杀使技能冷却减少 1 秒。" },
            new CharDef { id = 1, name = "罗恩-撕裂者", title = "霰弹枪手", color = Hex(0x4da3ff), hp = 160, speed = 6.9f, armor = 0.2f,
                blurb = "皮糙肉厚的前排。贴脸一枪，冲进怪堆。",
                gun = new GunDef { name = "RN-12「碎裂者」霰弹枪", kind = GunKind.Shotgun, dmg = 11, rate = 1.5f, mag = 7, reload = 2.1f, spread = 0.075f, pellets = 9, auto = false, pierce = 0, zoom = 1.2f, range = 40 },
                skillName = "钢铁冲锋", skillCd = 12, skillDesc = "向前冲刺约 10 米，撞飞并眩晕路径上的敌人（50 伤害），获得 60 点护盾。",
                passiveName = "厚重装甲", passiveDesc = "受到的所有伤害降低 20%。" },
            new CharDef { id = 2, name = "渡鸦", title = "幽影狙击手", color = Hex(0xb46bff), hp = 100, speed = 8.3f, armor = 0,
                blurb = "一枪一个。爆头伤害极高，子弹可穿透。",
                gun = new GunDef { name = "RV-1「长弓」狙击步枪", kind = GunKind.Sniper, dmg = 92, rate = 1.6f, mag = 6, reload = 1.9f, spread = 0, pellets = 1, auto = false, pierce = 2, zoom = 3.2f, range = 250 },
                skillName = "幻影狙击", skillCd = 10, skillDur = 8, skillDesc = "震退并眩晕身边 7 米内的敌人，隐身 3 秒，接下来 3 发子弹必定暴击、伤害 ×2 并无限穿透。",
                passiveName = "弱点洞察", passiveDesc = "爆头倍率 ×2.5；爆头击杀返还 1 发子弹并回复 4 生命。" },
            new CharDef { id = 3, name = "伏特", title = "电弧工程师", color = Hex(0x3dffb0), hp = 120, speed = 7.6f, armor = 0,
                blurb = "团队的后盾。放塔回血，电弧连锁清怪。",
                gun = new GunDef { name = "VT-9「脉冲」冲锋枪", kind = GunKind.Smg, dmg = 12, rate = 14, mag = 45, reload = 1.3f, spread = 0.024f, pellets = 1, auto = true, pierce = 0, zoom = 1.25f, range = 80 },
                skillName = "修复哨塔", skillCd = 20, skillDur = 12, skillDesc = "部署哨塔 12 秒：每秒为 6 米内队友回复 8 生命，并电击附近敌人。",
                passiveName = "电弧连锁", passiveDesc = "命中有 20% 几率弹射到 2 个附近敌人；救援队友速度 ×2。" },
            new CharDef { id = 4, name = "凯恩-死线", title = "神枪手", color = Hex(0xff4d4d), hp = 105, speed = 7.9f, armor = 0,
                blurb = "一把沙漠之鹰走天下。专挑残血，见一个点一个。",
                gun = new GunDef { name = "KN-50「沙漠之鹰」", kind = GunKind.Deagle, dmg = 42, rate = 3.2f, mag = 8, reload = 1.4f, spread = 0.007f, pellets = 1, auto = false, pierce = 1, zoom = 1.5f, range = 160 },
                skillName = "死神点名", skillCd = 13, skillDesc = "锁定前方视野内最多 6 个敌人，瞬间各补一枪必定爆头的子弹（伤害 ×3），并立即装满弹匣。",
                passiveName = "斩杀", passiveDesc = "对生命低于 30% 的敌人伤害 +40%；击杀后 2 秒内射速 +30%。" },
        };

        public static Stats BaseStats(int cid)
        {
            var c = Chars[cid];
            return new Stats
            {
                maxHp = c.hp, headMul = cid == C.Sniper ? 2.5f : 2, pierce = c.gun.pierce, armor = c.armor,
                chain = cid == C.Engineer ? 0.2f : 0, killRate = cid == C.Gunslinger ? 0.3f : 0, lowHpExec = cid == C.Gunslinger ? 0.3f : 0,
            };
        }

        // 根据已获得的强化重新计算属性（客户端用来显示，服务器用来结算）
        public static Stats StatsFor(int cid, List<int> ups)
        {
            var s = BaseStats(cid);
            foreach (var u in ups) { if (u >= 0 && u < Upgrades.Count) Upgrades[u].apply(s); }
            // 流派等级加成
            foreach (var tb in TagBonuses)
            {
                int n = TagCount(ups, tb.tag);
                for (int i = 0; i < tb.at.Length; i++) if (n >= tb.at[i]) tb.apply[i](s);
            }
            if (s.leechShare > 0) { s.regen = 0; s.pickupHeal = 0; } // 鲜血君主的代价，不会被之后的强化覆盖
            // 叠了很多「代价」卡时不让倍率掉到 0 / 负数（技能、哨塔等所有地方统一生效）
            s.dmgMul = Mathf.Max(0.2f, s.dmgMul); s.rateMul = Mathf.Max(0.3f, s.rateMul); s.magMul = Mathf.Max(0.3f, s.magMul); s.speedMul = Mathf.Max(0.5f, s.speedMul);
            s.crit = Mathf.Max(0, s.crit);
            return s;
        }

        public static readonly List<UpgradeDef> Upgrades = new List<UpgradeDef>
        {
            new UpgradeDef("dmg", "高爆弹头", 1, 8, "伤害 +15%", s => s.dmgMul += 0.15f).T("火力"),
            new UpgradeDef("rate", "扳机弹簧", 1, 6, "射速 +12%", s => s.rateMul += 0.12f).T("攻速"),
            new UpgradeDef("mag", "扩容弹匣", 1, 4, "弹匣容量 +35%", s => s.magMul += 0.35f).T("攻速"),
            new UpgradeDef("reload", "快手换弹", 1, 4, "换弹时间 -20%", s => s.reloadMul *= 0.8f).T("攻速"),
            new UpgradeDef("hp", "强化体质", 1, 8, "最大生命 +25", s => s.maxHp += 25).T("坦克"),
            new UpgradeDef("speed", "轻量化护甲", 1, 4, "移动速度 +8%", s => s.speedMul += 0.08f).T("机动"),
            new UpgradeDef("regen", "纳米再生", 1, 5, "每秒回复 1.5 生命", s => s.regen += 1.5f).T("回血"),
            new UpgradeDef("crit", "精准校准", 1, 6, "暴击率 +8%", s => s.crit += 0.08f).T("火力"),
            new UpgradeDef("medic", "急救知识", 1, 3, "拾取血球的回复量 +50%", s => s.pickupHeal += 0.5f).T("回血"),
            new UpgradeDef("magnet", "回收磁铁", 1, 3, "拾取血球范围 ×1.6，敌人掉落血球几率 +4%", s => { s.pickupRange *= 1.6f; s.dropBonus += 0.04f; }).T("回血"),
            new UpgradeDef("spring", "弹跳靴", 1, 2, "跳跃高度 +20%，冲刺冷却 -15%", s => { s.jumpMul += 0.2f; s.dashCdMul *= 0.85f; }).T("机动"),
            new UpgradeDef("skillheal", "肾上腺素", 1, 3, "每次释放技能回复 20 生命", s => s.skillHeal += 20).T("回血"),
            new UpgradeDef("heavy", "重型弹头", 1, 4, "伤害 +10%，暴击率 +3%", s => { s.dmgMul += 0.1f; s.crit += 0.03f; }).T("火力"),
            new UpgradeDef("leech", "吸血弹", 2, 4, "造成伤害的 4% 转化为生命", s => s.lifesteal += 0.04f).T("吸血"),
            new UpgradeDef("pierce", "穿甲弹", 2, 3, "子弹额外穿透 1 个敌人", s => s.pierce += 1).T("火力"),
            new UpgradeDef("critdmg", "致命一击", 2, 4, "暴击伤害 +60%", s => s.critMul += 0.6f).T("火力"),
            new UpgradeDef("cdr", "冷却芯片", 2, 3, "技能冷却 -20%", s => s.skillCdMul *= 0.8f).T("机动"),
            new UpgradeDef("agile", "疾风", 2, 2, "冲刺冷却 -30%，并获得一次额外跳跃", s => { s.dashCdMul *= 0.7f; s.jumps += 1; }).T("机动"),
            new UpgradeDef("burn", "燃烧弹", 2, 3, "命中点燃敌人，3 秒内每秒受到 6 点伤害", s => s.burn += 6).T("元素"),
            new UpgradeDef("shield", "护盾发生器", 2, 3, "每层开始时获得 40 点护盾", s => s.shieldStart += 40).T("坦克"),
            new UpgradeDef("reaper", "收割者", 2, 4, "每次击杀回复 4 生命", s => s.killHeal += 4).T("回血"),
            new UpgradeDef("armor", "复合装甲", 2, 3, "受到的伤害 -8%", s => s.armor = Mathf.Min(0.6f, s.armor + 0.08f)).T("坦克"),
            new UpgradeDef("frost", "冷冻弹", 2, 3, "命中使敌人减速 25%，持续 2 秒（最多 60%）", s => s.slow = Mathf.Min(0.6f, s.slow + 0.25f)).T("元素"),
            new UpgradeDef("scope", "远程瞄准", 2, 3, "距离目标每 5 米，伤害 +3%（最多 +45%）", s => s.distBonus += 0.03f).T("火力"),
            new UpgradeDef("brawl", "贴脸输出", 2, 3, "7 米内的敌人受到伤害 +25%", s => s.closeBonus += 0.25f).T("火力"),
            new UpgradeDef("hunter", "精英猎手", 2, 3, "对精英怪和首领伤害 +30%", s => s.eliteDmg += 0.3f).T("火力"),
            new UpgradeDef("recharge", "护盾回充", 2, 3, "4 秒未受伤后，每秒回复 6 护盾（每层上限 40）", s => s.shieldRegen += 40).T("坦克"),
            new UpgradeDef("survive", "求生本能", 2, 2, "生命低于 35% 时，受到伤害 -25%", s => s.lowHpArmor += 0.25f).T("坦克"),
            new UpgradeDef("banner", "战旗", 2, 3, "你和 12 米内的队友伤害 +10%", s => s.banner += 0.1f).T("团队"),
            new UpgradeDef("headpro", "爆头专家", 2, 3, "爆头倍率 +0.5", s => s.headMul += 0.5f).T("火力"),
            new UpgradeDef("third", "三连击", 2, 2, "每第 3 次命中额外造成 60% 伤害", s => s.everyNth += 0.6f).T("火力"),
            new UpgradeDef("multi", "分裂弹", 3, 3, "每次射击额外发射 1 发子弹（霰弹枪 +3 颗弹丸）", s => s.extraPellets += 1).T("攻速"),
            new UpgradeDef("chain", "静电弹", 3, 3, "命中有 15% 几率弹射闪电到附近敌人", s => s.chain += 0.15f).T("元素"),
            new UpgradeDef("boom", "爆裂弹", 3, 3, "命中有 15% 几率引发小范围爆炸", s => s.explosive += 0.15f).T("元素"),
            new UpgradeDef("berserk", "狂战士", 3, 2, "每损失 10% 生命，伤害 +4%", s => s.berserk += 0.04f).T("火力"),
            new UpgradeDef("thorns", "荆棘装甲", 3, 2, "近战攻击你的敌人受到 40 点反伤", s => s.thorns += 40).T("坦克"),
            new UpgradeDef("luck", "幸运硬币", 3, 2, "之后的强化多给 1 个选项", s => s.extraOffer += 1).T("机动"),
            new UpgradeDef("execute", "处决", 3, 2, "非首领敌人生命低于 12% 时被直接秒杀（叠加到 20%）", s => s.exec = s.exec > 0 ? 0.2f : 0.12f).T("火力"),
            new UpgradeDef("frenzy", "杀戮盛宴", 3, 2, "每次击杀伤害 +3%，持续 5 秒，最多叠 10 层", s => s.frenzy += 0.03f).T("攻速"),
            new UpgradeDef("corpse", "尸爆", 3, 2, "你击杀的敌人会爆炸，造成其最大生命 25% 的范围伤害", s => s.corpseBoom += 0.25f).T("元素"),
            new UpgradeDef("overkill", "溢出伤害", 3, 1, "击杀时多余的伤害转移给最近的敌人", s => s.overkill = true).T("火力"),
            new UpgradeDef("phoenix", "不死鸟", 4, 1, "倒地时立即以 50% 生命复活（每局一次）", s => s.secondLife += 1).T("回血"),
            new UpgradeDef("glass", "玻璃大炮", 4, 1, "伤害 +60%；代价：最大生命 -30%", s => { s.dmgMul += 0.6f; s.maxHp = Mathf.Round(s.maxHp * 0.7f); }).T("火力"),
            new UpgradeDef("infinity", "无尽之刃", 4, 1, "暴击率 +20%，暴击伤害 +100%；代价：非暴击伤害 -25%", s => { s.crit += 0.2f; s.critMul += 1; s.noncritMul *= 0.75f; }).T("火力"),
            new UpgradeDef("bloodpact", "血之契约", 4, 1, "吸血 +12%，击杀回复 +6；代价：最大生命 -20%", s => { s.lifesteal += 0.12f; s.killHeal += 6; s.maxHp = Mathf.Round(s.maxHp * 0.8f); }).T("吸血"),
            new UpgradeDef("timewarp", "时间扭曲", 4, 1, "技能冷却 -50%，冲刺冷却 -40%；代价：最大生命 -15%", s => { s.skillCdMul *= 0.5f; s.dashCdMul *= 0.6f; s.maxHp = Mathf.Round(s.maxHp * 0.85f); }).T("机动"),
            new UpgradeDef("bulletstorm", "弹幕狂潮", 4, 1, "每次射击额外 +2 发子弹，射速 +30%；代价：伤害 -25%", s => { s.extraPellets += 2; s.rateMul += 0.3f; s.dmgMul -= 0.25f; }).T("攻速"),
            new UpgradeDef("titan", "泰坦之心", 4, 1, "最大生命 +150，受到伤害 -15%；代价：移动速度 -15%", s => { s.maxHp += 150; s.armor = Mathf.Min(0.7f, s.armor + 0.15f); s.speedMul -= 0.15f; }).T("坦克"),
            new UpgradeDef("outlaw", "亡命之徒", 4, 1, "伤害 +50%，射速 +15%；代价：受到的伤害 +30%", s => { s.dmgMul += 0.5f; s.rateMul += 0.15f; s.dmgTaken *= 1.3f; }).T("火力"),
            new UpgradeDef("thor", "雷神之锤", 4, 1, "命中有 45% 几率放出连锁闪电，弹射 5 次；代价：射速 -15%", s => { s.chain += 0.45f; s.chainJumps = 5; s.rateMul -= 0.15f; }).T("元素"),
            new UpgradeDef("blackhole", "黑洞弹头", 4, 1, "命中有 35% 几率引发大范围爆炸；代价：弹匣容量 -40%", s => { s.explosive += 0.35f; s.boomR = 2; s.magMul -= 0.4f; }).T("元素"),
            new UpgradeDef("gambler", "赌徒骰子", 4, 1, "每次命中 20% 几率伤害 ×5；代价：15% 几率伤害归零", s => s.gamble = true).T("火力"),
            new UpgradeDef("immortal", "永生者", 4, 1, "每秒回复 4% 最大生命；代价：拾取血球无效", s => { s.immortal = true; s.pickupHeal = 0; }).T("回血"),
            // ---- 流派扩展（通用） ----
            new UpgradeDef("ramp", "枪管预热", 2, 3, "持续射击时射速逐渐提升，每发 +4%（最多叠 10 层，停火 0.6 秒清空）", s => s.rateRamp += 0.04f).T("攻速"),
            new UpgradeDef("lightammo", "轻量弹头", 2, 3, "子弹伤害 -10%，射速 +25%", s => { s.dmgMul -= 0.1f; s.rateMul += 0.25f; }).T("攻速"),
            new UpgradeDef("gatling", "加特林协议", 4, 1, "射速 +80%，弹匣 +50%；代价：子弹伤害 -35%", s => { s.rateMul += 0.8f; s.magMul += 0.5f; s.dmgMul -= 0.35f; }).T("攻速"),
            new UpgradeDef("resonance", "元素共鸣", 2, 3, "对燃烧或减速中的敌人伤害 +20%", s => s.elemBonus += 0.2f).T("元素"),
            new UpgradeDef("elemlord", "元素领主", 4, 1, "燃烧 +8/秒、减速 +25%、闪电几率 +20%，对受元素影响的敌人伤害 +40%；代价：暴击率 -10%", s => { s.burn += 8; s.slow = Mathf.Min(0.7f, s.slow + 0.25f); s.chain += 0.2f; s.elemBonus += 0.4f; s.crit -= 0.1f; }).T("元素"),
            new UpgradeDef("reflect", "尖刺外壳", 2, 3, "受到伤害时，把该伤害的 60% 反弹给攻击者或最近的敌人", s => s.reflect += 0.6f).T("坦克"),
            new UpgradeDef("taunt", "挑衅信标", 2, 1, "敌人优先攻击你；受到伤害 -10%", s => { s.taunt = 1; s.armor = Mathf.Min(0.7f, s.armor + 0.1f); }).T("坦克"),
            new UpgradeDef("giant", "巨人之力", 3, 2, "最大生命 +40；超过 100 的每 10 点最大生命使伤害 +1.5%", s => { s.maxHp += 40; s.hpToDmg += 0.015f; }).T("坦克"),
            new UpgradeDef("juggernaut", "不动堡垒", 4, 1, "反伤 +150%，近战反伤 +80，最大生命 +80；代价：射速 -20%", s => { s.reflect += 1.5f; s.thorns += 80; s.maxHp += 80; s.rateMul -= 0.2f; }).T("坦克"),
            new UpgradeDef("medround", "治疗弹", 2, 3, "你造成伤害的 3% 治疗 15 米内的所有队友（自己也回一半）", s => s.teamHeal += 0.03f).T("回血"),
            new UpgradeDef("overheal", "溢出护盾", 2, 2, "生命满时，多余治疗的 60% 转为护盾（上限 100）", s => s.overShield += 0.6f).T("回血"),
            new UpgradeDef("lifelink", "生命链接", 4, 1, "治疗弹 +8%，溢出治疗全部转为护盾；代价：伤害 -15%", s => { s.teamHeal += 0.08f; s.overShield = Mathf.Max(s.overShield, 1); s.dmgMul -= 0.15f; }).T("回血"),
            new UpgradeDef("fang", "吸血獠牙", 1, 4, "吸血 +3%", s => s.lifesteal += 0.03f).T("吸血"),
            new UpgradeDef("bloodrage", "血怒", 3, 2, "生命低于 50% 时吸血效果 ×2，伤害 +20%", s => { s.lowHpLeech += 1; s.lowHpDmg += 0.2f; }).T("吸血"),
            new UpgradeDef("sanguine", "鲜血君主", 4, 1, "吸血 +15%，吸到的血同时分给 15 米内队友一半；代价：自然回复与血球无效", s => { s.lifesteal += 0.15f; s.leechShare = 0.5f; s.regen = 0; s.pickupHeal = 0; }).T("吸血"),
            // 角色专属
            new UpgradeDef("as_dur", "无尽弹链", 3, 2, "火力全开持续时间 +3 秒", s => s.skillDur += 3, C.Assault).T("爆发"),
            new UpgradeDef("sg_wave", "震荡冲锋", 3, 2, "钢铁冲锋伤害 ×2、范围更大", s => s.chargePower += 1, C.Shotgun).T("冲锋"),
            new UpgradeDef("sn_mag", "幻影弹匣", 3, 2, "幻影狙击强化子弹 +2 发", s => s.phantomShots += 2, C.Sniper).T("猎杀"),
            new UpgradeDef("sn_heal", "幽影吸取", 3, 2, "幻影狙击期间造成伤害的 10% 转化为生命", s => s.phantomHeal += 0.1f, C.Sniper).T("猎杀"),
            new UpgradeDef("en_twin", "超频哨塔", 3, 2, "哨塔持续 +6 秒，治疗与攻击 +50%", s => s.turretBoost += 1, C.Engineer).T("炮台"),
            new UpgradeDef("gs_more", "死神名单", 3, 2, "死神点名多锁定 3 个目标", s => s.markTargets += 3, C.Gunslinger).T("点名"),
            new UpgradeDef("gs_exec", "冷血", 3, 2, "斩杀线再提高 15%，斩杀加成再 +40%", s => { s.lowHpExec += 0.15f; s.lowHpExecMul += 0.4f; }, C.Gunslinger).T("点名"),
            new UpgradeDef("as_ext", "弹链续航", 3, 2, "火力全开期间每次击杀延长 0.4 秒", s => s.asExtend += 0.4f, C.Assault).T("爆发"),
            new UpgradeDef("as_power", "穿甲曳光弹", 3, 2, "火力全开期间伤害 +30%、穿透 +1", s => s.asPower += 0.3f, C.Assault).T("爆发"),
            new UpgradeDef("sg_fort", "移动要塞", 3, 2, "钢铁冲锋后 5 秒内受到伤害 -30%，反伤 ×3", s => s.sgFortress += 1, C.Shotgun).T("冲锋"),
            new UpgradeDef("sg_bash", "护盾猛击", 3, 2, "有护盾时伤害 +25%，冲锋护盾 +40", s => s.shieldDmg += 0.25f, C.Shotgun).T("冲锋"),
            new UpgradeDef("sn_cdr", "猎杀节奏", 3, 2, "爆头击杀减少幻影狙击冷却 1.5 秒", s => s.snHeadCdr += 1.5f, C.Sniper).T("猎杀"),
            new UpgradeDef("en_array", "哨塔阵列", 3, 2, "每次多部署 1 座哨塔（叠满一次放 3 座）", s => s.turretCount += 1, C.Engineer).T("炮台"),
            new UpgradeDef("en_rapid", "高频线圈", 3, 2, "哨塔攻击速度 +60%，攻击与治疗范围 +30%", s => { s.turretRate += 0.6f; s.turretRange += 0.3f; }, C.Engineer).T("炮台"),
            new UpgradeDef("en_storm", "雷暴哨塔", 4, 1, "哨塔攻击必定连锁闪电，持续时间与强度大幅提升；代价：你自己的枪伤害 -20%", s => { s.turretChain = 1; s.turretBoost += 2; s.dmgMul -= 0.2f; }, C.Engineer).T("炮台"),
            new UpgradeDef("en_arc", "连锁闪电", 3, 3, "冲锋枪子弹命中有 25% 几率放出闪电，弹射到 8 米内最多 3 个敌人（每跳 70% 伤害）。可叠加：每张 +25% 几率", s => s.arc += 0.25f, C.Engineer).T("电弧"),
            new UpgradeDef("en_coil", "电弧枪管", 2, 3, "冲锋枪伤害 +8%，连锁闪电几率 +8%", s => { s.dmgMul += 0.08f; s.arc += 0.08f; }, C.Engineer).T("电弧"),
            new UpgradeDef("en_amp", "高压电容", 3, 2, "【进阶·连锁闪电】连锁闪电每跳伤害 +25%（衰减更少），弹射距离 +40%", s => { s.arcDmg += 0.25f; s.arcRange *= 1.4f; }, C.Engineer).T("电弧").Req("en_arc"),
            new UpgradeDef("en_static", "感应线圈", 2, 2, "【进阶·连锁闪电】被连锁闪电击中的敌人减速 30%，持续 1.5 秒", s => s.arcSlow = Mathf.Min(0.6f, s.arcSlow + 0.3f), C.Engineer).T("电弧").Req("en_arc"),
            new UpgradeDef("gs_reset", "收割名单", 3, 2, "死神点名每击杀 1 个敌人返还 1.5 秒冷却", s => s.gsReset += 1.5f, C.Gunslinger).T("点名"),
            new UpgradeDef("gs_rico", "跳弹", 3, 2, "命中后 35% 几率弹射到 10 米内另一个敌人（60% 伤害）", s => s.ricochet += 0.35f, C.Gunslinger).T("点名"),
            // ---- 进阶卡：拿到前置卡后才会出现 ----
            new UpgradeDef("x_exec", "处刑者", 4, 1, "【进阶·致命一击】暴击伤害 +100%，暴击时 25% 几率再暴击一次", s => { s.critMul += 1; s.doubleCrit += 0.25f; }).T("火力").Req("critdmg"),
            new UpgradeDef("x_overclock", "超频扳机", 3, 1, "【进阶·枪管预热】预热上限 +10 层，每层再 +2%", s => { s.rampMax += 10; s.rateRamp += 0.02f; }).T("攻速").Req("ramp"),
            new UpgradeDef("x_spread", "元素扩散", 3, 1, "【进阶·元素共鸣】燃烧中的敌人死亡时，把燃烧传给 6 米内所有敌人；燃烧 +4/秒", s => { s.burnSpread = 1; s.burn += 4; }).T("元素").Req("resonance"),
            new UpgradeDef("x_crown", "荆棘王冠", 3, 1, "【进阶·尖刺外壳】反伤 +100%，最大生命 +40", s => { s.reflect += 1; s.maxHp += 40; }).T("坦克").Req("reflect"),
            new UpgradeDef("x_revive", "群体复苏", 3, 1, "【进阶·治疗弹】治疗弹 +4%，每秒回复 +2", s => { s.teamHeal += 0.04f; s.regen += 2; }).T("回血").Req("medround"),
            new UpgradeDef("x_feast", "血之狂宴", 3, 1, "【进阶·血怒】吸血 +5%，满血时吸到的血全部转为护盾", s => { s.lifesteal += 0.05f; s.overShield = Mathf.Max(1, s.overShield); }).T("吸血").Req("bloodrage"),
            new UpgradeDef("as_inf", "无限火力", 4, 1, "【进阶·弹链续航】火力全开冷却 -40%，持续 +2 秒", s => { s.skillCdMul *= 0.6f; s.skillDur += 2; }, C.Assault).T("爆发").Req("as_ext"),
            new UpgradeDef("sg_quake", "震地冲锋", 4, 1, "【进阶·震荡冲锋】冲锋终点引发大爆炸（80 × 冲锋强度）", s => s.sgQuake = 1, C.Shotgun).T("冲锋").Req("sg_wave"),
            new UpgradeDef("sn_rapid", "影袭连射", 4, 1, "【进阶·猎杀节奏】有幻影子弹时射速 +80%，幻影子弹 +2", s => { s.snPhantomRate += 0.8f; s.phantomShots += 2; }, C.Sniper).T("猎杀").Req("sn_cdr"),
            new UpgradeDef("en_array2", "哨塔军团", 4, 1, "【进阶·哨塔阵列】再多部署 1 座哨塔，同时存在上限 6 → 10 座", s => { s.turretCount += 1; s.turretMax = 10; }, C.Engineer).T("炮台").Req("en_array"),
            new UpgradeDef("en_medic", "治疗矩阵", 3, 1, "【进阶·高频线圈】哨塔治疗 ×2", s => s.turretHeal += 1, C.Engineer).T("炮台").Req("en_rapid"),
            new UpgradeDef("en_overload", "电弧过载", 4, 1, "【进阶·连锁闪电】闪电再弹射 +3 次且伤害不衰减；闪电每击杀 1 个敌人返还 2 发子弹", s => { s.arcJumps += 3; s.arcDmg = Mathf.Max(1, s.arcDmg + 0.3f); s.arcRefund += 2; }, C.Engineer).T("电弧").Req("en_arc"),
            new UpgradeDef("gs_doom", "死亡宣告", 4, 1, "【进阶·死神名单】点名子弹命中后在目标处爆炸（技能伤害的 50%）", s => s.gsBoom = 0.5f, C.Gunslinger).T("点名").Req("gs_more"),
        };

        // ---------- 流派等级：同流派卡攒够一定数量自动解锁 ----------
        public class TagBonus
        {
            public string tag; public int owner = -1; public int[] at; public string[] desc; public Action<Stats>[] apply;
        }
        public static int TagCount(List<int> ups, string tag)
        {
            int n = 0; foreach (var u in ups) if (u >= 0 && u < Upgrades.Count && Upgrades[u].tag == tag) n++; return n;
        }
        static readonly int[] Gen = { 3, 5, 7 }, Exc = { 2, 4, 6 };
        public static readonly TagBonus[] TagBonuses = new TagBonus[]
        {
            new TagBonus { tag = "火力", at = Gen, desc = new[] { "伤害 +5%，暴击率 +5%", "暴击伤害 +50%", "伤害 +20%，爆头倍率 +0.5" },
                apply = new Action<Stats>[] { s => { s.dmgMul += 0.05f; s.crit += 0.05f; }, s => s.critMul += 0.5f, s => { s.dmgMul += 0.2f; s.headMul += 0.5f; } } },
            new TagBonus { tag = "攻速", at = Gen, desc = new[] { "射速 +10%", "换弹 -25%，弹匣 +25%", "射速 +25%，枪管预热每层 +2%" },
                apply = new Action<Stats>[] { s => s.rateMul += 0.1f, s => { s.reloadMul *= 0.75f; s.magMul += 0.25f; }, s => { s.rateMul += 0.25f; s.rateRamp += 0.02f; } } },
            new TagBonus { tag = "元素", at = Gen, desc = new[] { "燃烧 +3/秒，闪电几率 +5%", "对受元素影响的敌人伤害 +20%", "爆炸几率 +10%、范围 +50%，闪电多弹射 2 次" },
                apply = new Action<Stats>[] { s => { s.burn += 3; s.chain += 0.05f; }, s => s.elemBonus += 0.2f, s => { s.explosive += 0.1f; s.boomR += 0.5f; s.chainJumps += 2; } } },
            new TagBonus { tag = "坦克", at = Gen, desc = new[] { "最大生命 +30", "反伤 +50%，受到伤害 -5%", "最大生命 +80，近战反伤 +60" },
                apply = new Action<Stats>[] { s => s.maxHp += 30, s => { s.reflect += 0.5f; s.armor = Mathf.Min(0.75f, s.armor + 0.05f); }, s => { s.maxHp += 80; s.thorns += 60; } } },
            new TagBonus { tag = "回血", at = Gen, desc = new[] { "每秒回复 +1", "治疗弹 +2%", "溢出治疗全部转为护盾，每秒回复 +2" },
                apply = new Action<Stats>[] { s => s.regen += 1, s => s.teamHeal += 0.02f, s => { s.overShield = Mathf.Max(1, s.overShield); s.regen += 2; } } },
            new TagBonus { tag = "吸血", at = Gen, desc = new[] { "吸血 +3%", "残血（<50%）吸血再 ×1.5", "吸血 +5%，吸到的血分 30% 给附近队友" },
                apply = new Action<Stats>[] { s => s.lifesteal += 0.03f, s => s.lowHpLeech += 0.5f, s => { s.lifesteal += 0.05f; s.leechShare = Mathf.Max(0.3f, s.leechShare); } } },
            new TagBonus { tag = "机动", at = Gen, desc = new[] { "移速 +5%", "冲刺冷却 -20%", "技能冷却 -20%" },
                apply = new Action<Stats>[] { s => s.speedMul += 0.05f, s => s.dashCdMul *= 0.8f, s => s.skillCdMul *= 0.8f } },
            new TagBonus { tag = "爆发", owner = C.Assault, at = Exc, desc = new[] { "火力全开持续 +1 秒", "火力全开期间伤害再 +20%", "火力全开冷却 -15%，击杀延长再 +0.3 秒" },
                apply = new Action<Stats>[] { s => s.skillDur += 1, s => s.asPower += 0.2f, s => { s.skillCdMul *= 0.85f; s.asExtend += 0.3f; } } },
            new TagBonus { tag = "冲锋", owner = C.Shotgun, at = Exc, desc = new[] { "冲锋伤害 +30%", "冲锋后获得移动要塞效果（已有则持续时间 +2 秒）", "有护盾时伤害 +20%，受到伤害 -10%" },
                apply = new Action<Stats>[] { s => s.chargePower += 0.3f, s => s.sgFortress += 1, s => { s.shieldDmg += 0.2f; s.armor = Mathf.Min(0.75f, s.armor + 0.1f); } } },
            new TagBonus { tag = "猎杀", owner = C.Sniper, at = Exc, desc = new[] { "幻影子弹 +1 发", "爆头击杀再减 1 秒冷却", "爆头倍率 +1" },
                apply = new Action<Stats>[] { s => s.phantomShots += 1, s => s.snHeadCdr += 1, s => s.headMul += 1 } },
            new TagBonus { tag = "炮台", owner = C.Engineer, at = Exc, desc = new[] { "哨塔攻速 +20%", "每次多部署 1 座哨塔", "哨塔攻击必定连锁闪电，范围 +30%" },
                apply = new Action<Stats>[] { s => s.turretRate += 0.2f, s => s.turretCount += 1, s => { s.turretChain = 1; s.turretRange += 0.3f; } } },
            new TagBonus { tag = "电弧", owner = C.Engineer, at = Exc, desc = new[] { "连锁闪电几率 +10%", "闪电弹射 +1 次，伤害 +15%", "闪电几率 +15%，被闪电击中的敌人受到伤害 +15%" },
                apply = new Action<Stats>[] { s => s.arc += 0.1f, s => { s.arcJumps += 1; s.arcDmg += 0.15f; }, s => { s.arc += 0.15f; s.elemBonus += 0.15f; } } },
            new TagBonus { tag = "点名", owner = C.Gunslinger, at = Exc, desc = new[] { "死神点名多锁定 2 个目标", "点名击杀再返还 1 秒冷却", "跳弹几率 +25%，斩杀线 +10%" },
                apply = new Action<Stats>[] { s => s.markTargets += 2, s => s.gsReset += 1, s => { s.ricochet += 0.25f; s.lowHpExec += 0.1f; } } },
        };
        public static int UpgradeIndex(string id) { for (int i = 0; i < Upgrades.Count; i++) if (Upgrades[i].id == id) return i; return -1; }
        public static TagBonus FindTagBonus(string tag) { foreach (var t in TagBonuses) if (t.tag == tag) return t; return null; }

        public static readonly string[] RarityName = { "", "普通", "稀有", "史诗", "传说" };
        public static readonly Color[] RarityColor = { Color.white, Hex(0xcfd6e4), Hex(0x4da3ff), Hex(0xc46bff), Hex(0xffb23d) };
        public static readonly float[] RarityWeight = { 0, 60, 28, 10, 6 };

        public static readonly EnemyDef[] Enemies = new EnemyDef[]
        {
            new EnemyDef { key = "crawler", name = "裂隙爬行者", hp = 40, spd = 5.0f, r = 0.5f, dmg = 7, range = 1.5f, cd = 1.0f, cost = 1, color = Hex(0xff3d5a), bodyR = 0.45f, bodyH = 0.9f, headY = 1.1f, headR = 0.3f },
            new EnemyDef { key = "spitter", name = "酸液射手", hp = 55, spd = 3.2f, r = 0.55f, dmg = 10, cd = 2.6f, pspd = 16, pref = 13, cost = 1.5f, color = Hex(0x9dff3d), bodyR = 0.5f, bodyH = 1.4f, headY = 1.75f, headR = 0.32f },
            new EnemyDef { key = "bomber", name = "自爆虫", hp = 28, spd = 6.4f, r = 0.45f, dmg = 28, blast = 3.6f, cost = 1, color = Hex(0xffb23d), bodyR = 0.5f, bodyH = 0.8f, headY = 1.0f, headR = 0.28f },
            new EnemyDef { key = "drone", name = "蜂刺无人机", hp = 32, spd = 4.6f, r = 0.45f, dmg = 6, cd = 1.1f, pspd = 22, pref = 10, fly = 3.3f, cost = 1.5f, color = Hex(0x3dd8ff), bodyR = 0.5f, bodyH = 0.5f, headY = 0.25f, headR = 0.3f },
            new EnemyDef { key = "brute", name = "重装蛮兵", hp = 280, spd = 2.6f, r = 1.0f, dmg = 26, range = 2.6f, cd = 1.6f, cost = 4, color = Hex(0xa04dff), bodyR = 0.95f, bodyH = 2.3f, headY = 2.75f, headR = 0.45f },
            new EnemyDef { key = "colossus", name = "裂隙巨像", boss = true, hp = 4300, spd = 3.0f, r = 2.0f, dmg = 35, color = Hex(0xff5a2a), bodyR = 1.9f, bodyH = 4.2f, headY = 5.0f, headR = 0.9f },
            new EnemyDef { key = "queen", name = "虚空蜂后", boss = true, hp = 4000, spd = 4.0f, r = 1.8f, dmg = 14, fly = 6, color = Hex(0x3dd8ff), bodyR = 1.8f, bodyH = 1.6f, headY = 1.2f, headR = 0.8f },
            new EnemyDef { key = "core", name = "终焉核心", boss = true, hp = 6500, spd = 0, r = 2.6f, dmg = 12, fly = 3, color = Hex(0xff3dd0), bodyR = 2.4f, bodyH = 3.2f, headY = 3.6f, headR = 1.0f },
            new EnemyDef { key = "phaser", name = "相位潜行者", hp = 70, spd = 4.2f, r = 0.5f, dmg = 14, range = 1.8f, cd = 1.2f, cost = 2, color = Hex(0xb06cff), bodyR = 0.42f, bodyH = 1.9f, headY = 1.78f, headR = 0.2f },
            new EnemyDef { key = "warden", name = "愈合图腾", hp = 130, spd = 2.4f, r = 0.6f, dmg = 0, cd = 4.5f, pref = 14, cost = 3, color = Hex(0x3dffc8), bodyR = 0.5f, bodyH = 2.1f, headY = 1.95f, headR = 0.28f },
            new EnemyDef { key = "splitter", name = "分裂囊虫", hp = 95, spd = 3.0f, r = 0.75f, dmg = 12, range = 1.9f, cd = 1.3f, cost = 2, color = Hex(0xffb03d), bodyR = 0.7f, bodyH = 1.3f, headY = 0.95f, headR = 0.3f },
        };
        public const int Crawler = 0, Spitter = 1, Bomber = 2, Drone = 3, Brute = 4, Colossus = 5, Queen = 6, Core = 7, Phaser = 8, Warden = 9, Splitter = 10;
        public static int EnemyIndex(string key) { for (int i = 0; i < Enemies.Length; i++) if (Enemies[i].key == key) return i; return 0; }

        public static readonly Theme[] Themes = new Theme[]
        {
            new Theme { name = "霓虹废墟", ground = Hex(0x1b1f2e), grid = Hex(0x2e3a5c), wall = Hex(0x2a3150), accent = Hex(0xff3d8b), fog = Hex(0x0b0d18), light = Hex(0x8aa4ff) },
            new Theme { name = "熔岩工厂", ground = Hex(0x2a1712), grid = Hex(0x5c2e1e), wall = Hex(0x3d2219), accent = Hex(0xff7a1a), fog = Hex(0x180a06), light = Hex(0xffb37a) },
            new Theme { name = "虚空之境", ground = Hex(0x150f26), grid = Hex(0x3b2a6b), wall = Hex(0x261a45), accent = Hex(0x3dffd8), fog = Hex(0x07040f), light = Hex(0xc69bff) },
        };

        // ---------- 可复现随机数（mulberry32） ----------
        public class Rng
        {
            uint a;
            public Rng(int seed) { a = (uint)seed; }
            public float Next()
            {
                unchecked
                {
                    a += 0x6D2B79F5u;
                    uint t = a;
                    t = (t ^ (t >> 15)) * (t | 1u);
                    t ^= t + (t ^ (t >> 7)) * (t | 61u);
                    return (float)((t ^ (t >> 14)) / 4294967296.0);
                }
            }
        }

        public static MapData GenMap(int seed, int floor)
        {
            var R = new Rng(seed);
            var m = new MapData { seed = seed, floor = floor };
            m.act = Mathf.Min(2, (floor - 1) / 5);
            m.theme = Themes[m.act];
            m.boss = BossAt(floor) >= 0;
            float half = m.boss ? 34 : 30 + Mathf.Floor(R.Next() * 8);
            m.half = half;
            var obs = m.obs;
            float T = 2, H = 9;
            obs.Add(new Obstacle { x = 0, z = -half - T / 2, w = half * 2 + T * 2, d = T, h = H, kind = "wall" });
            obs.Add(new Obstacle { x = 0, z = half + T / 2, w = half * 2 + T * 2, d = T, h = H, kind = "wall" });
            obs.Add(new Obstacle { x = -half - T / 2, z = 0, w = T, d = half * 2, h = H, kind = "wall" });
            obs.Add(new Obstacle { x = half + T / 2, z = 0, w = T, d = half * 2, h = H, kind = "wall" });
            Layout(m, R);
            return m;
        }

        // 圆与 AABB 碰撞推出（2D，feetY >= 0 时忽略脚下更低的障碍物）
        public static Vector2 PushOut(float x, float z, float r, List<Obstacle> obs, float feetY = -1)
        {
            for (int iter = 0; iter < 2; iter++)
            {
                foreach (var o in obs)
                {
                    if (feetY >= 0 && feetY >= o.h - 0.05f && !o.Hole) continue;   // 深渊 / 熔岩：不能踩上去
                    float hx = o.w / 2, hz = o.d / 2;
                    float cx = Mathf.Max(o.x - hx, Mathf.Min(x, o.x + hx));
                    float cz = Mathf.Max(o.z - hz, Mathf.Min(z, o.z + hz));
                    float dx = x - cx, dz = z - cz, d2 = dx * dx + dz * dz;
                    if (d2 < r * r)
                    {
                        if (d2 > 1e-8f) { float d = Mathf.Sqrt(d2), p = r - d; x += dx / d * p; z += dz / d * p; }
                        else
                        {
                            float px = hx + r - Mathf.Abs(x - o.x), pz = hz + r - Mathf.Abs(z - o.z);
                            if (px < pz) x += (x - o.x >= 0 ? 1 : -1) * px; else z += (z - o.z >= 0 ? 1 : -1) * pz;
                        }
                    }
                }
            }
            return new Vector2(x, z);
        }

        // 线段是否被（高于 y 的）障碍物挡住
        public static bool SegBlocked(float x1, float z1, float x2, float z2, List<Obstacle> obs, float y = 1.2f)
        {
            float dx = x2 - x1, dz = z2 - z1;
            foreach (var o in obs)
            {
                if (o.h < y) continue;
                float t0 = 0, t1 = 1, hx = o.w / 2, hz = o.d / 2;
                // 站在高台上的人不会被脚下的高台挡住视线
                if ((Mathf.Abs(x1 - o.x) < hx && Mathf.Abs(z1 - o.z) < hz) || (Mathf.Abs(x2 - o.x) < hx && Mathf.Abs(z2 - o.z) < hz)) continue;
                if (Clip(-dx, x1 - (o.x - hx), ref t0, ref t1) && Clip(dx, (o.x + hx) - x1, ref t0, ref t1) &&
                    Clip(-dz, z1 - (o.z - hz), ref t0, ref t1) && Clip(dz, (o.z + hz) - z1, ref t0, ref t1))
                {
                    if (t0 <= t1) return true;
                }
            }
            return false;
        }
        static bool Clip(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-9f) return q >= 0;
            float t = q / p;
            if (p < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }

        public static bool InsideObstacle(float x, float z, float y, List<Obstacle> obs, float pad = 0)
        {
            foreach (var o in obs)
            {
                if (o.Hole) { if (pad <= 0) continue; }   // 子弹飞过深渊；出生 / 寻路（带 pad）要避开
                else if (y > o.h) continue;
                if (Mathf.Abs(x - o.x) < o.w / 2 + pad && Mathf.Abs(z - o.z) < o.d / 2 + pad) return true;
            }
            return false;
        }
    }
}
