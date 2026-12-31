// 河水。頂點顏色的 a 記水深：255 是岸邊，越小越深，0 是 2 公尺（FieldArt.Deepest）。水往東流。
Shader "Zhanguo/Water"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Zhanguo.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 world : TEXCOORD0;      // w 是水深
                float2 reach : TEXCOORD1;        // x 是霧，y 是離鏡頭的深度
            };

            v2f vert(appdata v)
            {
                v2f o;
                float deep = (1 - v.color.a) * 2, x = v.vertex.x, z = -v.vertex.z;
                v.vertex.y += saturate(deep) * (sin(x * .3 - _ZgTime * 1.2) * .035 + sin(z * .7 + x * .11 + _ZgTime * .8) * .025);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = float4(mul(unity_ObjectToWorld, v.vertex).xyz, deep);
                o.reach = float2(ZgFogAt(o.pos), o.pos.w);
                return o;
            }

            // 兩層順流而下、速度不同的水波
            float Ripple(float2 p)
            {
                float t = _ZgTime;
                return ZgNoise(float2(p.x * .55 - t * .75, p.y * 1.3)) * .6 + ZgNoise(float2(p.x * 1.4 - t * 1.5 + 9, p.y * 2.6 + t * .2)) * .4;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.world.xz;
                float deep = max(0, i.world.w), close = 1 - smoothstep(50, 190, i.reach.y);
                float h = Ripple(p), dx = Ripple(p + float2(.22, 0)) - h, dz = Ripple(p + float2(0, .22)) - h;
                float3 n = normalize(float3(-dx * 1.1 * close, 1, -dz * 1.1 * close)), eye = normalize(_WorldSpaceCameraPos - i.world.xyz);

                float3 day = saturate(_ZgSky.rgb * .55 + _ZgSunColor.rgb * _ZgSun.y * .5);
                float3 body = lerp(float3(.46, .66, .60), float3(.16, .39, .45), smoothstep(.15, 1.5, deep + (ZgNoise(p * .33) - .5) * .9 * smoothstep(.1, .5, deep))) * (.94 + (h - .5) * .5) * day;
                float gleam = pow(1 - saturate(dot(n, eye)), 3.2);
                float3 c = lerp(body, _ZgFog.rgb * 1.02, .08 + gleam * .62);
                float3 mirror = normalize(eye + _ZgSun.xyz);
                c += _ZgSunColor.rgb * pow(saturate(dot(n, mirror)), 140) * .5 * close;

                // 岸邊一圈會進退的泡沫，淺灘上斷斷續續的白波
                float wash = sin(_ZgTime * .9 + p.x * .35) * .03, froth = ZgNoise(float2(p.x * 2.3 - _ZgTime * .5, p.y * 2.3)), edge = 1 - smoothstep(.05, .24 + wash, deep - (froth - .5) * .16);
                float riffle = smoothstep(.58, .9, ZgNoise(float2(p.x * .9 - _ZgTime * 1.7, p.y * 3.2 + froth))) * smoothstep(.15, .3, deep) * (1 - smoothstep(.45, .8, deep));
                float foam = saturate(edge * (.35 + froth * .75) + riffle * .34 * close);
                c = lerp(c, float3(.93, .96, .93) * saturate(day + .15), foam * .8);

                float a = smoothstep(0, .07, deep) * lerp(.52, .9, smoothstep(.1, 1.1, deep));
                a = max(a, foam * .75 * smoothstep(0, .03, deep));
                return fixed4(lerp(c, _ZgFog.rgb, i.reach.x), a);
            }
            ENDCG
        }
    }
}
