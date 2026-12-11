// 裂隙小队 · 后处理组件（内置管线 OnRenderImage）：相机动态模糊、泛光、ACES、调色、暗角、受伤色差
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
        Material mat, blurMat;
        readonly RenderTexture[] rts = new RenderTexture[8];
        // 动态模糊（设置里可关 / 调强度）；useMotionBlur = false 的镜头（实验室截图等）不做
        public bool useMotionBlur = true;
        public static int blurFrames;   // QA：实际做了模糊的帧数
        Matrix4x4 prevVP; bool hasPrev; Vector3 prevFwd, prevPos; float cfT = -1; bool cfBlur; float cfAmt;
        Camera cam;

        RenderTexture MotionBlur(RenderTexture src)
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (Time.unscaledTime > cfT) { cfT = Time.unscaledTime + 0.5f; cfBlur = Comfort.Blur; cfAmt = Comfort.BlurAmt; }
            var vp = cam.projectionMatrix * cam.worldToCameraMatrix;
            bool on = useMotionBlur && Application.isPlaying && cfBlur && cfAmt > 0.01f;
            if (on && (cam.depthTextureMode & DepthTextureMode.Depth) == 0) cam.depthTextureMode |= DepthTextureMode.Depth;
            if (!on || !hasPrev) { prevVP = vp; hasPrev = true; prevFwd = cam.transform.forward; prevPos = cam.transform.position; return null; }
            if (blurMat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/RiftMotionBlur");
                if (sh == null || !sh.isSupported) { useMotionBlur = false; return null; }
                blurMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            // 传送 / 复活 / 切镜头：上一帧矩阵和这一帧差太多就不模糊这一帧
            var pv = prevVP; prevVP = vp;
            var fNow = cam.transform.forward; var pNow = cam.transform.position;
            bool jump = Vector3.Angle(fNow, prevFwd) > 40 || (pNow - prevPos).sqrMagnitude > 9;
            prevFwd = fNow; prevPos = pNow;
            if (jump) return null;
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1 / 500f);
            // 快门按 1/60 秒算：帧率高时每帧位移小，乘回去让模糊量在 60–240 帧下差不多；帧率很低时不再加长（低帧率本身就糊）
            float shutter = Mathf.Clamp((1 / 60f) / dt, 0.5f, 2.5f);
            blurMat.SetMatrix("_CamToWorld", cam.cameraToWorldMatrix);
            blurMat.SetMatrix("_PrevVP", pv);
            var P = cam.projectionMatrix;
            blurMat.SetVector("_Proj", new Vector4(1 / P.m00, 1 / P.m11, 0, 0));
            blurMat.SetFloat("_Amount", cfAmt * 1.2f * shutter);
            blurMat.SetFloat("_MaxLen", 0.012f + 0.045f * cfAmt);
            blurMat.SetFloat("_NearMask", 0.75f);
            blurMat.SetFloat("_Samples", cfAmt > 0.6f ? 12 : 8);
            var o = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
            Graphics.Blit(src, o, blurMat, 0);
            blurFrames++;
            return o;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/RiftPost");
                if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); return; }
                mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            var blurred = MotionBlur(src);
            if (blurred != null) src = blurred;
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
            if (blurred != null) RenderTexture.ReleaseTemporary(blurred);
        }
    }
}
