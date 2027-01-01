using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ReGrowthCore
{
    internal static class AbandonedSettlementReferences
    {
        private static readonly FieldInfo PendingLetters = AccessTools.Field(typeof(LetterStack), "letterQueue");
        private static readonly FieldInfo LiveMessages = AccessTools.Field(typeof(Messages), "liveMessages");

        internal static bool HasLinks(WorldObject marker)
        {
            bool TargetsMarker(GlobalTargetInfo target) => target.WorldObject == marker;
            bool HasTarget(LookTargets targets) => targets?.targets?.Any(TargetsMarker) == true;

            if (marker.questTags?.Count > 0 ||
                Find.LetterStack.LettersListForReading.Any(letter => HasTarget(letter.lookTargets)) ||
                Find.Archive.ArchivablesListForReading.Any(entry => HasTarget(entry.LookTargets)))
                return true;

            if (PendingLetters?.GetValue(Find.LetterStack) is List<Letter> pending &&
                pending.Any(letter => HasTarget(letter.lookTargets)))
                return true;

            if (LiveMessages?.GetValue(null) is List<Message> messages &&
                messages.Any(message => HasTarget(message.lookTargets)))
                return true;

            foreach (Quest quest in Find.QuestManager.QuestsListForReading)
            {
                if (quest.QuestLookTargets.Any(TargetsMarker) || quest.QuestSelectTargets.Any(TargetsMarker))
                    return true;

                // Quest parts can save secondary destinations and alert targets they never display.
                foreach (QuestPart part in quest.PartsListForReading)
                {
                    if (StoresMarker(part, marker))
                        return true;
                }
            }

            return false;
        }

        private static bool StoresMarker(QuestPart part, WorldObject marker)
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public |
                                        BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var type = part.GetType(); type != typeof(QuestPart); type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(fields))
                {
                    switch (field.GetValue(part))
                    {
                        case WorldObject obj when obj == marker:
                        case GlobalTargetInfo target when target.WorldObject == marker:
                        case LookTargets targets when targets.targets?.Any(t => t.WorldObject == marker) == true:
                        case List<GlobalTargetInfo> list when list.Any(t => t.WorldObject == marker):
                        case IReadOnlyList<ISelectable> objects when objects.Contains(marker):
                            return true;
                    }
                }
            }

            return false;
        }
    }
}
