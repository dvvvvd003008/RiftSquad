// 裂隙小队 · 近战武器：刀的数值表、皮肤、本地存档（金币 / 已购 / 装备 / 键位）、刀的精细模型。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public class MeleeAtk { public float dmg, interval, reach; public int targets = 1, hits = 1; }
    public class KnifeDef
    {
        public int id; public string name, desc, style; public int price;
        public MeleeAtk light, heavy; public float moveMul = 1.1f; public bool dual, reverse;
    }
    public class SkinDef { public string name; public Color blade, edge, handle, accent; public float metal, smooth, glow; public int price; }

    public static class Knives
    {
        static MeleeAtk A(float d, float i, float r, int t = 1, int h = 1) { return new MeleeAtk { dmg = d, interval = i, reach = r, targets = t, hits = h }; }
        public static readonly KnifeDef[] All =
        {
            new KnifeDef { id = 0, name = "战术匕首", style = "标准制式", desc = "可靠的军用战术匕首。普通的横切与直刺。", price = 0, light = A(40, 0.45f, 2.2f), heavy = A(90, 1.0f, 2.3f), moveMul = 1.1f },
            new KnifeDef { id = 1, name = "蝴蝶刀", style = "花式 · 快", desc = "三段不同方向的连切；重击先甩开刀再直刺。稍快，略短。", price = 700, light = A(36, 0.40f, 2.0f), heavy = A(84, 0.95f, 2.1f), moveMul = 1.12f },
            new KnifeDef { id = 2, name = "太刀", style = "居合 · 长", desc = "拔刀斩，攻击距离最长、可同时斩到多个敌人，但出手慢。", price = 1400, light = A(50, 0.62f, 2.9f, 2), heavy = A(112, 1.25f, 3.1f, 3), moveMul = 1.05f },
            new KnifeDef { id = 3, name = "激光剑", style = "能量 · 中", desc = "能量刃带残光和嗡鸣，可横扫两个目标。", price = 1800, light = A(45, 0.55f, 2.6f, 2), heavy = A(98, 1.1f, 2.7f, 2), moveMul = 1.08f },
            new KnifeDef { id = 4, name = "战斧", style = "重劈 · 慢", desc = "单发伤害最高的过顶重劈，移动稍慢。", price = 1100, light = A(58, 0.72f, 2.4f, 2), heavy = A(135, 1.45f, 2.6f, 3), moveMul = 1.03f },
            new KnifeDef { id = 4 + 1, name = "双刀", style = "连斩 · 双持", desc = "一正一反双持，每次攻击两刀，重击旋身连斩。", price = 1000, light = A(19, 0.42f, 2.0f, 1, 2), heavy = A(42, 1.0f, 2.1f, 2, 2), moveMul = 1.1f, dual = true },
            new KnifeDef { id = 6, name = "反手刀", style = "反握 · 快", desc = "反握快速勾刺，出手快，距离短。", price = 500, light = A(34, 0.37f, 1.9f), heavy = A(80, 0.9f, 2.0f), moveMul = 1.12f, reverse = true },
            new KnifeDef { id = 7, name = "弹簧刀", style = "弹出 · 刺", desc = "拇指一弹刀刃弹出，重击是突进直刺。", price = 450, light = A(37, 0.42f, 2.1f), heavy = A(95, 1.08f, 2.3f), moveMul = 1.1f },
            new KnifeDef { id = 8, name = "爪子刀", style = "勾刃 · 最快", desc = "指环勾刃，转刀勾切，出手最快但距离最短。", price = 900, light = A(32, 0.34f, 1.8f), heavy = A(76, 0.85f, 1.9f), moveMul = 1.14f, reverse = true },
        };
        static Color H(int x) { return GameData.Hex(x); }
        public static readonly SkinDef[] Skins =
        {
            new SkinDef { name = "原厂", blade = H(0x9aa0aa), edge = H(0xbfd6ff), handle = H(0x22252c), accent = H(0x50545e), metal = 0.95f, smooth = 0.8f, glow = 0.0f, price = 0 },
            new SkinDef { name = "黑金", blade = H(0x18191d), edge = H(0xffc24a), handle = H(0x0c0c0e), accent = H(0xd4a23a), metal = 0.9f, smooth = 0.85f, glow = 1.6f, price = 400 },
            new SkinDef { name = "赤焰", blade = H(0x3a1410), edge = H(0xff4a1a), handle = H(0x1a0b0a), accent = H(0xff6a2a), metal = 0.7f, smooth = 0.7f, glow = 3.0f, price = 350 },
            new SkinDef { name = "极光", blade = H(0x8fd0f0), edge = H(0x40e0ff), handle = H(0x10202c), accent = H(0x40e0ff), metal = 0.75f, smooth = 0.9f, glow = 2.4f, price = 350 },
            new SkinDef { name = "霓虹幻彩", blade = H(0x2a1640), edge = H(0xff4adf), handle = H(0x150c22), accent = H(0x9a5aff), metal = 0.8f, smooth = 0.85f, glow = 2.8f, price = 450 },
            new SkinDef { name = "翠鳞", blade = H(0x1f5a48), edge = H(0x3dffb0), handle = H(0x0e1a16), accent = H(0xc9a24a), metal = 0.85f, smooth = 0.8f, glow = 2.2f, price = 500 },
        };
    }

    // ---------------- 本地存档 ----------------
    [System.Serializable]
    public class SaveBlob
    {
        public int coins; public List<string> owned = new List<string>(); public int knife; public List<int> skinOf = new List<int>();
        public List<string> bindKeys = new List<string>(); public List<int> bindVals = new List<int>();
        public int runs; public int lastReward;
    }
    public static class Save
    {
        public static SaveBlob D;
        const string KEY = "rift_save_v1";
        public static void Load()
        {
            if (D != null) return;
            try { D = JsonUtility.FromJson<SaveBlob>(PlayerPrefs.GetString(KEY, "")); } catch { D = null; }
            if (D == null) D = new SaveBlob();
            while (D.skinOf.Count < Knives.All.Length) D.skinOf.Add(0);
            if (!Owns(0, 0)) D.owned.Add("k0");
            D.knife = Mathf.Clamp(D.knife, 0, Knives.All.Length - 1);
            if (!OwnsKnife(D.knife)) D.knife = 0;
        }
        public static void Write() { PlayerPrefs.SetString(KEY, JsonUtility.ToJson(D)); PlayerPrefs.Save(); }
        public static bool OwnsKnife(int k) { Load(); return k == 0 || D.owned.Contains("k" + k); }
        public static bool Owns(int k, int s) { if (D == null) return k == 0 && s == 0; return s == 0 ? (k == 0 || D.owned.Contains("k" + k)) : D.owned.Contains("k" + k + "s" + s); }
        public static int Skin(int k) { Load(); return Mathf.Clamp(D.skinOf[k], 0, Knives.Skins.Length - 1); }
        public static int SkinPrice(int k, int s) { return Knives.Skins[s].price + (s > 0 ? Knives.All[k].price / 10 : 0); }
        public static bool Buy(string id, int price)
        {
            Load(); if (D.owned.Contains(id) || D.coins < price) return false;
            D.coins -= price; D.owned.Add(id); Write(); return true;
        }
        // 一局结束的金币：层数、击杀、首领、通关奖励
        public static int RunReward(int floor, int kills, bool victory)
        {
            int bosses = Mathf.Max(0, (victory ? floor : floor - 1) / 5);
            return Mathf.Max(0, floor * 20 + kills + bosses * 60 + (victory ? 400 : 0));
        }
    }

    // 刀模型上可动画的部件
    public class KnifeParts : MonoBehaviour
    {
        public Transform blade, partA, partB, beam, second, trailTip; public Material glowMat; public int id, skin;
    }
}
