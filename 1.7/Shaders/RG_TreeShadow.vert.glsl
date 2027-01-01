#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 2) in vec4 inColor; // @vertex Color optional @default = vec4(0.0, 0.0, 0.0, 0.0)
layout(location = 3) in vec4 inUv0; // @vertex TexCoord0 required
layout(location = 4) in vec4 inUv1; // @vertex TexCoord1 required
layout(location = 0) out vec4 vColor;
layout(location = 1) out vec3 vUv;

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
    vec4 _RGShadowColor;
    vec4 _MainTex_ST;
    float _SwayHead;
} uMaterial;

void main()
{
    vColor = mix(uMaterial._RGShadowColor, vec4(1.0), inColor.r);
    vUv = vec3(inUv0.xy, inUv1.z);
    // Keep the trunk fixed. Rotate the sprite's width across the cast direction,
    // so the canopy stays wide even when the sun is due east or west.
    vec2 castDir = uFragment.SunDir.xz;
    vec2 along = castDir / max(length(castDir), 0.00001);
    vec2 across = vec2(-along.y, along.x);
    if (inUv1.z < 0.0)
    {
        float reach = length(vec2(along.x, along.y * 0.45));
        vec2 contact = inPosition.xz + (across * inUv0.x + along * inUv0.y * reach) * inUv0.z;
        gl_Position = uVertex.ViewProj * push.modelMatrix * vec4(contact.x, 0.0, contact.y, 1.0);
        return;
    }
    vec2 ground = inPosition.xz + inPosition.y * castDir + inUv0.z * across;

    // Match PlantWindSway.vert.glsl in world space, including the small
    // displacement at a trunk contact point above the bottom of the sprite.
    vec2 wind = sin(uMaterial._SwayHead * 0.15 + inUv1.xy * 4.0) * 0.1;
    ground += wind * inUv1.z;
    gl_Position = uVertex.ViewProj * push.modelMatrix * vec4(ground.x, 0.0, ground.y, 1.0);
}
