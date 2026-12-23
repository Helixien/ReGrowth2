#version 450

layout(location = 1) in vec2 vUv;
layout(location = 2) in vec3 vCaster;
layout(location = 3) flat in vec4 vTile;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    // A material default would override the global color supplied by SkyManager.
    vec4 _RGTreeShadowColor;
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    float _SwayHead; // Read by the vertex shader. Keep both layouts identical.
} uMaterial;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    // Apply the same texture orientation as CutoutPlant before sampling the atlas.
    vec2 uv = vUv * uMaterial._MainTex_ST.zw + uMaterial._MainTex_ST.xy;
    vec2 local = vec2(vCaster.x >= vCaster.z ? vCaster.x : vCaster.y, vCaster.z);
    vec2 source = vTile.xy + local * vTile.zw;
    vec2 dx = dFdx(source);
    vec2 dy = dFdy(source);
    if (texture(_MainTex, uv).a < 0.35)
        discard;

    // Only the tree casting this shadow is protected. Transparent gaps and
    // neighbouring sprites, even instances on the same atlas, still receive it.
    if (all(greaterThanEqual(local, vec2(0.0))) && all(lessThanEqual(local, vec2(1.0)))
        && textureGrad(_MainTex, source, dx, dy).a >= 0.35)
        discard;
    outColor = uMaterial._RGTreeShadowColor;
}
