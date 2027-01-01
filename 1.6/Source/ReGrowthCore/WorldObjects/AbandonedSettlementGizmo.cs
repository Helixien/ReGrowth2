using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    public sealed class AbandonedSettlementGizmo : WorldObjectComp
    {
        private bool IsSelectedMarker =>
            Prefs.DevMode && Current.ProgramState == ProgramState.Playing &&
            Scribe.mode == LoadSaveMode.Inactive &&
            parent?.GetType() == typeof(AbandonedSettlement) &&
            parent.def == WorldObjectDefOf.AbandonedSettlement &&
            !parent.Destroyed && parent.Tile.Valid && parent.Spawned &&
            Find.WorldSelector.SingleSelectedObject == parent;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            if (!IsSelectedMarker)
                yield break;

            yield return new Command_Action
            {
                defaultLabel = "RG.RemoveAbandonedMarker".Translate(),
                defaultDesc = "RG.RemoveAbandonedMarker.Desc".Translate(),
                icon = BaseContent.WhiteTex,
                defaultIconColor = Color.magenta,
                groupable = false,
                action = RequestRemoval
            };
        }

        private bool TargetsMarker(GlobalTargetInfo target) => target.WorldObject == parent;

        private bool CanRemove()
        {
            if (!IsSelectedMarker)
                return false;

            if (parent.rewards?.Count > 0)
            {
                Messages.Message("RG.RemoveAbandonedMarker.Rewards".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }

            if (parent.questTags?.Count > 0 ||
                Find.QuestManager.QuestsListForReading.Any(q =>
                    q.QuestLookTargets.Any(TargetsMarker) || q.QuestSelectTargets.Any(TargetsMarker)) ||
                Find.LetterStack.LettersListForReading.Any(l => l.lookTargets?.targets?.Any(TargetsMarker) == true) ||
                Find.Archive.ArchivablesListForReading.Any(a => a.LookTargets?.targets?.Any(TargetsMarker) == true))
            {
                Messages.Message("RG.RemoveAbandonedMarker.Referenced".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }

            return true;
        }

        private void RequestRemoval()
        {
            if (!CanRemove())
                return;

            var tile = parent.Tile;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "RG.RemoveAbandonedMarker.Confirm".Translate(tile.ToString()),
                () =>
                {
                    if (CanRemove() && parent.Tile == tile)
                        parent.Destroy();
                }, true));
        }
    }
}
