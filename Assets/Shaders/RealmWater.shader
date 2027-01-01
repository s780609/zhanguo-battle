// 大地圖的海和河：一整片平面，水深看地面有多低。
Shader "Zhanguo/RealmWater"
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
            #include "Realm.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.w = float3(vertex.x, 0, -vertex.z);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 w = i.w;
                float2 p = w.xz, size = (_RSize.xy - 1) * _RSize.z;
                float out1 = min(min(p.x, p.y), min(size.x - p.x, size.y - p.y));      // 地圖外面一律是深水，遠處用霧蓋掉
                float h = lerp(RHigh(clamp(p, 0, size)), -4, smoothstep(0, -1, out1)), deep = clamp(-h, 0, 4), px = distance(w, REye()) * .0011, t = _RSize.w * .25;
                // 波紋：四層，往不同方向走，最細的一格一百多公尺；遠了 mip 自己抹平
                float4 a = RWave(p + float2(t, t * .4), .9), b = RWave(float2(p.x * .8 - p.y * .6, p.x * .6 + p.y * .8) - t * .7, 2.3), c = RWave(p + float2(-t, t) * .5, .11), e = RWave(float2(p.x * .6 - p.y * .8, p.x * .8 + p.y * .6) + t * .6, 7.3);
                float2 tilt = (a.rg - .484) * .16 + (b.rg - .484) * .30 + (e.rg - .484) * .55 + (c.rg - .484) * .06;
                float3 v = normalize(REye() - w), n = normalize(float3(tilt.x, 1, tilt.y)), r = reflect(-v, n);
                r.y = abs(r.y);
                float glance = .035 + .8 * pow(1 - saturate(dot(n, v)), 4.5), sun = max(dot(r, _RSun.xyz), 0);
                // 水色：北方的河帶泥沙，越往南越清；海邊混濁，越深越藍
                float sea = smoothstep(.95, 2.2, deep), silt = (1 - smoothstep(.40, .60, RSouth(p))) * (1 - sea);
                float3 body = lerp(lerp(float3(.034, .066, .054), float3(.078, .070, .046), silt), float3(.010, .040, .060), sea) * (.75 + .5 * c.b);
                body = lerp(body, body * float3(1.6, 1.5, 1.25), smoothstep(.5, .1, deep) * (1 - sea));
                // 倒影：沿著反射的方向看看有沒有山擋住天空
                float hide = 0;
                for (float k = 1.0; k < 4.5; k += 1.0) { float far = k * k * 1.3; hide = max(hide, saturate((RHigh(clamp(p + r.xz * far, 0, size)) - r.y * far) * .8)); }
                float3 sky = lerp(lerp(float3(.50, .62, .78), float3(.95, .80, .58), pow(sun, 4) * .7), float3(.10, .13, .09), hide * .8);
                float lit = RCloud(p);
                float3 col = body * (R_SUN * .62 * lit * lerp(tex2D(_RShade, RUv(clamp(p, 0, size))).r, 1, .3) + float3(.30, .38, .50)) + sky * glance * 1.15 + (pow(sun, 10) * .09 + pow(sun, 90) * .16 * saturate(1 - px * 3)) * lit * (1 - hide) * float3(1, .86, .62);
                col = lerp(col, float3(.085, .135, .165), smoothstep(.35, 1.1, px) * .55 * (1 - sea));      // 拉遠了河只剩一條線，帶一點藍才認得出是水
                col += smoothstep(.16, 0, deep) * smoothstep(.50, .62, a.b) * .05 * lit;
                float2 at = p / size;
                float4 own = tex2D(_RBorder, at);
                UNITY_BRANCH
                if (own.a > .9 && deep < .95) col = Realm(col, at, own, px, .12);      // 以河為界；海上不畫
                return fixed4(RTone(RHaze(col, w)), saturate(max(clamp(.35 + deep * 1.6, 0, .985) * smoothstep(-.02, .08, deep), smoothstep(0, -1, out1))));
            }
            ENDCG
        }
    }
}
