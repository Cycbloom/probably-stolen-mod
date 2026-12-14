using System;
using System.Collections.Generic;

namespace DumpingGroundMap
{
    internal static partial class Tuning
    {
        private const string BalanceSection = "dgm_settings_section_balance";
        private static Dictionary<string, ConfigEntry<int>> balance;

        internal const string RewardStepKey = "reward_step";

        private static void RegisterReputationOptions(ModConfig config)
        {
            signReputation = config.Define("sign_reputation", true, BalanceSection,
                delegate { return Copy.Get("balance_sign_reputation"); },
                delegate { return Copy.Get("balance_sign_detail"); }, false);
            DefineBalance(config, "waste_loss", 1, 0, 20);
        }

        private static ConfigEntry<bool> signReputation;
        internal static bool SignReputationEnabled { get { return signReputation == null || signReputation.Value; } }
        internal static int RewardStep { get { return Balance(RewardStepKey, 10); } }

        private static void DefineBalance(ModConfig config, string key, int initial, int min, int max, string section = BalanceSection)
        {
            Func<string> label = delegate { return Copy.Get("balance_" + key); };
            bool slider = key == RewardStepKey;
            var entry = config.Define(key, initial, section, label,
                slider ? (int?)min : null, slider ? (int?)max : null,
                delegate
                {
                    string description = slider
                        ? Copy.Get("balance_reward_detail", NativeSettings.RewardPreview * 3)
                        : label();
                    return description + " " + Copy.Get("balance_range_default", min, max, initial);
                }, false);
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
