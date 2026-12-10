// Enemy outline (inverted hull). Depth-tested like normal geometry, so walls hide it: it is not a wallhack.
Shader "RiftSquad/Outline"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1,0.2,0.15,1)
        _Width ("Width (px at 1080p)", Float) = 2.2
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Cull Front
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; float _Width;
            struct a2v { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (a2v v)
            {
                v2f o;
                // Push out from the mesh centre (closed boxes stay closed at the corners), blended with the normal
                float3 dirOS = normalize(normalize(v.vertex.xyz + 1e-5) * 0.6 + v.normal * 0.4);
                float4 c = UnityObjectToClipPos(v.vertex);
                float3 nV = mul((float3x3)UNITY_MATRIX_IT_MV, dirOS);
                float2 off = normalize(mul((float2x2)UNITY_MATRIX_P, nV.xy) + 1e-5);
                // Constant width in pixels regardless of distance
                c.xy += off * _Width * 2.0 / 1080.0 * c.w * float2(_ScreenParams.y / _ScreenParams.x, 1);
                o.pos = c;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
