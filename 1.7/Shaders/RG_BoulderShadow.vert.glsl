#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 3) in vec4 inUv0; // @vertex TexCoord0 required
layout(location = 4) in vec4 inUv1; // @vertex TexCoord1 required
layout(location = 0) out vec2 vLocal;
layout(location = 1) flat out vec2 vCast;
layout(location = 2) flat out vec4 vTile;

layout(push_constant) uniform Push { mat4 modelMatrix; } push;
layout(set = 0, binding = 0) uniform VertexUniforms
{
    mat4 ViewProj;
} uVertex;
layout(set = 0, binding = 1) uniform FragmentUniforms
{
    vec4 SunDir;
} uFragment;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RGTreeShadowColor;
    vec4 _MainTex_ST;
} uMaterial;

void main()
{
    // Work in the boulder's own axes so the outline retains the sprite's rotation.
    // The sign of the cast height records whether the tile is mirrored.
    vec2 right = vec2(inUv0.z, inUv1.z);
    vec2 up = vec2(-right.y, right.x) * sign(inPosition.y);
    mat2 axes = mat2(right, up);
    vec2 cast = uFragment.SunDir.xz * abs(inPosition.y);
    vCast = (cast * axes) / dot(right, right);

    // Enclose the footprint and its projection in a single quad.
    vec2 corner = sign(inUv0.xy - inUv1.xy);
    vec2 extension = corner * max(corner * vCast, vec2(0.0));
    vec2 ground = inPosition.xz + axes * extension;
    gl_Position = uVertex.ViewProj * push.modelMatrix * vec4(ground.x, 0.0, ground.y, 1.0);
    vLocal = corner * 0.5 + extension;
    vec4 st = uMaterial._MainTex_ST;
    vTile = vec4(inUv1.xy * st.zw + st.xy, 2.0 * abs(inUv0.xy - inUv1.xy) * st.zw);
}
