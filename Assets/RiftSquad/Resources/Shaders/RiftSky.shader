// 裂隙小队 · 程序天空：渐变 + 星云 + 星星 + 地平线辉光 + 天上的裂隙
Shader "RiftSquad/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.02,0.02,0.06,1)
        _Mid ("Mid", Color) = (0.1,0.05,0.2,1)
        _Horizon ("Horizon", Color) = (0.6,0.2,0.5,1)
        _Neb ("Nebula", Color) = (0.5,0.2,0.8,1)
        _Rift ("Rift", Color) = (1,0.3,0.7,1)
        _RiftDir ("Rift Dir", Vector) = (0.3,0.55,0.8,0)
        _Stars ("Stars", Float) = 1
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Top, _Mid, _Horizon, _Neb, _Rift, _RiftDir; float _Stars, _Seed;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }

            float H3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float N3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(H3(i), H3(i + float3(1,0,0)), f.x), lerp(H3(i + float3(0,1,0)), H3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(H3(i + float3(0,0,1)), H3(i + float3(1,0,1)), f.x), lerp(H3(i + float3(0,1,1)), H3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float Fbm(float3 p) { float a = 0.5, s = 0; for (int k = 0; k < 5; k++) { s += a * N3(p); p *= 2.03; a *= 0.5; } return s; }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                float3 col = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(-0.02, 0.25, y));
                col = lerp(col, _Top.rgb, smoothstep(0.2, 0.85, y));
                col = lerp(col, _Horizon.rgb * 0.35, smoothstep(0.0, -0.3, y));
                // 星云
                float n = Fbm(d * 2.2 + _Seed);
                float n2 = Fbm(d * 5.0 - _Seed * 1.7);
                float neb = smoothstep(0.45, 0.85, n) * (0.6 + 0.6 * n2) * smoothstep(-0.05, 0.3, y);
                col += _Neb.rgb * neb * 0.9;
                // 星星
                float3 sp = d * 220;
                float st = H3(floor(sp) + _Seed);
                float star = step(0.9965, st) * smoothstep(0.5, 0.0, length(frac(sp) - 0.5)) * _Stars;
                col += star * (0.6 + 0.8 * H3(floor(sp) + 7.1)) * smoothstep(0.02, 0.2, y) * (1 - neb * 0.5);
                // 地平线辉光
                col += _Horizon.rgb * pow(saturate(1 - abs(y) * 4), 3) * 0.6;
                // 裂隙（天空中一道发光的裂缝）
                float3 rd = normalize(_RiftDir.xyz);
                float3 up = normalize(cross(rd, normalize(float3(1.0, 0.9, 0.15))));
                float3 side = cross(up, rd);
                float u = dot(d, side), w = dot(d, up), fwd = dot(d, rd);
                float wob = (Fbm(float3(u * 6, 0, _Seed)) - 0.5) * 0.08;
                float len = smoothstep(0.32, 0.0, abs(u)) * smoothstep(0.05, 0.3, y);
                float core = exp(-pow(abs(w - wob) * 160, 1.2)) * len * step(0, fwd);
                float halo = exp(-abs(w - wob) * 30) * len * step(0, fwd) * (0.4 + 0.6 * Fbm(d * 9 + _Seed));
                col += _Rift.rgb * (core * 3 + halo * 0.35);
                return half4(col, 1);
            }
            ENDCG
        }
    }
}
