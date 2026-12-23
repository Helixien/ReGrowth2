#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 3) in vec4 inUv0; // @vertex TexCoord0 required
layout(location = 4) in vec4 inUv1; // @vertex TexCoord1 required
layout(location = 1) out vec2 vUv;

layout(push_constant) uniform Push { mat4 modelMatrix; } push;
layout(set = 0, binding = 0) uniform VertexUniforms
{
    mat4 ViewProj;
} uVertex;
layout(set = 0, binding = 1) uniform FragmentUniforms
{
    vec4 SunDir;
    mat4 WorldToCamera;
    mat4 ViewProj;
} uFragment;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RGTreeShadowColor;
    vec4 _MainTex_ST;
    float _SwayHead;
} uMaterial;

void main()
{
    // Keep the trunk fixed. Rotate the sprite's width across the cast direction,
    // so the canopy stays wide even when the sun is due east or west.
    vec2 castDir = uFragment.SunDir.xz;
    vec2 across = vec2(-castDir.y, castDir.x) / max(length(castDir), 0.00001);
    vec2 ground = inPosition.xz + inPosition.y * castDir + inUv0.z * across;

    // Match PlantWindSway.vert.glsl in world space. The tree's bottom corners
    // have zero wind exposure, so the trunk stays attached to the ground.
    vec2 wind = sin(uMaterial._SwayHead * 0.15 + inUv1.xy * 4.0) * 0.1;
    ground += wind * inUv1.z;
    gl_Position = uVertex.ViewProj * push.modelMatrix * vec4(ground.x, 0.0, ground.y, 1.0);
    vUv = inUv0.xy;
}
