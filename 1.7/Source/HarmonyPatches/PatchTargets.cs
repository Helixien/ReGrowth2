using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    internal static class PatchTargets
    {
        internal static List<MethodBase> Find(params (Type type, string name)[] methods)
        {
            List<MethodBase> found = [];
            foreach (var (type, name) in methods)
            {
                var method = AccessTools.Method(type, name);
                if (method is null)
                {
                    Log.Error($"[ReGrowth] {type.Name}.{name} not found, its patch is skipped");
                }
                else
                {
                    found.Add(method);
                }
            }
            return found;
        }
    }
}
