#version 450

layout(location = 0) in vec2 vLocal;
layout(location = 1) flat in vec2 vCast;
layout(location = 2) flat in vec4 vTile;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RGTreeShadowColor;
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
} uMaterial;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    // Trace back towards the sun, clipping to this sprite before sampling.
    vec2 dx = dFdx(vLocal) * vTile.zw;
    vec2 dy = dFdy(vLocal) * vTile.zw;
    vec2 pixel = fwidth(vLocal);

    // At zero projection vLocal is the original, rotated boulder. Reject its
    // opaque pixels only. Another boulder's cast can still shade this one.
    if (all(lessThanEqual(abs(vLocal), vec2(0.5))))
    {
        vec2 source = vTile.xy + vLocal * vTile.zw;
        if (textureGrad(_MainTex, source, dx, dy).a >= 0.5)
            discard;
    }

    vec2 dir = mix(vCast, vec2(0.000001), lessThan(abs(vCast), vec2(0.000001)));
    vec2 a = (vLocal - 0.5) / dir;
    vec2 b = (vLocal + 0.5) / dir;
    vec2 nearT = min(a, b);
    vec2 farT = max(a, b);
    float first = max(0.0, max(nearT.x, nearT.y));
    float last = min(1.0, min(farT.x, farT.y));
    if (last < first)
        discard;

    // Most rays cross the solid middle. Test that first, then the end cap
    // and the intervening edge so a long sunset shadow stays connected.
    vec2 halfTexel = 0.5 / vec2(textureSize(_MainTex, 0));
    vec2 limit = max(vec2(0.0), abs(vTile.zw) * 0.5 - halfTexel);
    vec2 start = vLocal - last * vCast;
    vec2 span = (last - first) * vCast;
    // Sample thin edge details more densely at close zoom. Keep the work
    // bounded by the tile width even with a very low sun.
    float density = clamp(0.5 / max(pixel.x, pixel.y), 8.0, 64.0);
    int steps = max(1, int(ceil(max(abs(span.x), abs(span.y)) * density)));
    for (int i = -1; i <= steps; i++)
    {
        if (2 * i == steps)
            continue;
        float t = i < 0 ? 0.5 : float(i) / float(steps);
        vec2 uv = vTile.xy + clamp((start + span * t) * vTile.zw, -limit, limit);
        if (textureGrad(_MainTex, uv, dx, dy).a >= 0.5)
        {
            outColor = uMaterial._RGTreeShadowColor;
            return;
        }
    }
    discard;
}
