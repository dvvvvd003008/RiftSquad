// 裂隙小队 · 相机动态模糊（只算相机自身运动：用深度重建世界坐标，再用上一帧的 VP 矩阵投影，得到每个像素的屏幕速度）
// 第一人称武器 / 手（离镜头 < _NearMask 米）不模糊，也不会被抹到背景上；HUD 是 OnGUI 画在后处理之后，本来就不受影响。
Shader "Hidden/RiftSquad/MotionBlur"
{
    Properties { _MainTex ("Tex", 2D) = "white" {} }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _CamToWorld, _PrevVP;
            float4 _Proj;            // x = 1/P00, y = 1/P11
            float _Amount, _MaxLen, _NearMask, _Samples;

            float LinDepth(float2 duv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, duv)); }

            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 duv = uv;
                float flip = 1;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) { duv.y = 1 - duv.y; flip = -1; }
                #endif
                fixed4 col = tex2D(_MainTex, uv);
                float lin = LinDepth(duv);
                if (lin < _NearMask) return col;
                lin = min(lin, 400);   // 天空：当成很远的点（只剩旋转带来的模糊）
                // 视空间（OpenGL 约定，镜头看 -z）→ 世界 → 上一帧屏幕
                float2 ndc = duv * 2 - 1;
                float3 vpos = float3(ndc.x * _Proj.x * lin, ndc.y * _Proj.y * lin, -lin);
                float3 wpos = mul(_CamToWorld, float4(vpos, 1)).xyz;
                float4 pc = mul(_PrevVP, float4(wpos, 1));
                if (pc.w <= 0.01) return col;
                float2 puv = pc.xy / pc.w * 0.5 + 0.5;
                float2 vel = (duv - puv) * _Amount;
                float len = length(vel);
                if (len < 0.0006) return col;
                if (len > _MaxLen) vel *= _MaxLen / len;
                vel.y *= flip;
                // 沿速度方向前后各取一半；每像素随机偏移一点，减少分层条纹
                float n = frac(sin(dot(uv * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                float3 acc = col.rgb; float w = 1;
                int S = (int)_Samples;
                for (int k = 0; k < 12; k++)
                {
                    if (k >= S) break;
                    float t = ((k + 0.5 + n) / S) - 0.5;
                    float2 suv = uv + vel * t;
                    float2 sduv = suv;
                    #if UNITY_UV_STARTS_AT_TOP
                    if (_MainTex_TexelSize.y < 0) sduv.y = 1 - sduv.y;
                    #endif
                    if (LinDepth(sduv) < _NearMask) continue;   // 不把手 / 枪抹到背景上
                    acc += tex2D(_MainTex, suv).rgb; w += 1;
                }
                return fixed4(acc / w, col.a);
            }
            ENDCG
        }
    }
}
