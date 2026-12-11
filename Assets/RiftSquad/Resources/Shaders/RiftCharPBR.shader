// 裂隙小队 · 高精度角色材质（烘焙的颜色 / 金属光滑度 / 法线贴图）
// 所有 LOD 共用同一套参数，只换贴图；_Boost 在暗地图上把颜色提亮，_Rim 是轮廓补光（看得清剪影）；
// 双面（风衣内侧也画，背面自动翻转法线）；LODGroup 交叉淡入淡出用屏幕抖动，不会突然跳变。
Shader "RiftSquad/CharPBR"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _MetalSmooth ("Metal (R) Smooth (A)", 2D) = "black" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _Boost ("Brightness boost", Float) = 1.5
        _RimColor ("Rim color", Color) = (0.55, 0.6, 0.75, 1)
        _Rim ("Rim strength", Float) = 0.35
        _Lift ("Ambient lift", Float) = 0.06
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma multi_compile _ LOD_FADE_CROSSFADE
        #pragma target 3.0
        sampler2D _MainTex, _MetalSmooth, _BumpMap;
        half _Boost, _Rim, _Lift; fixed4 _RimColor;
        struct Input { float2 uv_MainTex; float3 viewDir; float4 screenPos; float facing : VFACE; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            #ifdef LOD_FADE_CROSSFADE
            UnityApplyDitherCrossFade(IN.screenPos.xy / max(IN.screenPos.w, 1e-4) * _ScreenParams.xy);
            #endif
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            fixed4 ms = tex2D(_MetalSmooth, IN.uv_MainTex);
            o.Albedo = saturate(c.rgb * _Boost);
            o.Metallic = ms.r; o.Smoothness = ms.a;
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            n = (dot(n, n) > 1e-6 && all(n == n)) ? normalize(n) : float3(0, 0, 1);
            if (IN.facing < 0) n.z = -n.z;
            o.Normal = n;
            half rim = 1 - saturate(dot(normalize(IN.viewDir), n));
            o.Emission = min(_RimColor.rgb * (rim * rim * rim) * _Rim + c.rgb * _Lift * _Boost, 1.5);
            o.Smoothness = min(o.Smoothness, 0.82);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
