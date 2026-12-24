#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in float vFade;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RGLight; // Flame XZ, inverse glow radius, opacity
} uMaterial;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    float radius = length(vGround - uMaterial._RGLight.xy) * uMaterial._RGLight.z;
    float strength = uMaterial._RGLight.w * (1.0 - smoothstep(0.08, 1.0, radius));
    strength *= 1.0 - smoothstep(0.20, 1.0, vFade);
    if (strength < 0.004)
        discard;
    // Each texel represents a reachable floor tile with the torch's roof state.
    // SetPixels32 stores north at the top. Test the final projected position.
    ivec2 delta = ivec2(floor(vGround) - floor(uMaterial._RGLight.xy));
    ivec2 size = textureSize(_MainTex, 0);
    ivec2 tile = size / 2 + ivec2(delta.x, -delta.y);
    if (any(lessThan(tile, ivec2(0))) || any(greaterThanEqual(tile, size)) ||
        texelFetch(_MainTex, tile, 0).a < 0.5)
        discard;

    // Interpolate the shares without blending the floor into walls. The
    // weighted transmission factors multiply, so blocking all equal lights
    // gives exactly one full shadow regardless of submission order.
    vec2 within = (fract(vGround) - 0.5) * vec2(1.0, -1.0);
    vec2 uv = (vec2(tile) + 0.5 + within) / vec2(size);
    vec4 floorLight = textureLod(_MainTex, uv, 0.0);
    float share = clamp(floorLight.r / max(floorLight.a, 0.001), 0.0, 1.0);
    if (share <= 0.0)
        discard;
    float transmission = pow(1.0 - strength, share);
    outColor = vec4(vec3(transmission), 1.0);
}
