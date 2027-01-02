// 把大地圖的 HLSL 轉成 GLSL ES 3.00。只認得這幾個著色器用到的寫法。
const fs = require('fs'), path = require('path');
const PRE = `#version 300 es
precision highp float; precision highp int; precision highp sampler2D;
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define fixed4 vec4
#define fixed3 vec3
#define fixed float
#define half float
#define frac fract
#define saturate(x) clamp(x, 0.0, 1.0)
#define tex2D(s, c) texture(s, c)
#define tex2Dlod(s, c) textureLod(s, (c).xy, (c).w)
#define tex2Dgrad(s, c, x, y) textureGrad(s, c, x, y)
#define ddx dFdx
#define ddy dFdy
#define clip(x) if ((x) < 0.0) discard
#define mul(a, b) ((a) * (b))
#define UNITY_BRANCH
float lerp(float a, float b, float t) { return mix(a, b, t); }
vec2 lerp(vec2 a, vec2 b, float t) { return mix(a, b, t); }
vec3 lerp(vec3 a, vec3 b, float t) { return mix(a, b, t); }
vec3 lerp(float a, vec3 b, float t) { return mix(vec3(a), b, t); }
vec3 lerp(vec3 a, float b, float t) { return mix(a, vec3(b), t); }
vec3 lerp(vec3 a, vec3 b, vec3 t) { return mix(a, b, t); }
vec4 lerp(vec4 a, vec4 b, float t) { return mix(a, b, t); }
float Pow(float a, float b) { return pow(a, b); }
vec3 Pow(vec3 a, float b) { return pow(a, vec3(b)); }
vec3 Pow(vec3 a, vec3 b) { return pow(a, b); }
float Clamp(float a, float b, float c) { return clamp(a, b, c); }
vec2 Clamp(vec2 a, float b, float c) { return clamp(a, b, c); }
vec2 Clamp(vec2 a, float b, vec2 c) { return clamp(a, vec2(b), c); }
vec2 Clamp(vec2 a, vec2 b, vec2 c) { return clamp(a, b, c); }
vec3 Clamp(vec3 a, float b, float c) { return clamp(a, b, c); }
uniform mat4 UNITY_MATRIX_VP; uniform mat4 UNITY_MATRIX_V; uniform mat4 unity_ObjectToWorld; uniform vec3 _WorldSpaceCameraPos;
vec4 UnityObjectToClipPos(vec4 v) { return UNITY_MATRIX_VP * (unity_ObjectToWorld * v); }
vec3 UnityObjectToWorldNormal(vec3 n) { return mat3(unity_ObjectToWorld) * n; }
`;
// 整數字面值補上小數點；for 迴圈、#行、中括號裡的不動
function floats(code) {
  return code.split('\n').map(line => {
    if (/^\s*#/.test(line) && !/#define/.test(line)) return line;
    const keep = []; const hide = s => { keep.push(s); return `\u0001${keep.length - 1}\u0002`; };
    line = line.replace(/\/\/.*$/, '').replace(/for\s*\(([^()]|\([^()]*\))*\)/g, hide).replace(/\[[^\]]*\]/g, hide).replace(/\bu?int\s+\w+\s*=\s*-?\d+(?![\w.])/g, hide);
    line = line.replace(/(^|[^\w.\u0001])(\d+)(?![\w.\u0002])/g, '$1$2.').replace(/(\d)\.(\d*)f\b/g, '$1.$2');
    return line.replace(/\u0001(\d+)\u0002/g, (_, i) => keep[+i]);
  }).join('\n');
}
function body(code, dir) {
  code = code.replace(/#include\s+"UnityCG.cginc"/g, '').replace(/#include\s+"([^"]+)"/g, (_, f) => body(fs.readFileSync(path.join(dir, f), 'utf8'), dir));
  return code.replace(/#pragma.*$/gm, '').replace(/sampler2D_float/g, 'sampler2D').replace(/#ifndef REALM_\w*INCLUDED|#define REALM_\w*INCLUDED|#endif/g, '');
}
function convert(code) {
  code = code.replace(/\bpow\s*\(/g, 'Pow(').replace(/\bclamp\s*\(/g, 'Clamp(');
  code = code.replace(/^\s*StructuredBuffer<float4>\s+\w+\s*;/gm, '').replace(/_RLeaves\[id \/ 4u\]/g, 'a_leaf');
  code = code.replace(/^(\s*)(sampler2D|float4|float3|float2|float)\s+(_\w+)\s*;/gm, '$1uniform $2 $3;');
  code = code.replace(/^(\s*)float4\s+(_\w+\[\d+\])\s*;/gm, '$1uniform float4 $2;');
  code = code.replace(/\?\s*0\s*:\s*mul\(/g, '? vec4(0.0) : mul(');
  code = code.replace(/:\s*(SV_\w+|TEXCOORD\d|POSITION|NORMAL|COLOR|VFACE)\b/g, '');
  return floats(code);
}
// 回傳每個 Pass：{ vs, fs, state }
exports.load = file => {
  const dir = path.dirname(file), text = fs.readFileSync(file, 'utf8');
  const inc = (text.match(/CGINCLUDE([\s\S]*?)ENDCG/) || [, ''])[1];
  return [...text.matchAll(/Pass\s*\{([\s\S]*?)CGPROGRAM([\s\S]*?)ENDCG/g)].map(m => {
    const src = convert(body(inc + '\n' + m[2], dir));
    const ids = /v2f\s+vert\s*\(\s*uint/.test(src), app = /struct appdata/.test(src), fields = ids ? [] : app ? [...src.match(/struct appdata\s*\{([\s\S]*?)\}/)[1].matchAll(/(\w+)\s+(\w+)\s*;/g)].map(x => [x[1], x[2]]) : [['float4', 'vertex']];
    const attr = fields.map(([t, n]) => `in ${t} a_${n};`).join('\n') + (/a_leaf/.test(src) ? 'in vec4 a_leaf;' : '');
    const split = src.search(/(fixed4|float4)\s+frag\s*\(/);
    // 頂點著色器不能有 dFdx、discard：把 frag 用到的函式留在片段那邊
    const cut = src.search(/v2f\s+vert\s*\(/), vertEnd = end(src, cut);
    const shared = src.slice(0, cut), vert = src.slice(cut, vertEnd), rest = src.slice(vertEnd);
    const vs = PRE + shared.replace(/fixed4 RShadow[\s\S]*?\n\}/, '') + attr + '\nout v2f V;\n' + vert + `\nvoid main() { ${ids ? 'V = vert(uint(gl_VertexID));' : app ? 'appdata v; ' + fields.map(([, n]) => `v.${n} = a_${n};`).join(' ') + ' V = vert(v);' : 'V = vert(a_vertex);'} gl_Position = V.pos; }`;
    const face = /frag\s*\(\s*v2f\s+\w+\s*,/.test(rest);
    const fsrc = PRE + shared + 'in v2f V;\nout vec4 O;\n' + rest + `\nvoid main() { O = frag(V${face ? ', gl_FrontFacing ? 1.0 : -1.0' : ''}); }`;
    return { vs, fs: fsrc, state: m[1] };
  });
  function end(s, at) { let d = 0, i = s.indexOf('{', at); for (; i < s.length; i++) { if (s[i] === '{') d++; if (s[i] === '}' && --d === 0) return i + 1; } }
};
