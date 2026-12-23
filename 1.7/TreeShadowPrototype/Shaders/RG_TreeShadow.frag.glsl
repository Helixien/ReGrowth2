#version 450

layout(location = 1) in vec2 vUv;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    // A material default would override the global color supplied by SkyManager.
    vec4 _RGTreeShadowColor;
} uMaterial;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    // Match CutoutPlant, including the thin edges of leaves and branches.
    if (texture(_MainTex, vUv).a < 0.35)
        discard;
    outColor = uMaterial._RGTreeShadowColor;
}
