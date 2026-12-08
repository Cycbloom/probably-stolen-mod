using HarmonyLib;

namespace DumpingGroundMap
{
    internal static class RuinedMachineLoot
    {
        internal const string Small = "ruined_machine_small";
        internal const string Medium = "ruined_machine_medium";
        internal const string Large = "ruined_machine_large";
        internal static readonly string[] ItemIds = { Small, Medium, Large };
        private static readonly int[] ScrapWeights = { 60, 25, 15 };
        private static readonly int[] ElectronicsWeights = { 25, 60, 15 };
        private static readonly int[] VehicleWeights = { 15, 25, 60 };

        internal static int UnlockedTier()
        {
            if (!PlayerStore.HasInstance || PlayerStore.Instance.networkUpgrade == null) return 0;
            if (NetworkUpgrade.IsUnlocked("RUINED_MACHINE3")) return 3;
            if (NetworkUpgrade.IsUnlocked("RUINED_MACHINE2")) return 2;
            return NetworkUpgrade.IsUnlocked("RUINED_MACHINE1") ||
                NetworkUpgrade.IsUnlocked("RUINED_MACHINE_UNLOCK") ? 1 : 0;
        }

        internal static int[] WeightsFor(string region)
        {
            switch (region)
            {
                case "scrap": return ScrapWeights;
                case "electronics": return ElectronicsWeights;
                case "vehicles": return VehicleWeights;
                default: return null;
            }
        }

        internal static float[] NativeChances()
        {
            var field = AccessTools.Field(typeof(ScavHelper), "RUINED_MACHINE_FIND_CHANCE");
            return field == null ? null : field.GetValue(null) as float[];
        }
    }
}
