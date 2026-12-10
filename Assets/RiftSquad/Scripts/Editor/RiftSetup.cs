// 裂隙小队 · 编辑器自动配置：打开工程时自动执行一次（只改必要的设置）
// 1) 生成 Resources/RiftLit 材质，保证打包后 Standard/URP Lit 着色器和发光变体不被剔除
// 2) 保留线性雾的着色器变体（游戏运行时才开雾，自动剔除会把它去掉）
// 3) 如果工程只开了新输入系统，切换为「Both」，否则 Input.GetKey 会报错
// 4) 构建列表为空时，把当前场景保存并加入构建列表
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RiftSquad.EditorTools
{
    [InitializeOnLoad]
    public static class RiftSetup
    {
        const string MatDir = "Assets/RiftSquad/Resources";
        const string MatPath = MatDir + "/RiftLit.mat";

        static RiftSetup()
        {
            if (SessionState.GetBool("RiftSetupDone", false)) return;
            SessionState.SetBool("RiftSetupDone", true);
            EditorApplication.delayCall += Run;
        }

        [MenuItem("裂隙小队/重新执行自动配置")]
        public static void Run()
        {
            try { EnsureMaterial(); } catch (System.Exception e) { Debug.LogWarning("[裂隙小队] 创建材质失败：" + e.Message); }
            try { KeepFog(); } catch (System.Exception e) { Debug.LogWarning("[裂隙小队] 设置雾效变体失败：" + e.Message); }
            try { EnsureInput(); } catch (System.Exception e) { Debug.LogWarning("[裂隙小队] 检查输入设置失败：" + e.Message); }
            try { EnsureScene(); } catch (System.Exception e) { Debug.LogWarning("[裂隙小队] 设置构建场景失败：" + e.Message); }
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
        }

        static void EnsureMaterial()
        {
            bool srp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
            var want = srp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (want == null) want = Shader.Find("Standard");
            if (want == null) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m != null && m.shader == want) return;
            if (!Directory.Exists(MatDir)) { Directory.CreateDirectory(MatDir); AssetDatabase.Refresh(); }
            if (m == null) { m = new Material(want); AssetDatabase.CreateAsset(m, MatPath); }
            else m.shader = want;
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            Debug.Log("[裂隙小队] 已生成材质 " + MatPath + "（着色器：" + want.name + "）");
        }

        static void KeepFog()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var strip = so.FindProperty("m_FogStripping");
            var lin = so.FindProperty("m_FogKeepLinear");
            if (strip == null || lin == null) return;
            if (strip.intValue == 1 && lin.boolValue) return;
            strip.intValue = 1; lin.boolValue = true;
            var ex = so.FindProperty("m_FogKeepExp"); if (ex != null) ex.boolValue = true;
            var ex2 = so.FindProperty("m_FogKeepExp2"); if (ex2 != null) ex2.boolValue = true;
            so.ApplyModifiedProperties();
        }

        static void EnsureInput()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var p = so.FindProperty("activeInputHandler");
            if (p == null || p.intValue != 1) return; // 0 = 旧输入，2 = 两者都开
            p.intValue = 2;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("裂隙小队",
                "本游戏使用 Unity 的旧输入管理器（Input Manager）。\n已把 Project Settings > Player > Active Input Handling 改为「Both」。\n\n请重启 Unity 编辑器后再按 Play。", "知道了");
        }

        static void EnsureScene()
        {
            if (EditorBuildSettings.scenes.Length > 0) return;
            var scene = EditorSceneManager.GetActiveScene();
            string path = scene.path;
            if (string.IsNullOrEmpty(path))
            {
                if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
                path = "Assets/Scenes/Main.unity";
                if (!EditorSceneManager.SaveScene(scene, path)) return;
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
            Debug.Log("[裂隙小队] 已把场景 " + path + " 加入构建列表");
        }
    }
}
