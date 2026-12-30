using System;
using System.Collections.Generic;

namespace DumpingGroundMap
{
    internal static partial class Tuning
    {
        private const string BalanceSection = "dgm_settings_section_balance";
        private static Dictionary<string, ConfigEntry<int>> balance;

        internal const string RewardStepKey = "reward_step";

        internal const string GrowthKey = "jackpot_growth_days";
        internal const string BonusKey = "jackpot_bonus_items";
        internal const string ProtectionKey = "outing_protection";
        internal const string IgnoreReputationKey = "ignore_reputation_requirements";
        private static ConfigEntry<bool> ignoreReputation;
        internal static bool IgnoreReputationRequirements { get { return ignoreReputation != null && ignoreReputation.Value; } }
        private static ConfigEntry<bool> regionalEvents, extraVisitor;
        internal static bool RegionalEventsEnabled { get { return regionalEvents == null || regionalEvents.Value; } }
        internal static bool ExtraVisitorEnabled { get { return extraVisitor == null || extraVisitor.Value; } }
        internal static int GrowthDays { get { return Balance(GrowthKey, 5); } }
        internal static bool IsBalanceSlider(string key)
        {
            return key == RewardStepKey || key == GrowthKey || key == BonusKey || key == ProtectionKey;
        }

        private static void RegisterReputationOptions(ModConfig config)
        {
            ignoreReputation = config.Define(IgnoreReputationKey, false, BalanceSection,
                delegate { return Copy.Get("balance_ignore_reputation"); },
                delegate { return Copy.Get("balance_ignore_reputation_detail"); }, false);
            extraVisitor = config.Define("extra_scavenger", true, BalanceSection,
                delegate { return Copy.Get("balance_extra_scavenger"); }, null, false);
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
            bool slider = IsBalanceSlider(key);
            var entry = config.Define(key, initial, section, label,
                slider ? (int?)min : null, slider ? (int?)max : null,
                delegate
                {
                    string description = key == RewardStepKey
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
