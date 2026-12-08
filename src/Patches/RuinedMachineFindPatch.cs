using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DumpingGroundMap
{
    [HarmonyPatch]
    internal static class RuinedMachineFindPatch
    {
        internal static readonly string[] ItemIds =
        {
            "ruined_machine_small", "ruined_machine_medium", "ruined_machine_large"
        };

        private static FieldInfo chanceField;

        private static bool Prepare() { return TargetMethod() != null; }

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(ScavHelper), "AddRuinedMachineFinds");
        }

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var body = new List<CodeInstruction>(instructions);
            chanceField = null;
            var chances = AccessTools.Field(typeof(ScavHelper), "RUINED_MACHINE_FIND_CHANCE");
            var roll = AccessTools.Method(typeof(RNG), "Roll", new[] { typeof(float) });
            if (chances != null)
            {
                for (int i = 3; i < body.Count; ++i)
                {
                    if (!body[i - 3].LoadsField(chances) || !body[i - 2].IsLdloc() ||
                        body[i - 1].opcode != OpCodes.Ldelem_R4 || !body[i].Calls(roll))
                        continue;

                    CodeInstruction loadIndex = new CodeInstruction(body[i - 2].opcode, body[i - 2].operand);
                    loadIndex.labels.AddRange(body[i].labels);
                    loadIndex.blocks.AddRange(body[i].blocks);
                    body[i].labels.Clear();
                    body[i].blocks.Clear();
                    body[i].operand = AccessTools.Method(typeof(RuinedMachineFindPatch), "Roll");
                    body.Insert(i, loadIndex);
                    chanceField = chances;
                    return body;
                }
            }

            ModLogger.Warning("Could not find the ruined machine chance roll. The game will use its usual chances.");
            return body;
        }

        private static bool Roll(float percent, int size)
        {
            Region region = Picker.ChosenRegion;
            if (Core.Enabled && region != null && Picker.IsAtDump(MapUIManager.Instance))
                percent = ChanceFor(region.Id, size, percent);
            return RNG.Roll(percent);
        }

        internal static float ChanceFor(string region, int size, float percent)
        {
            float multiplier = 1f;
            switch (region)
            {
                case "scrap":
                    if (size == 0) multiplier = 2f;
                    if (size == 1) multiplier = 1.5f;
                    break;
                case "electronics":
                    if (size == 0 || size == 2) multiplier = 1.5f;
                    if (size == 1) multiplier = 3f;
                    break;
                case "vehicles":
                    if (size == 1) multiplier = 2f;
                    if (size == 2) multiplier = 4f;
                    break;
            }
            return System.Math.Min(100f, percent * multiplier);
        }

        internal static float[] UnlockedChances()
        {
            if (chanceField == null || !PlayerStore.HasInstance)
                return null;

            int tier = NetworkUpgrade.IsUnlocked("RUINED_MACHINE3") ? 3
                : NetworkUpgrade.IsUnlocked("RUINED_MACHINE2") ? 2
                : NetworkUpgrade.IsUnlocked("RUINED_MACHINE1") ||
                  NetworkUpgrade.IsUnlocked("RUINED_MACHINE_UNLOCK") ? 1 : 0;
            if (tier == 0) return null;
            var vanilla = chanceField.GetValue(null) as float[];
            if (vanilla == null) return null;

            var result = new float[System.Math.Min(tier, vanilla.Length)];
            System.Array.Copy(vanilla, result, result.Length);
            return result;
        }
    }
}
