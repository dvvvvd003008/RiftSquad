// 裂隙小队 · 后处理组件（内置管线 OnRenderImage）：泛光、ACES、调色、暗角、受伤色差
using UnityEngine;

namespace RiftSquad
{
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        public float bloom = 0.9f, threshold = 1.0f, knee = 0.6f;
        public float exposure = 1.15f, saturation = 1.12f, contrast = 1.06f, vignette = 0.38f, grain = 0.01f;
        public Color tint = Color.white, lift = new Color(0, 0, 0, 0);
        // 由游戏逻辑驱动
        public float hurt, chroma, desat;
        public static float userBright = -1;   // 设置里的「亮度」（存 PlayerPrefs）
        public static float Bright { get { if (userBright < 0) userBright = PlayerPrefs.GetFloat("rift_bright", 1f); return userBright; } set { userBright = Mathf.Clamp(value, 0.6f, 1.8f); PlayerPrefs.SetFloat("rift_bright", userBright); } }
        public Color hurtColor = new Color(0.55f, 0.02f, 0.03f);
        Material mat;
        readonly RenderTexture[] rts = new RenderTexture[8];

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/RiftPost");
                if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); return; }
                mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            var fmt = src.format;
            int w = src.width / 2, h = src.height / 2, n = 0;
            mat.SetVector("_Threshold", new Vector4(threshold, knee, 30, 0));
            for (; n < rts.Length; n++)
            {
                if (w < 6 || h < 6) break;
                rts[n] = RenderTexture.GetTemporary(w, h, 0, fmt);
                rts[n].filterMode = FilterMode.Bilinear;
                Graphics.Blit(n == 0 ? src : rts[n - 1], rts[n], mat, n == 0 ? 0 : 1);
                w /= 2; h /= 2;
            }
            for (int i = n - 2; i >= 0; i--) Graphics.Blit(rts[i + 1], rts[i], mat, 2);
            mat.SetTexture("_BloomTex", n > 0 ? rts[0] : Texture2D.blackTexture);
            mat.SetFloat("_BloomIntensity", bloom / Mathf.Max(1, n * 0.5f));
            mat.SetFloat("_Exposure", exposure * Bright);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Chroma", chroma);
            mat.SetFloat("_Grain", grain);
            mat.SetFloat("_Desat", Mathf.Clamp01(desat));
            mat.SetFloat("_Hurt", Mathf.Clamp01(hurt));
            mat.SetColor("_HurtColor", hurtColor);
            mat.SetFloat("_Time2", Time.realtimeSinceStartup % 100);
            mat.SetColor("_Tint", tint);
            mat.SetColor("_Lift", lift);
            Graphics.Blit(src, dst, mat, 3);
            for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(rts[i]); rts[i] = null; }
        }
    }
}
