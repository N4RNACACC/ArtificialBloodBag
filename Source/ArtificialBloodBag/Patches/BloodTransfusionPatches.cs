using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ArtificialBloodBag.Patches
{
    [HarmonyPatch(typeof(Recipe_BloodTransfusion))]
    public static class BloodTransfusionPatches
    {
        private static ThingDef ArtificialBagDef =>
            DefDatabase<ThingDef>.GetNamedSilentFail("ArtificialBloodBag");

        // 统计地图上血原包和人工血袋的总堆叠数
        private static int TotalTransfusionPacks(Map map)
        {
            var count = map.listerThings.ThingsOfDef(ThingDefOf.HemogenPack)
                .Sum(t => t.stackCount);

            var bagDef = ArtificialBagDef;
            if (bagDef != null)
                count += map.listerThings.ThingsOfDef(bagDef)
                    .Sum(t => t.stackCount);

            return count;
        }

        // 覆写原版血液输血配方的可用性检查
        [HarmonyPatch(nameof(Recipe_BloodTransfusion.AvailableOnNow))]
        [HarmonyPostfix]
        public static void AvailableOnNow_Postfix(
            Thing thing, BodyPartRecord part, ref bool __result)
        {
            if (__result) return;

            var map = thing.MapHeld;
            if (map == null) return;

            var bagDef = ArtificialBagDef;
            if (bagDef == null) return;

            var hasArtificial = map.listerThings.ThingsOfDef(bagDef).Count != 0;
            if (!hasArtificial) return;

            // 复现原版其余条件
            if (thing is Pawn pawn && !pawn.health.hediffSet.HasHediff(HediffDefOf.BloodLoss))
                return;

            __result = true;
        }

        // 覆写原版血液输血配方的所需材料数量计算
        [HarmonyPatch(nameof(Recipe_BloodTransfusion.GetIngredientCount))]
        [HarmonyPrefix]
        public static bool GetIngredientCount_Prefix(
            Recipe_BloodTransfusion __instance,
            IngredientCount ing,
            Bill bill,
            ref float __result)
        {
            if (!(bill.billStack?.billGiver is Pawn billGiver))
                return true;

            var bloodLoss = billGiver.health.hediffSet
                .GetFirstHediffOfDef(HediffDefOf.BloodLoss);
            if (bloodLoss == null)
                return true;

            var available = TotalTransfusionPacks(bill.Map);
            __result = Mathf.Min(available, bloodLoss.Severity / 0.35f);
            return false;
        }

        // 覆写原版血液输血配方的应用效果
        [HarmonyPatch(nameof(Recipe_BloodTransfusion.ApplyOnPawn))]
        [HarmonyPrefix]
        public static bool ApplyOnPawn_Prefix(
            Recipe_BloodTransfusion __instance,
            Pawn pawn,
            BodyPartRecord part,
            Pawn billDoer,
            List<Thing> ingredients,
            Bill bill)
        {
            if (!ModsConfig.BiotechActive)
                return false;

            var healAmount = 0f;
            var hemogenOffset = 0f;

            foreach (var ing in ingredients.Where(ing => !ing.def.IsMedicine))
            {
                healAmount += 0.35f * ing.stackCount;

                if (ing.def == ThingDefOf.HemogenPack)
                {
                    hemogenOffset += JobGiver_GetHemogen.HemogenPackHemogenGain
                                     * ing.stackCount;
                }
            }

            if (healAmount > 0f)
            {
                var bloodLoss = pawn.health.hediffSet
                    .GetFirstHediffOfDef(HediffDefOf.BloodLoss);
                bloodLoss?.Severity -= healAmount;
            }

            if (hemogenOffset > 0f
                && pawn.genes?.GetFirstGeneOfType<Gene_Hemogen>() != null)
            {
                GeneUtility.OffsetHemogen(pawn, hemogenOffset);
            }

            foreach (var ingredient in ingredients)
                ingredient.Destroy();

            return false;
        }
    }
}
