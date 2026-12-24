using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // One clock per light. Accumulate elapsed game ticks so a change in wind
    // changes the speed without jumping to a different point in the animation.
    internal struct LightShadowMotion
    {
        private int lastTick;
        private double phase;

        internal void Apply(LightShadowExtension settings, Map map, bool roofed, int id,
            ref Vector3 offset, ref float strength)
        {
            if (!settings.Moves && !settings.Flickers)
                return;

            float wind = 0f;
            if (settings.affectedByWind && !roofed)
            {
                float speed = Mathf.Max(0f, map.windManager.WindSpeed);
                wind = speed / (speed + 2f);
            }

            int tick = Find.TickManager.TicksGame;
            // Graphic_Flicker changes frames every 15 game ticks.
            phase += (tick - lastTick) * (1.0 + 1.5 * wind) / 15.0;
            lastTick = tick;

            float seed = (id & 65535) * 0.137f;
            if (settings.Moves)
            {
                float time = (float)(phase * settings.movementSpeed % 256.0);
                offset.x += 0.035f * Sample(time, seed);
                offset.z += 0.015f * Sample(time, seed + 37f);
            }
            if (settings.Flickers)
                strength *= 1f + (0.05f + 0.07f * wind) * Sample((float)(phase % 256.0), seed + 79f);
        }

        private static float Sample(float time, float seed) =>
            Mathf.Clamp((Mathf.PerlinNoise(time, seed) - 0.5f) * 3f, -1f, 1f);
    }
}
