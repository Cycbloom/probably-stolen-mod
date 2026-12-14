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
            signReputation = config.Define("sign_reputation", true, BalanceSection,
                delegate { return Copy.Get("balance_sign_reputation"); },
                delegate { return Copy.Get("balance_sign_detail"); }, false);
            DefineBalance(config, "reward_step", 10, 0, 30);
            DefineBalance(config, "helper_fee", 50, 0, 1000);
            DefineBalance(config, "outing_fee", 20, 0, 1000);
            DefineBalance(config, "outing_attempts", 2, 0, 20);
            DefineBalance(config, "waste_loss", 1, 0, 20);
        }

        private static ConfigEntry<bool> signReputation;
        internal static bool SignReputationEnabled { get { return signReputation == null || signReputation.Value; } }
        internal static int RewardStep { get { return Balance("reward_step", 10); } }

        private static void DefineBalance(ModConfig config, string key, int initial, int min, int max)
        {
            Func<string> label = delegate { return Copy.Get("balance_" + key); };
            var entry = config.Define(key, initial, BalanceSection, label, null, null,
                delegate { return (key == "reward_step" ? Copy.Get("balance_reward_detail", RewardStep * 3) : label()) + " (" + min + "–" + max + ", ↺ " + initial + ")"; }, false);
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
