using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace DumpingGroundMap
{
    [HarmonyPatch]
    internal static class RuinedMachineSignPatch
    {
        private static int MaxChance { get { return Tuning.Balance("sign_cap", 75); } }
        private static int PointsPerStep { get { return Tuning.Balance("sign_step", 20); } }
        private static int BonusPerStep { get { return Tuning.Balance("sign_bonus", 3); } }

        private static bool Prepare()
        {
            var method = TargetMethod();
            return method != null && method.ReturnType == typeof(List<ValueTuple<string, int, string>>);
        }

        private static MethodInfo TargetMethod()
        {
            return AccessTools.Method(typeof(ShowcaseHelper), "GetDisplayCasePrediction", Type.EmptyTypes);
        }

        private static void Postfix(List<ValueTuple<string, int, string>> __result)
        {
            if (Core.Enabled) ApplyReputation(__result, Reputation.Points);
        }

        internal static void ApplyReputation(List<ValueTuple<string, int, string>> predictions, int points)
        {
            int bonus = Math.Min(points, Reputation.MaxPoints) / PointsPerStep * BonusPerStep;
            if (predictions == null || bonus <= 0) return;

            for (int i = 0; i < predictions.Count; i++)
            {
                var prediction = predictions[i];
                if (prediction.Item1 != "rm_scav" || prediction.Item3 != "sign_ruined_machine") continue;
                if (prediction.Item2 >= MaxChance) continue;

                prediction.Item2 = Math.Min(MaxChance, prediction.Item2 + bonus);
                predictions[i] = prediction;
            }
        }
    }
}
