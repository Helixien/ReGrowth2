using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ReGrowthCore
{
    public sealed class AbandonedSettlementGizmo : WorldObjectComp
    {
        private bool hidden;

        private static bool IsMarker(WorldObject obj) =>
            obj?.GetType() == typeof(AbandonedSettlement) &&
            obj.def == WorldObjectDefOf.AbandonedSettlement;

        internal static bool IsHidden(WorldObject obj) =>
            IsMarker(obj) && obj.GetComponent<AbandonedSettlementGizmo>()?.hidden == true;

        private bool IsSelectedMarker =>
            !hidden && Prefs.DevMode && Current.ProgramState == ProgramState.Playing &&
            Scribe.mode == LoadSaveMode.Inactive && IsMarker(parent) &&
            !parent.Destroyed && parent.Tile.Valid && parent.Spawned &&
            Find.WorldSelector.SingleSelectedObject == parent;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hidden, "RG_abandonedMarkerHidden", false);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            if (!IsSelectedMarker)
                yield break;

            yield return MarkerCommand("RG.HideAbandonedMarker", delete: false);
            yield return MarkerCommand("RG.DeleteAbandonedMarker", delete: true);
        }

        private Command_Action MarkerCommand(string key, bool delete)
        {
            return new Command_Action
            {
                defaultLabel = key.Translate(),
                defaultDesc = (key + ".Desc").Translate(),
                groupable = false,
                action = () => RequestChange(key, delete)
            };
        }

        private bool CanChange(bool delete)
        {
            if (!IsSelectedMarker)
                return false;

            if (parent.rewards?.Count > 0)
            {
                Messages.Message("RG.AbandonedMarker.Rewards".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }

            if (delete && AbandonedSettlementReferences.HasLinks(parent))
            {
                Messages.Message("RG.DeleteAbandonedMarker.Referenced".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }

            return true;
        }

        private void RequestChange(string key, bool delete)
        {
            if (!CanChange(delete))
                return;

            var tile = parent.Tile;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                (key + ".Confirm").Translate(tile.ToString()),
                () =>
                {
                    if (!CanChange(delete) || parent.Tile != tile)
                        return;

                    if (delete)
                    {
                        parent.Destroy();
                        return;
                    }

                    hidden = true;
                    Find.WorldSelector.Deselect(parent);
                    Find.World.renderer.Notify_StaticWorldObjectPosChanged();
                }, delete));
        }
    }
}
