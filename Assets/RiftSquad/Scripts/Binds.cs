// 裂隙小队 · 键位：所有操作都走这里，支持改键（存进本地存档），HUD 提示也读这里。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public enum Act { Forward, Back, Left, Right, Jump, Dash, Reload, Skill, Fire, Aim, Revive, Inspect, Slot1, Slot2, Slot3, Score, Crouch, Skill2, Buy }

    public static class Binds
    {
        public static readonly Act[] Order = { Act.Forward, Act.Back, Act.Left, Act.Right, Act.Jump, Act.Crouch, Act.Dash, Act.Fire, Act.Aim, Act.Reload, Act.Skill, Act.Skill2, Act.Buy, Act.Revive, Act.Inspect, Act.Slot1, Act.Slot3, Act.Slot2, Act.Score };
        public static string Label(Act a)
        {
            switch (a)
            {
                case Act.Forward: return "前进"; case Act.Back: return "后退"; case Act.Left: return "左移"; case Act.Right: return "右移";
                case Act.Jump: return "跳跃"; case Act.Dash: return "冲刺（PVP：静步走）"; case Act.Reload: return "换弹"; case Act.Skill: return "技能 / 投掷物（PVP）";
                case Act.Skill2: return "签名技能（PVP）"; case Act.Buy: return "购买菜单（PVP）";
                case Act.Fire: return "开火 / 轻击"; case Act.Aim: return "瞄准 / 重击"; case Act.Revive: return "救援队友（按住）"; case Act.Inspect: return "检视武器";
                case Act.Slot1: return "主武器"; case Act.Slot2: return "近战刀"; case Act.Slot3: return "副武器（PVP 手枪）"; case Act.Crouch: return "蹲下"; default: return "计分板";
            }
        }
        static KeyCode Default(Act a)
        {
            switch (a)
            {
                case Act.Forward: return KeyCode.W; case Act.Back: return KeyCode.S; case Act.Left: return KeyCode.A; case Act.Right: return KeyCode.D;
                case Act.Jump: return KeyCode.Space; case Act.Dash: return KeyCode.LeftShift; case Act.Reload: return KeyCode.R; case Act.Skill: return KeyCode.Q;
                case Act.Fire: return KeyCode.Mouse0; case Act.Aim: return KeyCode.Mouse1; case Act.Revive: return KeyCode.F; case Act.Inspect: return KeyCode.F;
                case Act.Slot1: return KeyCode.Alpha1; case Act.Slot2: return KeyCode.Alpha3; case Act.Slot3: return KeyCode.Alpha2; case Act.Crouch: return KeyCode.LeftControl;
                case Act.Skill2: return KeyCode.E; case Act.Buy: return KeyCode.B; default: return KeyCode.Tab;
            }
        }
        static Dictionary<Act, KeyCode> map;
        static void Ensure()
        {
            if (map != null) return;
            map = new Dictionary<Act, KeyCode>();
            foreach (Act a in System.Enum.GetValues(typeof(Act))) map[a] = Default(a);
            Save.Load();
            for (int i = 0; i < Save.D.bindKeys.Count && i < Save.D.bindVals.Count; i++)
            {
                try { var a = (Act)System.Enum.Parse(typeof(Act), Save.D.bindKeys[i]); map[a] = (KeyCode)Save.D.bindVals[i]; } catch { }
            }
            // 旧版默认「2 = 刀、3 = 空槽」→ 新版「3 = 刀、2 = 空槽」（只迁移一次，玩家自己改过的不动）
            if (!PlayerPrefs.HasKey("rift_binds_v2"))
            {
                PlayerPrefs.SetInt("rift_binds_v2", 1);
                if (map[Act.Slot2] == KeyCode.Alpha2 && map[Act.Slot3] == KeyCode.Alpha3)
                {
                    map[Act.Slot2] = KeyCode.Alpha3; map[Act.Slot3] = KeyCode.Alpha2;
                    if (Save.D.bindKeys.Count > 0) { Save.D.bindKeys.Clear(); Save.D.bindVals.Clear(); foreach (var kv in map) { Save.D.bindKeys.Add(kv.Key.ToString()); Save.D.bindVals.Add((int)kv.Value); } Save.Write(); }
                }
            }
        }
        public static KeyCode Key(Act a) { Ensure(); return map[a]; }
        public static void Set(Act a, KeyCode k)
        {
            Ensure(); map[a] = k;
            Save.D.bindKeys.Clear(); Save.D.bindVals.Clear();
            foreach (var kv in map) { Save.D.bindKeys.Add(kv.Key.ToString()); Save.D.bindVals.Add((int)kv.Value); }
            Save.Write();
        }
        public static void ResetAll()
        {
            map = null; Save.Load(); Save.D.bindKeys.Clear(); Save.D.bindVals.Clear(); Save.Write(); Ensure();
        }
        public static bool Held(Act a) { var k = Key(a); return Input.GetKey(k) || (a == Act.Dash && k == KeyCode.LeftShift && Input.GetKey(KeyCode.RightShift)); }
        public static bool Down(Act a) { var k = Key(a); return Input.GetKeyDown(k) || (a == Act.Dash && k == KeyCode.LeftShift && Input.GetKeyDown(KeyCode.RightShift)); }
        public static bool Up(Act a) { return Input.GetKeyUp(Key(a)); }
        // 蹲下方式：按住（默认）/ 切换
        public static bool EnemyOutline { get { return PlayerPrefs.GetInt("rift_outline", 1) == 1; } set { PlayerPrefs.SetInt("rift_outline", value ? 1 : 0); } }
        public static bool CrouchToggle { get { return PlayerPrefs.GetInt("rift_crouch_toggle", 0) == 1; } set { PlayerPrefs.SetInt("rift_crouch_toggle", value ? 1 : 0); } }
        public static string Name(Act a) { return KeyName(Key(a)); }
        public static string KeyName(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.Mouse0: return "左键"; case KeyCode.Mouse1: return "右键"; case KeyCode.Mouse2: return "中键";
                case KeyCode.Mouse3: return "侧键1"; case KeyCode.Mouse4: return "侧键2";
                case KeyCode.LeftShift: return "Shift"; case KeyCode.RightShift: return "右Shift"; case KeyCode.LeftControl: return "Ctrl"; case KeyCode.LeftAlt: return "Alt";
                case KeyCode.Space: return "空格"; case KeyCode.Tab: return "Tab"; case KeyCode.CapsLock: return "Caps";
                default:
                    var s = k.ToString();
                    if (s.StartsWith("Alpha")) return s.Substring(5);
                    if (s.StartsWith("Keypad")) return "小键盘" + s.Substring(6);
                    return s;
            }
        }
        // 改键时捕获下一个按键（Esc 取消）
        public static bool Capture(out KeyCode k)
        {
            k = KeyCode.None;
            if (!Input.anyKeyDown) return false;
            foreach (KeyCode c in System.Enum.GetValues(typeof(KeyCode)))
            {
                if ((int)c >= (int)KeyCode.JoystickButton0) continue;
                if (c == KeyCode.None) continue;
                if (Input.GetKeyDown(c)) { k = c; return true; }
            }
            return false;
        }
    }
    // 舒适度 / 防晕设置（存 PlayerPrefs）。晕 3D 主要来自：视野角太小、镜头晃动 / 侧倾、屏幕震动、FOV 忽大忽小、帧率不稳。
    // 取值和依据见 docs/research.md「防晕」一节。
    public static class Comfort
    {
        public const float DefFov = 90, DefBob = 0.5f, DefShake = 0.6f, DefSway = 0.7f, DefFovFx = 0.5f, DefTilt = 0.4f, DefBlur = 0.35f;
        static float F(string k, float d) { return PlayerPrefs.GetFloat(k, d); }
        public static float Bob { get { return F("rift_cf_bob", DefBob); } set { PlayerPrefs.SetFloat("rift_cf_bob", Mathf.Clamp01(value)); } }        // 走路镜头起伏 + 落地下沉
        public static float Shake { get { return F("rift_cf_shake", DefShake); } set { PlayerPrefs.SetFloat("rift_cf_shake", Mathf.Clamp01(value)); } }  // 受击 / 爆炸 / 开火屏幕震动
        public static float Sway { get { return F("rift_cf_sway", DefSway); } set { PlayerPrefs.SetFloat("rift_cf_sway", Mathf.Clamp01(value)); } }     // 武器摆动
        public static float FovFx { get { return F("rift_cf_fovfx", DefFovFx); } set { PlayerPrefs.SetFloat("rift_cf_fovfx", Mathf.Clamp01(value)); } } // 冲刺 / 霰弹枪开火的 FOV 变化
        public static float Tilt { get { return F("rift_cf_tilt", DefTilt); } set { PlayerPrefs.SetFloat("rift_cf_tilt", Mathf.Clamp01(value)); } }     // 冲刺 / 横移时镜头侧倾
        public static bool Dot { get { return PlayerPrefs.GetInt("rift_cf_dot", 0) == 1; } set { PlayerPrefs.SetInt("rift_cf_dot", value ? 1 : 0); } }  // 屏幕中心点常驻
        public static bool Blur { get { return PlayerPrefs.GetInt("rift_cf_blur", 1) == 1; } set { PlayerPrefs.SetInt("rift_cf_blur", value ? 1 : 0); } }
        public static float BlurAmt { get { return F("rift_cf_bluramt", DefBlur); } set { PlayerPrefs.SetFloat("rift_cf_bluramt", Mathf.Clamp01(value)); } }
        // 「防晕预设」一键套用；返回建议的 FOV
        public static float ApplyPreset()
        {
            Bob = 0.15f; Shake = 0.25f; Sway = 0.35f; FovFx = 0; Tilt = 0; Dot = true; Blur = true; BlurAmt = 0.35f;
            return 95;
        }
        public static void ResetDefaults()
        {
            Bob = DefBob; Shake = DefShake; Sway = DefSway; FovFx = DefFovFx; Tilt = DefTilt; Dot = false; Blur = true; BlurAmt = DefBlur;
        }
    }
}
