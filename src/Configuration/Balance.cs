using System;
using System.Collections.Generic;

namespace DumpingGroundMap
{
    internal static partial class Tuning
    {
        private const string BalanceSection = "dgm_settings_section_balance";
        private static Dictionary<string, ConfigEntry<int>> balance;

        private static void RegisterBalance(ModConfig config)
        {
            balance = new Dictionary<string, ConfigEntry<int>>();
            DefineBalance(config, "jackpot_discount", 20, 1, 95);
            DefineBalance(config, "minor_limit", 12, 1, 40);
            DefineBalance(config, "sign_step", 20, 1, Reputation.MaxPoints);
            DefineBalance(config, "sign_bonus", 3, 0, 100);
            DefineBalance(config, "sign_cap", 75, 0, 100);
            DefineBalance(config, "helper_fee", 50, 0, 1000);
            DefineBalance(config, "outing_fee", 20, 0, 1000);
            DefineBalance(config, "outing_attempts", 2, 0, 20);
            DefineBalance(config, "waste_loss", 1, 0, 20);
            int lower = 0;
            for (int i = 0; i < Reputation.GainTiers.GetLength(0); i++)
            {
                int upper = Reputation.GainTiers[i, 0];
                DefineBalance(config, "curve_cost_" + lower, Reputation.GainTiers[i, 1], 1, 500,
                    lower + "–" + (upper - 1));
                lower = upper;
            }
        }

        private static void DefineBalance(ModConfig config, string key, int initial, int min, int max,
            string interval = null)
        {
            Func<string> label = delegate
            {
                return interval == null ? Copy.Get("balance_" + key) : Copy.Get("balance_curve", interval);
            };
            var entry = config.Define(key, initial, BalanceSection, label, null, null,
                delegate { return label() + " (" + min + "–" + max + ", ↺ " + initial + ")"; }, false);
            balance.Add(key, entry);
            entry.OnChanged += delegate(int value)
            {
                int safe = Math.Max(min, Math.Min(max, value));
                if (safe != value) entry.Set(safe);
                else Invalidated();
            };
            if (entry.Value < min || entry.Value > max) entry.Set(initial);
        }

        internal static int Balance(string key, int fallback)
        {
            ConfigEntry<int> entry;
            return balance != null && balance.TryGetValue(key, out entry) ? entry.Value : fallback;
        }
    }
}
