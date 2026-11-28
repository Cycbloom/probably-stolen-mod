using System;
using HarmonyLib;

namespace DumpingGroundMap
{
    [HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
    internal static class GuideClientPatch
    {
        private static void Postfix(StoreClientManager __instance) { GeorgioGuide.Queue(__instance); }
    }

    [HarmonyPatch(typeof(ScavHelper), "GetMaxScavAttempts")]
    internal static class GuideAttemptsPatch
    {
        private static void Postfix(ref int __result)
        { __result = GuideBooking.Attempts(__result, GeorgioGuide.Here); }
    }
    [HarmonyPatch(typeof(ScavHelper), "GetMinorWoundChance")]
    internal static class GuideMinorWoundPatch
    {
        private static void Postfix(ref float __result)
        { __result = GuideBooking.WoundChance(__result, GeorgioGuide.Here); }
    }
    [HarmonyPatch(typeof(ScavHelper), "GetMajorWoundChance")]
    internal static class GuideMajorWoundPatch
    {
        private static void Postfix(ref float __result)
        { __result = GuideBooking.WoundChance(__result, GeorgioGuide.Here); }
    }
    [HarmonyPatch(typeof(ScavHelper), "ScavengeDumpingGrounds")]
    internal static class GuideSearchPatch
    {
        internal sealed class SearchState
        {
            internal GuideBooking Before;
            internal PlayerStore Owner;
            internal int Attempts;
        }
        private static void Prefix(out SearchState __state)
        {
            __state = null;
            if (!GeorgioGuide.Here) return;
            var state = new SearchState { Owner = PlayerStore.Instance, Attempts = PlayerStore.Instance.scavengingAttempts };
            state.Before = GeorgioGuide.BeginSearch();
            if (state.Before != null) __state = state;
        }
        private static Exception Finalizer(Exception __exception, SearchState __state)
        {
            if (__state != null && PlayerStore.HasInstance && ReferenceEquals(PlayerStore.Instance, __state.Owner)
                && PlayerStore.Instance.scavengingAttempts == __state.Attempts)
                GeorgioGuide.CancelSearch(__state.Before);
            return __exception;
        }
    }
}
