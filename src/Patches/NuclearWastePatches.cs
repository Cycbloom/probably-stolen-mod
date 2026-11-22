using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DumpingGroundMap
{
    [HarmonyPatch(typeof(StoreClientListMinor), "CreateRadioactiveWasteCustomer")]
    internal static class NuclearWasteOfferPatch
    {
        internal static void Postfix(StoreClient __result)
        {
            if (!Core.Enabled || __result == null) return;
            try
            {
                var seen = new HashSet<Dialogue>();
                for (Dialogue d = __result.mainDialogue; d != null && seen.Add(d); d = d.nextDialogue)
                    if (d.choices != null && d.choices.Count == 3)
                    {
                        d.SetText(d.title, (d.plainText ?? "") + "\n\n" + NuclearWaste.WarningText(true));
                        break;
                    }
            }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] offer warning unavailable: " + ex.Message); }
        }
    }

    [HarmonyPatch(typeof(StoreClientListMinor), "TakeNuclearWaste")]
    internal static class NuclearWasteAcceptedPatch
    {
        internal static void Prefix(out Dictionary<GameItem, int> __state)
        {
            __state = null;
            if (!Core.Enabled) return;
            try
            {
                if (EmporiumEntry.Instance != null)
                    __state = NuclearWaste.CounterSnapshot(EmporiumEntry.Instance);
            }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] acceptance snapshot unavailable: " + ex.Message); }
        }

        internal static void Postfix(Dictionary<GameItem, int> __state)
        {
            if (!Core.Enabled || __state == null) return;
            try
            {
                NuclearWaste.Accepted(__state, NuclearWaste.CounterSnapshot(EmporiumEntry.Instance));
            }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] acceptance note unavailable: " + ex.Message); }
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TransferAfterhourToInv")]
    internal static class NuclearWasteGroundPatch
    {
        internal static void Prefix(EmporiumEntry __instance, bool __0, out Dictionary<GameItem, int> __state)
        {
            __state = null;
            if (!Core.Enabled || !__0) return;
            try { __state = NuclearWaste.GroundSnapshot(__instance); }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] ground snapshot unavailable: " + ex.Message); }
        }

        internal static void Postfix(EmporiumEntry __instance, Dictionary<GameItem, int> __state)
        {
            if (!Core.Enabled || __state == null) return;
            try { NuclearWaste.Disposed(__state, NuclearWaste.GroundSnapshot(__instance), "ground"); }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] ground settlement unavailable: " + ex.Message); }
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "ClearTrash")]
    internal static class NuclearWasteTrashPatch
    {
        internal static void Prefix(out Dictionary<GameItem, int> __state)
        {
            __state = null;
            if (!Core.Enabled) return;
            try
            {
                if (EmporiumEntry.Instance != null)
                    __state = NuclearWaste.Snapshot(EmporiumEntry.Instance.trashcan);
            }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] trash snapshot unavailable: " + ex.Message); }
        }

        internal static void Postfix(Dictionary<GameItem, int> __state)
        {
            if (!Core.Enabled || __state == null) return;
            try { NuclearWaste.Disposed(__state, NuclearWaste.Snapshot(EmporiumEntry.Instance.trashcan), "trash"); }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] trash settlement unavailable: " + ex.Message); }
        }
    }
}
