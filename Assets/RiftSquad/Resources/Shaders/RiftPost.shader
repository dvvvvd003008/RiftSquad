// 裂隙小队 · 后处理：Bloom + ACES 色调映射 + 调色 + 暗角 + 色差 + 颗粒
Shader "Hidden/RiftSquad/Post"
{
    Properties { _MainTex ("Tex", 2D) = "white" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _BloomTex; sampler2D _SrcTex;
    float4 _Threshold; // x 阈值, y 膝部, z 钳制
    float _BloomIntensity, _Exposure, _Saturation, _Contrast, _Vignette, _Chroma, _Grain, _Desat, _Time2;
    float4 _Tint, _Lift, _HurtColor; float _Hurt;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    half3 Prefilter(half3 c)
    {
        half br = max(c.r, max(c.g, c.b));
        half soft = br - _Threshold.x + _Threshold.y;
        soft = clamp(soft, 0, 2 * _Threshold.y);
        soft = soft * soft / (4 * _Threshold.y + 1e-4);
        half contrib = max(soft, br - _Threshold.x) / max(br, 1e-4);
        return min(c * contrib, _Threshold.z);
    }
    half3 Box4(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        half3 s = tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb;
        return s * 0.25;
    }
    half3 ACES(half3 x)
    {
        const half a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
        return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
    }
    float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        // 0 预过滤 + 降采样
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Prefilter(Box4(i.uv, 1)), 1); }
            ENDCG }
        // 1 降采样
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Box4(i.uv, 1), 1); }
            ENDCG }
        // 2 升采样（叠加）
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Box4(i.uv, 0.5), 1); }
            ENDCG }
        // 3 合成
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 dc = uv - 0.5;
                float r2 = dot(dc, dc);
                half3 col;
                float ca = _Chroma * r2;
                if (ca > 0.0001)
                {
                    col.r = tex2D(_MainTex, uv - dc * ca).r;
                    col.g = tex2D(_MainTex, uv).g;
                    col.b = tex2D(_MainTex, uv + dc * ca).b;
                }
                else col = tex2D(_MainTex, uv).rgb;
                half3 bloom = tex2D(_BloomTex, uv).rgb;
                col += bloom * _BloomIntensity;
                col *= _Exposure * _Tint.rgb;
                col = ACES(col);
                // 对比度（在近似对数域）与饱和度
                col = saturate((col - 0.5) * _Contrast + 0.5 + _Lift.rgb);
                half l = dot(col, half3(0.2126, 0.7152, 0.0722));
                col = lerp(l.xxx, col, _Saturation * (1 - _Desat));
                // 暗角
                float v = saturate(1 - r2 * _Vignette * 2.2);
                col *= v * v * (3 - 2 * v);
                // 受伤边缘红晕
                col = lerp(col, _HurtColor.rgb, saturate(_Hurt * smoothstep(0.12, 0.5, r2)));
                // 颗粒
                col += (Hash(uv * 1000 + _Time2) - 0.5) * _Grain;
                return half4(col, 1);
            }
            ENDCG }
    }
}
