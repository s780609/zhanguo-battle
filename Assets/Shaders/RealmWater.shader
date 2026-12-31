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
                float h = lerp(RHigh(clamp(p, 0, size)), -4, smoothstep(0, -1, out1)), deep = clamp(-h, 0, 4), px = distance(w, REye()) * .0011, k = clamp(1 - px * 1.1, .05, 1), t = _RSize.w * .25;
                float a = RN(p * .9 + float2(4 - t, 4)) + RN(p * 2.3 + float2(-t * 1.7, t * .4)) * .6 * k, b = RN(p * .9 + float2(31, 31 - t)) + RN(p * 2.3 + float2(17 + t, 17)) * .6 * k;
                float3 n = normalize(float3((a - .8) * .10 * k, 1, (b - .8) * .10 * k)), v = normalize(REye() - w), r = reflect(-v, n);
                float glance = .03 + .97 * pow(1 - max(dot(n, v), 0), 5), sun = max(dot(r, _RSun.xyz), 0);
                float3 body = lerp(float3(.10, .145, .12), float3(.018, .070, .100), smoothstep(.2, 2.6, deep)) * 1.4;
                float3 sky = lerp(float3(.55, .66, .78), float3(.95, .80, .58), pow(sun, 4) * .7);
                float3 c = lerp(body, sky, glance) + pow(sun, 220) * .8 * k * float3(1, .85, .6);
                c += smoothstep(.12, 0, deep) * smoothstep(.45, .7, RN(p * 1.7 + float2(t * .6, 0)) + .2) * .05;
                return fixed4(RTone(RHaze(c, w)), saturate(max(clamp(.25 + deep * 1.1, 0, .97) * smoothstep(-.02, .06, deep), smoothstep(0, -1, out1))));
            }
            ENDCG
        }
    }
}
