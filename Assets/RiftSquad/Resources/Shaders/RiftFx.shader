// 裂隙小队 · 特效用不受光着色器：支持 HDR 颜色（让泛光生效）、顶点色、贴图、可切换混合模式
Shader "RiftSquad/Fx"
{
    Properties
    {
        _MainTex ("Tex", 2D) = "white" {}
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 1
        [Enum(Off,0,On,1)] _ZW ("ZWrite", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        _Fog ("Fog amount", Float) = 1
        _FogCol ("Fog to fog color", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_Src] [_Dst]
        ZWrite [_ZW]
        Cull [_Cull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float4 _Color; float _Fog, _FogCol;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_FOG_COORDS(1) };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.color = v.color * _Color;
                UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv) * i.color;
                half4 fogged = c;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, fogged, unity_FogColor * _FogCol);
                c.rgb = lerp(c.rgb, fogged.rgb, _Fog);
                return c;
            }
            ENDCG
        }
    }
}
