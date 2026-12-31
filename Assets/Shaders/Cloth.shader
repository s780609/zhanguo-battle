// 軍旗和樹上的字板：貼圖、正反面都受光。_Glow 讓背光的旗面不會全黑。
// 軍旗會飄：_Flutter 的 x 是風多大（0 到 1）、y 錯開每面旗、z 是 1 才算軍旗、w 是破的程度；字板全是 0，不動。
Shader "Zhanguo/Cloth"
{
    Properties
    {
        _MainTex ("圖", 2D) = "white" {}
        _Glow ("自發光", Color) = (0, 0, 0, 0)
        _Size ("旗面寬高", Vector) = (1, 1, 0, 0)
        _Flutter ("風", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        CGINCLUDE
        #include "Zhanguo.cginc"

        float4 _Size, _Flutter;

        // uv.x 從旗杆往外，uv.y 由下往上。布掛在杆上：風小就垂下來、皺在一起，風大就拉平、波浪往外跑
        float3 Drape(float2 uv)
        {
            float blow = _Flutter.x, ph = _Flutter.y, t = _ZgTime, s = uv.x * _Size.x, down = (1 - uv.y) * _Size.y;
            float sag = lerp(1.05, .1, smoothstep(.1, .85, blow)) + sin(t * 1.3 + ph) * .05;
            float a = sag * (.55 + .45 * saturate(uv.x)), free = 1 - exp(-s * 2.2);      // free：貼著杆的地方動不了
            float th = s * 4.6 - t * (3.2 + blow * 5) + down * .8 + ph;
            float z = free * (sin(th) * lerp(.13, .1, blow) + sin(th * 1.9 + down * 2.1 + ph) * .045 + sin(down * 5 + ph + t * .6) * lerp(.07, .015, blow));
            float x = s * cos(a) * lerp(.72, .97, blow);
            return float3(x, -down - s * sin(a) + free * sin(th * .7 + 1.3) * .03, z);
        }

        void Fly(inout appdata_base v)
        {
            if (_Flutter.z < .5) return;
            float2 uv = v.texcoord.xy;
            const float e = .02;
            float3 p = Drape(uv), du = Drape(uv + float2(e, 0)) - p, dv = Drape(uv + float2(0, e)) - p;
            v.vertex.xyz = p;
            v.normal = normalize(cross(dv, du));
        }
        ENDCG

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            fixed4 _Glow;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;      // zw 是旗面的位置，看背面時不翻
                float3 ambient : TEXCOORD1;
                float4 sun : TEXCOORD2;      // w 是霧
                SHADOW_COORDS(3)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                Fly(v);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz, n = UnityObjectToWorldNormal(v.normal);
                n *= dot(n, _WorldSpaceCameraPos - world) < 0 ? -1 : 1;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xyxy;
                // 旗子往畫面左邊飄時看到的是背面，字要翻回來
                if (_Flutter.z > .5 && dot(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)), UNITY_MATRIX_V[0].xyz) < 0) o.uv.x = 1 - o.uv.x;
                o.ambient = ZgAmbient(n, world);
                o.sun = float4(ZgSunLight(n), ZgFogAt(o.pos));
                TRANSFER_SHADOW(o)
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float torn = ZgTorn(i.uv.zw, _Flutter.w, _Flutter.y);
                clip(torn);
                float worn = 1 - _Flutter.w * (.22 + .4 * (1 - smoothstep(0, .06, torn)));      // 髒了，破口的邊更深
                float3 c = tex2D(_MainTex, i.uv.xy).rgb * worn * (i.ambient + i.sun.rgb * SHADOW_ATTENUATION(i)) + _Glow.rgb;
                return fixed4(lerp(c, _ZgFog.rgb, i.sun.w), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster

            struct v2f { V2F_SHADOW_CASTER; float2 uv : TEXCOORD1; };

            v2f vert(appdata_base v)
            {
                v2f o;
                Fly(v);
                o.uv = v.texcoord.xy;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target { clip(ZgTorn(i.uv, _Flutter.w, _Flutter.y)); SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
