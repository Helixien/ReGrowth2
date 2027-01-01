using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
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

            yield return new Command_Action
            {
                defaultLabel = "RG.HideAbandonedMarker".Translate(),
                defaultDesc = "RG.HideAbandonedMarker.Desc".Translate(),
                icon = BaseContent.WhiteTex,
                defaultIconColor = Color.magenta,
                groupable = false,
                action = RequestHide
            };
        }

        private bool CanHide()
        {
            if (!IsSelectedMarker)
                return false;

            if (parent.rewards?.Count > 0)
            {
                Messages.Message("RG.HideAbandonedMarker.Rewards".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }

            return true;
        }

        private void RequestHide()
        {
            if (!CanHide())
                return;

            var tile = parent.Tile;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "RG.HideAbandonedMarker.Confirm".Translate(tile.ToString()),
                () =>
                {
                    if (!CanHide() || parent.Tile != tile)
                        return;

                    hidden = true;
                    Find.WorldSelector.Deselect(parent);
                    Find.World.renderer.Notify_StaticWorldObjectPosChanged();
                }, true));
        }
    }
}
