using HarmonyLib;

namespace DumpingGroundMap
{
    internal static class RuinedMachineLoot
    {
        internal const string Small = "ruined_machine_small";
        internal const string Medium = "ruined_machine_medium";
        internal const string Large = "ruined_machine_large";
        internal static readonly string[] ItemIds = { Small, Medium, Large };

        internal static int UnlockedTier()
        {
            if (!PlayerStore.HasInstance || PlayerStore.Instance.networkUpgrade == null) return 0;
            if (NetworkUpgrade.IsUnlocked("RUINED_MACHINE3")) return 3;
            if (NetworkUpgrade.IsUnlocked("RUINED_MACHINE2")) return 2;
            return NetworkUpgrade.IsUnlocked("RUINED_MACHINE1") ||
                NetworkUpgrade.IsUnlocked("RUINED_MACHINE_UNLOCK") ? 1 : 0;
        }

        internal static string ReplacementFor(string region, int tier)
        {
            if (region == "scrap" && tier >= 1) return Small;
            if (region == "electronics" && tier >= 2) return Medium;
            if (region == "vehicles" && tier >= 3) return Large;
            return null;
        }

        internal static float[] NativeChances()
        {
            var field = AccessTools.Field(typeof(ScavHelper), "RUINED_MACHINE_FIND_CHANCE");
            return field == null ? null : field.GetValue(null) as float[];
        }
    }
}
