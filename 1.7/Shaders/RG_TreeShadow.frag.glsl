#version 450

layout(location = 0) in vec4 vColor;
layout(location = 1) in vec3 vUv;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    // A material default would override the global color supplied by SkyManager.
    vec4 _RGShadowColor;
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    float _SwayHead; // Read by the vertex shader. Keep both layouts identical.
} uMaterial;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    if (vUv.z < 0.0)
    {
        if (dot(vUv.xy, vUv.xy) > 1.0)
            discard;
    }
    else
    {
        // Apply the same texture orientation as CutoutPlant before sampling the atlas.
        vec2 uv = vUv.xy * uMaterial._MainTex_ST.zw + uMaterial._MainTex_ST.xy;
        if (texture(_MainTex, uv).a < 0.35)
            discard;
    }
    outColor = vColor;
}
