// 裂隙小队 · 开发者作弊菜单（F8）：编辑器、开发版，以及 TestBuild = true 的测试版里可用。发正式版时把 TestBuild 改成 false 即可关掉。
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        bool cheatOpen; string cheatMsg = ""; float cheatMsgT;
        const string PRECHEAT = "rift_save_precheat";
        public const bool TestBuild = true;   // 测试版开关：正式版改成 false，F8 菜单就不再出现
        public static bool DevBuild { get { return Application.isEditor || Debug.isDebugBuild || TestBuild; } }

        void TickCheatKey()
        {
            if (!DevBuild || autoMode) return;
            if (Input.GetKeyDown(KeyCode.F8))
            {
                cheatOpen = !cheatOpen;
                if (cheatOpen) Unlock();
                else if (screen == UiScreen.InGame && latest != null && latest.ph != Phase.Lobby && !pauseOpen) Lock();
            }
        }

        void CheatSay(string s) { cheatMsg = s; cheatMsgT = 3; }

        void BackupBeforeCheat()
        {
            Save.Load();
            if (!PlayerPrefs.HasKey(PRECHEAT)) PlayerPrefs.SetString(PRECHEAT, JsonUtility.ToJson(Save.D));
        }

        void DrawCheat()
        {
            if (!cheatOpen || !DevBuild) return;
            Save.Load();
            var r = new Rect(VW - 440, 70, 410, host != null && screen == UiScreen.InGame ? 520 : 410);
            Fill(r, new Color(0.05f, 0.06f, 0.09f, 0.94f)); Fill(new Rect(r.x, r.y, r.width, 3), GameData.Hex(0xff4adf));
            float x = r.x + 20, y = r.y + 14, w = r.width - 40;
            Label(new Rect(x, y, w, 30), "<b>开发者菜单 · 测试版</b>  <color=#8890a4>F8 关闭</color>", sH2); y += 42;
            Label(new Rect(x, y, w, 24), "金币 <b>" + Save.D.coins + "</b>   已拥有 " + Save.D.owned.Count + " 件", sText); y += 34;
            if (Btn(new Rect(x, y, w, 40), "解锁全部武器（刀）+ 全部皮肤", false, true))
            {
                BackupBeforeCheat(); int n = 0;
                for (int k = 0; k < Knives.All.Length; k++)
                {
                    if (k > 0 && !Save.D.owned.Contains("k" + k)) { Save.D.owned.Add("k" + k); n++; }
                    for (int s = 1; s < Knives.Skins.Length; s++) if (!Save.D.owned.Contains("k" + k + "s" + s)) { Save.D.owned.Add("k" + k + "s" + s); n++; }
                }
                Save.Write(); CheatSay("已解锁 " + n + " 件");
            }
            y += 48;
            if (Btn(new Rect(x, y, (w - 10) / 2, 40), "+1000 金币")) { BackupBeforeCheat(); Save.D.coins += 1000; Save.Write(); CheatSay("+1000 金币"); }
            if (Btn(new Rect(x + (w + 10) / 2, y, (w - 10) / 2, 40), "+10000 金币")) { BackupBeforeCheat(); Save.D.coins += 10000; Save.Write(); CheatSay("+10000 金币"); }
            y += 48;
            GUI.enabled = PlayerPrefs.HasKey(PRECHEAT);
            if (Btn(new Rect(x, y, w, 40), "恢复到第一次作弊前的存档"))
            {
                var keepKnife = Save.D.knife;
                Save.D = JsonUtility.FromJson<SaveBlob>(PlayerPrefs.GetString(PRECHEAT)); PlayerPrefs.DeleteKey(PRECHEAT);
                while (Save.D.skinOf.Count < Knives.All.Length) Save.D.skinOf.Add(0);
                for (int k = 0; k < Knives.All.Length; k++) if (!Save.Owns(k, Save.D.skinOf[k])) Save.D.skinOf[k] = 0;
                Save.D.knife = Save.OwnsKnife(keepKnife) ? keepKnife : (Save.OwnsKnife(Save.D.knife) ? Save.D.knife : 0);
                Save.Write(); CheatSay("已恢复");
            }
            GUI.enabled = true;
            y += 52;
            if (host != null && screen == UiScreen.InGame)
            {
                Label(new Rect(x, y, w, 24), "<b>本局（仅主机）</b>", sText); y += 30;
                if (Btn(new Rect(x, y, (w - 10) / 2, 40), Sim.testGod ? "无敌：开" : "无敌：关", false, Sim.testGod)) { Sim.testGod = !Sim.testGod; CheatSay(Sim.testGod ? "无敌已开" : "无敌已关"); }
                if (Btn(new Rect(x + (w + 10) / 2, y, (w - 10) / 2, 40), Pvp ? "PVP +$10000" : "跳到下一层"))
                {
                    if (Pvp) { var sp = host.sim.players.ContainsKey(myId) ? host.sim.players[myId] : null; if (sp != null) { sp.money += 10000; CheatSay("+$10000"); } }
                    else if (latest != null && latest.ph != Phase.Lobby) { JumpFloor(latest.fl + 1); CheatSay("跳层"); }
                }
                y += 48;
            }
            if (cheatMsgT > 0) { cheatMsgT -= Time.unscaledDeltaTime; Label(new Rect(x, r.yMax - 34, w, 24), "<color=#3dffb0>" + cheatMsg + "</color>", sText); }
        }
    }
}
