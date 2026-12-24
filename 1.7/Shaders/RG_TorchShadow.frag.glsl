#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in float vFade;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RGLight; // Flame XZ, inverse glow radius, opacity
} uMaterial;

void main()
{
    float radius = length(vGround - uMaterial._RGLight.xy) * uMaterial._RGLight.z;
    float strength = uMaterial._RGLight.w * (1.0 - smoothstep(0.08, 1.0, radius));
    strength *= 1.0 - smoothstep(0.20, 1.0, vFade);
    if (strength < 0.004)
        discard;
    outColor = vec4(vec3(1.0 - strength), 1.0);
}
