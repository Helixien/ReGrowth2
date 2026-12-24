#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 2) in vec4 inColor; // @vertex Color required
layout(location = 0) out vec2 vGround;
layout(location = 1) out float vFade;

layout(push_constant) uniform Push { mat4 modelMatrix; } push;
layout(set = 0, binding = 0) uniform VertexUniforms
{
    mat4 ViewProj;
} uVertex;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RGLight;
} uMaterial;

void main()
{
    // The existing meshes store height in alpha. The bottom stays fixed and
    // each upper vertex projects away from the flame along its own ray.
    vec4 world = push.modelMatrix * vec4(inPosition, 1.0);
    vec2 ray = world.xz - uMaterial._RGLight.xy;
    float distanceToLight = max(length(ray), 0.001);
    float projection = inColor.a / (1.35 - inColor.a);
    world.xz += ray * min(projection, 3.5 / distanceToLight);
    vGround = world.xz;
    vFade = inColor.r;
    gl_Position = uVertex.ViewProj * world;
}
