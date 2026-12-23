#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 1) in vec3 inSprite; // @vertex Normal required
layout(location = 2) in vec4 inCorner; // @vertex Color required
layout(location = 3) in vec4 inUv0; // @vertex TexCoord0 required
layout(location = 4) in vec4 inUv1; // @vertex TexCoord1 required
layout(location = 1) out vec2 vUv;
layout(location = 2) out vec3 vCaster;
layout(location = 3) flat out vec4 vTile;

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

    // Match PlantWindSway.vert.glsl in world space, including the small
    // displacement at a trunk contact point above the bottom of the sprite.
    vec2 wind = sin(uMaterial._SwayHead * 0.15 + inUv1.xy * 4.0) * 0.1;
    ground += wind * inUv1.z;
    gl_Position = uVertex.ViewProj * push.modelMatrix * vec4(ground.x, 0.0, ground.y, 1.0);
    vUv = inUv0.xy;

    // Locate the original quad. Cropped lower corners take their wind position
    // from the top right, but their UVs start at the calibrated trunk row.
    float size = inSprite.z;
    vec2 origin = vec2(inPosition.x + inUv0.z, inUv1.y)
                - size * vec2(inCorner.r, inCorner.g + inCorner.b);
    vec2 corner = inCorner.rg;
    if (inCorner.b > 0.5)
        corner.y = (inPosition.z - origin.y) / size;
    vec4 st = uMaterial._MainTex_ST;
    vec2 tileStart = inUv0.xy - corner * inSprite.xy;
    vTile = vec4(tileStart * st.zw + st.xy, inSprite.xy * st.zw);

    // Invert the two triangles of PlantWindSway. The upper corners move
    // independently in X and together in Z. Both inverses are affine, so the
    // fragment shader only has to choose the side of the original diagonal.
    vec3 canopy = vec3(origin.x, origin.x + size, origin.y + size);
    vec3 sway = sin(uMaterial._SwayHead * 0.15 + canopy * 4.0) * 0.1 * inCorner.a;
    vec2 p = ground - origin;
    float v = p.y / max(size + sway.z, 0.00001);
    float uRight = (p.x - v * sway.y) / size;
    float uLeft = (p.x - v * sway.x) / max(size + sway.y - sway.x, 0.00001);
    vCaster = vec3(uRight, uLeft, v);
}
