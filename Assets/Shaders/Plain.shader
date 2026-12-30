// 不受光的東西：天空、遠山、界線、車轍、河面、腳下圓斑與選取圈、箭、火光。差別都在材質參數，見 ProjectSetup.cs。
Shader "Zhanguo/Plain"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("來源混合", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("目標混合", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 2
        _ZWrite ("寫入深度", Float) = 1
        _Offset ("往鏡頭拉近", Float) = 0
        _Fogged ("受霧影響", Float) = 1
        _Wave ("水面起伏", Float) = 0
        _Alpha ("不透明度", Float) = 1
        _Shape ("0 整片、1 圓或環、2 火光、3 塵土", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Blend [_Src] [_Dst]
            Cull [_Cull]
            ZWrite [_ZWrite]
            Offset [_Offset], [_Offset]

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Zhanguo.cginc"

            float _Fogged, _Wave, _Alpha, _Shape;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 texcoord : TEXCOORD0;      // xy 是 -1 到 1 的位置，z 是環的內徑
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR0;
                float4 uv : TEXCOORD0;      // w 是霧
            };

            v2f vert(appdata v)
            {
                v2f o;
                float x = v.vertex.x, z = -v.vertex.z;
                v.vertex.y += _Wave * (sin(x * .3 + _ZgTime * 1.2) * .05 + sin(z * .7 + x * .11 + _ZgTime * .8) * .04);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = float4(v.texcoord.xyz, _Fogged * ZgFogAt(o.pos));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = i.color;
                c.a *= _Alpha;
                float r = length(i.uv.xy), e = max(fwidth(r), .001);
                if (_Shape > 2.5)
                {
                    // 塵土：中間濃、邊緣散開
                    float k = saturate(1 - r);
                    c.a *= k * k * (3 - 2 * k);
                    c.rgb = lerp(c.rgb, _ZgFog.rgb, i.uv.w);
                    return c;
                }
                if (_Shape > 1.5)
                {
                    // 火光：中心亮黃，往外轉橘、轉暗
                    float3 glow = r < .18 ? lerp(float3(1, .94, .75), float3(.8, .55, .25), r / .18) : r < .5 ? lerp(float3(.8, .55, .25), float3(.2, .086, .03), (r - .18) / .32) : float3(.2, .086, .03) * saturate((1 - r) * 2);
                    return fixed4(glow * c.rgb * c.a, 1);
                }
                if (_Shape > .5)
                    c.a *= saturate((1 - r) / e) * saturate((r - i.uv.z) / e + step(i.uv.z, 0));
                c.rgb = lerp(c.rgb, _ZgFog.rgb, i.uv.w);
                return c;
            }
            ENDCG
        }
    }
}
