// 樹和樹影共用：一棵樹十六個位元組（樹根 x、高度、z 向南、亂數），板子的四個角照編號自己算。
#ifndef REALM_TREE_INCLUDED
#define REALM_TREE_INCLUDED

#include "Realm.cginc"

sampler2D _MainTex;
float4 _RTree;      // x 開始縮小、y 完全不見、z 開始變疏、w 最疏的距離（Art/RealmMesh.cs 的 RealmWoods）
StructuredBuffer<float4> _RLeaves;

// 板子的角：x -0.5 到 0.5、y 0 到 1
float2 RCorner(uint id) { uint c = id % 4u; return float2(c < 2u ? -.5 : .5, c == 1u || c == 2u ? 1 : 0); }

// 這棵樹多大、哪一種、葉子怎樣（x 多黃、y 是不是枯樹）
float Grow(float4 t, out float kind, out float2 leaf)
{
    float seed = t.w, far = distance(t.xyz, REye()), order = frac(seed * 17.77);
    // 遠了就少畫一些，留下來的長大一點補滿；先後和 RealmWoods.Keep 一致
    float away = smoothstep(_RTree.z, _RTree.w, far), size = (.44 + .62 * frac(seed * 7.3)) * saturate((_RTree.y - far) / (_RTree.y - _RTree.x)) * lerp(1, 1.5, away) * saturate((lerp(1.09, .36, away) - order) * 12);
    kind = seed < .48 ? 0 : seed < .78 ? 1 : seed < .97 ? 2 : 3;
    if (t.y > 6 && frac(seed * 13) < .75) kind = 2;
    // 每棵變色、落葉的早晚不一樣；冬天換成枯樹
    float broad = kind < 1.5 ? smoothstep(1, .45, RSouth(t.xz)) : 0, late = frac(seed * 5.1);
    leaf = float2(broad * saturate(_RSeason.z * 1.7 - late * .7), step(.12 + late * .55, broad * _RSeason.w));
    if (leaf.y > .5) kind = 4;
    return size;
}

#endif
