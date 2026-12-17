using ModSettingsFramework;
using System.Xml;
using Verse;

namespace ReGrowthCore
{
    // Run before the framework slider fills an absent setting with its default.
    public class PatchOperationMigrateSlider : PatchOperation
    {
        public string packageId;
        public string legacyId;
        public string id;
        public float scale = 1f;
        public FloatRange range;

        public override bool ApplyWorker(XmlDocument xml)
        {
            var values = ModSettingsFrameworkSettings.GetModSettingsContainer(packageId)?.patchOperationValues;
            if (values == null)
                return true;

            if (values.TryGetValue(id, out var current))
                values[id] = range.ClampToRange(current);
            else if (values.TryGetValue(legacyId, out var previous))
                values[id] = range.ClampToRange(previous * scale);

            return true;
        }
    }
}
