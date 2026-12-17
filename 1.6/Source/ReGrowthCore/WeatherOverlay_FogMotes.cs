using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    public class WeatherOverlay_FogMotes : SkyOverlay
    {
        public static Dictionary<Map, CachedResult<List<IntVec3>>> unroofedCells = new();
        public WeatherDef weatherDef;

        public override void DrawOverlay(Map map)
        {
        }

        public override void SetOverlayColor(Color color)
        {
        }

        public override void TickOverlay(Map map, float lerpFactor)
        {
            // Both weather workers tick during a transition. Only the current one emits smoke.
            var current = map.weatherManager.curWeather;
            if (weatherDef != null && weatherDef != current)
                return;

            var extension = current?.GetModExtension<WeatherExtension_FogMotes>();
            if (extension == null || extension.Size <= 0f || !Rand.Chance(extension.SpawnChance))
                return;

            if (!unroofedCells.TryGetValue(map, out var cache))
            {
                unroofedCells[map] = cache = new CachedResult<List<IntVec3>>(map.AllCells.Where(x => x.Roofed(map) is false).ToList(), 2500);
            }
            else if (cache.CacheExpired)
            {
                cache.Result = map.AllCells.Where(x => x.Roofed(map) is false).ToList();
            }
            if (cache.Result.TryRandomElement(out var cell))
            {
                FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, extension.Size);
            }
        }
    }

    public class WeatherExtension_FogMotes : DefModExtension
    {
        public float fogSize;
        public float fogSpawnRate;
        public FogMoteSettingsDef settings;

        public float Size => fogSize * (settings?.sizeMultiplier ?? 1f);
        public float SpawnChance => Mathf.Clamp01(fogSpawnRate * (settings?.spawnRateMultiplier ?? 1f));
    }

    public class FogMoteSettingsDef : Def
    {
        public float sizeMultiplier = 1f;
        public float spawnRateMultiplier = 1f;
    }
}
