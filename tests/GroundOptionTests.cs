using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using DumpingGroundMap;
using HarmonyLib;

internal static class GroundOptionTests
{
    private const string Owner = "test.dumping-ground.optional-ground";
    private static int checks;
    private static ModConfig config;

    internal static int Run()
    {
        var harmony = new Harmony(Owner);
        var tuningState = new Dictionary<FieldInfo, object>();
        foreach (FieldInfo field in typeof(Tuning).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
            if (!field.IsInitOnly && !field.IsLiteral) tuningState[field] = field.GetValue(null);
        var groundState = new Dictionary<FieldInfo, object>();
        foreach (FieldInfo field in typeof(GroundExpand).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
            if (!field.IsInitOnly && !field.IsLiteral) groundState[field] = field.GetValue(null);
        bool enabled = Core.Enabled;
        try
        {
            harmony.Patch(AccessTools.Method(typeof(ModHelper), "GetConfig"),
                transpiler: new HarmonyMethod(typeof(GroundOptionTests), "ConfigBody"));
            foreach (string method in new[] { "Log", "Warning", "Error" })
                harmony.Patch(AccessTools.Method(typeof(ModLog), method),
                    prefix: new HarmonyMethod(typeof(GroundOptionTests), "Ignore"));

            Check(!Tuning.GroundEnabled, "pre-Init defaults do not claim the Ground");
            // Register real native config entries, without reading/writing user files.
            var option = Load(null);
            CheckSettingsLayout();
            CheckBalanceOptions();
            Check(option != null && !option.Value && !option.Default && !Tuning.GroundEnabled,
                "missing new key in old config defaults off despite saved expanded dimensions");
            Check(option.RequiresRestart && option.Section == Tuning.GroundSection,
                "native toggle is grouped under Ground and advertises restart");
            Check(option.Label() == Copy.Get("tuning_enable_ground_expansion")
                && option.Tooltip() == Copy.Get("tuning_ground_expansion_optional_restart"),
                "native toggle uses localized label and safety instructions");
            Check(Tuning.GroundWidth == 19 && Tuning.GroundHeight == 31,
                "upgrade retains old dimension preferences without enabling expansion");
            var reputation = (ConfigEntry<int>)config.Get(Tuning.ReputationValuePerPointKey);
            var priceDrop = (ConfigEntry<bool>)config.Get(Tuning.JackpotPriceDropKey);
            Check(priceDrop.Default && Tuning.JackpotPriceDropEnabled && !priceDrop.RequiresRestart,
                "jackpot price drops default on for existing configurations");
            priceDrop.Set(false);
            Check(!Tuning.JackpotPriceDropEnabled, "the price drop can be disabled independently");
            priceDrop.Reset();
            Check(reputation != null && !reputation.HasRange && !reputation.RequiresRestart
                && reputation.Default == 100 && Tuning.ReputationValuePerPoint == 100,
                "missing reputation key defaults to 100 with native exact integer input");
            reputation.Set(375);
            Check(Tuning.ReputationValuePerPoint == 375 && reputation.Serialize() == "375",
                "native Apply can persist an exact custom cost");
            reputation.Set(0);
            Check(Tuning.ReputationValuePerPoint == 100 && reputation.Value == 100,
                "non-positive input falls back to 100");
            option = Load(null, "250");
            Check(Tuning.ReputationValuePerPoint == 250, "a custom cost survives reloading the native config");
            var bypass = (ConfigEntry<bool>)config.Get(Tuning.IgnoreReputationKey);
            Check(!bypass.Default && !bypass.RequiresRestart && !Tuning.IgnoreReputationRequirements
                && bypass.Section == reputation.Section && bypass.Label() == Copy.Get("balance_ignore_reputation")
                && bypass.Tooltip() == Copy.Get("balance_ignore_reputation_detail"), "reputation bypass is opt-in");
            long stored = Reputation.TotalValue;
            int peak = Reputation.RegionPoints;
            bypass.Set(true);
            Check(Reputation.PerkPoints >= 100 && OutingRules.Unlocked(Reputation.PerkPoints)
                && PerkCatalog.MinorMultiplier(Reputation.PerkPoints) == 1f, "all perk tiers apply");
            foreach (Region area in Region.All) Check(area.Unlocked, "bypass opens " + area.Id);
            bypass.Reset();
            Check(Reputation.TotalValue == stored && Reputation.PerkPoints == Reputation.Points
                && Reputation.RegionPoints == peak, "reset restores earned progress and protected areas");
            var curve = (ConfigEntry<bool>)config.Get(Tuning.ReputationCurveKey);
            Check(!curve.Default && !Tuning.ReputationCurveEnabled && !curve.RequiresRestart
                && curve.Section == reputation.Section && curve.Label() == Copy.Get("tuning_reputation_curve"),
                "the reputation curve is an opt-in toggle under loot settings without restart");
            curve.Set(true);
            Check(Tuning.ReputationCurveEnabled && Tuning.ReputationValuePerPoint == 250,
                "native Apply enables the curve and preserves the existing cost");
            string savedCurve = curve.Serialize();
            curve.Reset();
            Check(!Tuning.ReputationCurveEnabled, "native Reset disables the curve");
            Load(null, "250", savedCurve);
            Check(Tuning.ReputationCurveEnabled, "explicit opt-in survives native config reload");
            option = Load(null, "250");
            option.Set(true);
            Check(Tuning.GroundEnabled, "native Set applies explicit opt-in");
            string serialized = option.Serialize();
            option.Reset();
            Check(!Tuning.GroundEnabled, "native Reset returns the toggle to off");
            AccessTools.Method(typeof(ConfigEntry<bool>), "TryDeserialize").Invoke(option, new object[] { serialized });
            Check(Tuning.GroundEnabled, "native boolean serialization round-trips explicit opt-in");
            option.Reset();
            Tuning.ApplyGroundPreset(16, 13);
            Check(!Tuning.GroundEnabled, "size presets cannot implicitly reenable Ground expansion");

            option = Load("true");
            Check(Tuning.GroundEnabled, "saved explicit opt-in survives config re-registration");
            option = Load("false");
            Check(!Tuning.GroundEnabled, "saved opt-out remains off");

            // These intentionally uninitialized Unity objects throw if dereferenced.
            // Disabled entry points must return before any Unity/window/grid access.
            var entry = (EmporiumEntry)FormatterServices.GetUninitializedObject(typeof(EmporiumEntry));
            Core.Enabled = true;
            AccessTools.Field(typeof(GroundExpand), "applied").SetValue(null, true);
            AccessTools.Field(typeof(GroundExpand), "appliedOwner").SetValue(null, entry);
            GroundExpand.SetVisible(true);
            GroundExpand.Apply(entry);
            GroundExpand.Relayout(entry);
            Check(true, "off bypasses resizing and relayout even for an owned visible ground");
            AccessTools.Method(typeof(AfterhourGroundShowPatch), "Postfix").Invoke(null, new object[] { entry });
            AccessTools.Method(typeof(AfterhourGroundLayoutPatch), "Postfix").Invoke(null, new object[] { entry });
            AccessTools.Method(typeof(AfterhourGroundPatch), "Postfix").Invoke(null, new object[] { entry });
            Check(!GroundExpand.Visible, "Show/Validate/Setup stay safe with expansion off; setup clears ownership");
            option.Set(true);
            GroundExpand.Relayout(entry);
            Check(true, "opt-in cannot move an unowned ground, including the furnace path");
            AccessTools.Field(typeof(GroundExpand), "applied").SetValue(null, true);
            AccessTools.Field(typeof(GroundExpand), "appliedOwner").SetValue(null,
                FormatterServices.GetUninitializedObject(typeof(EmporiumEntry)));
            GroundExpand.Relayout(entry);
            Check(true, "ownership from a different entry cannot authorize relayout");
            Core.Enabled = false;
            GroundExpand.Apply(entry);
            GroundExpand.Relayout(entry);
            Check(true, "disabled mod cannot change Ground even with opt-in saved");
            Console.WriteLine("PASS: " + checks + " optional-Ground checks (native config upgrade/apply/reset, presets, disabled hooks and ownership)");
            return checks;
        }
        finally
        {
            harmony.UnpatchAll(Owner);
            foreach (var pair in tuningState) pair.Key.SetValue(null, pair.Value);
            foreach (var pair in groundState) pair.Key.SetValue(null, pair.Value);
            Core.Enabled = enabled; config = null;
        }
    }

    private static void CheckSettingsLayout()
    {
        var entries = (List<ConfigEntry>)AccessTools.Field(typeof(ModConfig), "entries").GetValue(config);
        string[] groups = { "loot", "prizes", "balance", "ground", "integration", "debug" };
        string[] rows =
        {
            "regional_events specialty junk_percent high_percent crate_percent keycard_percent reward_step",
            "stash_cap stash_window_enabled jackpot_growth_days jackpot_bonus_items jackpot_price_drop minor_percent minor_window_enabled minor_value",
            "reputation_value_per_point reputation_curve ignore_reputation_requirements extra_scavenger sign_reputation waste_loss reputation_pop helper_fee outing_fee outing_attempts outing_protection",
            "ground_enabled ground_align ground_width ground_height",
            "foreign_loot_enabled foreign_loot_share_cap foreign_loot_vanilla",
            "debug_enabled debug_points perf_log"
        };
        int index = 0;
        for (int i = 0; i < groups.Length; i++)
        {
            string section = "dgm_settings_section_" + groups[i];
            Check(Tuning.IsSectionKey(section), "localized section " + section);
            foreach (string key in rows[i].Split(' '))
            {
                Check(entries[index].Key == key && entries[index].Section == section, "settings layout " + key);
                index++;
            }
        }
        Check(index == entries.Count, "all entries assigned once");
        string[] costs = Reputation.CostPreview(200).Split('\n');
        Check(costs.Length == 6 && costs[0].EndsWith("160") && costs[5].StartsWith("100–199")
            && costs[5].EndsWith("400"), "cost table scales all tiers");
        Check(Reputation.CostPreview(101).Contains(80.8m.ToString("0.##")), "fractional tier cost");
        Check(Reputation.CostPreview(int.MaxValue).EndsWith("4294967294"), "no cost preview overflow");
        var preview = new ReputationExpectationPreview();
        float low = preview.Get(3, new LootSettings(100, 0, 75, 0, 0, 0, 0)).Base;
        float high = preview.Get(3, new LootSettings(100, 0, 75, 0, 0, 0, 30)).Base;
        Check(Math.Abs(low - 12.24f) < 0.01f && Math.Abs(high - 23.256f) < 0.01f
            && Tuning.RewardStep == 10, "pending input refreshes preview without saving");
    }

    private static void CheckBalanceOptions()
    {
        Action<string, int> set = delegate(string key, int value)
        {
            var entry = (ConfigEntry<int>)config.Get(key);
            Check(entry != null && entry.HasRange == Tuning.IsBalanceSlider(key) && !entry.RequiresRestart
                && Tuning.IsSectionKey(entry.Section), "live integer balance entry " + key);
            entry.Set(value);
        };
        var events = (ConfigEntry<bool>)config.Get("regional_events");
        var guest = (ConfigEntry<bool>)config.Get("extra_scavenger");
        Check(events.Default && guest.Default, "weekly events and daily visitor enabled");
        events.Set(false);
        guest.Set(false);
        Check(!Tuning.RegionalEventsEnabled && !Tuning.ExtraVisitorEnabled, "disable optional rewards");
        events.Reset();
        guest.Reset();
        set("outing_protection", 50);
        Check(OutingRules.ProtectedChance(0.2f) == 0.1f, "half injury risk");
        set("outing_protection", 0);
        Check(OutingRules.ProtectedChance(0.2f) == 0.2f, "native injury risk");
        set("jackpot_bonus_items", 0);
        Check(StashFind.BonusItems == 0, "disable follow-up reward");
        set("jackpot_bonus_items", 3);
        Check(StashFind.BonusItems == 3, "three follow-up items");
        var daily = new JackpotDailyState();
        daily.Advance(1, 1f, true, -1);
        daily.Advance(3, 1f, true, -1);
        float before = daily.Chance;
        set("jackpot_growth_days", 14);
        daily.Advance(3, 1f, true, -1);
        Check(daily.Chance == before && daily.MissDays == 0, "preserve odds when duration changes");
        daily.Advance(16, 1f, true, -1);
        Check(daily.Chance < 1 && daily.Chance > before, "long growth");
        daily.Advance(17, 1f, true, -1);
        Check(daily.Chance == 1, "fourteen days to cap");
        set("jackpot_growth_days", 1);
        daily.Advance(18, 1f, true, 17);
        Check(daily.Chance == 0.5f, "win still halves odds");
        daily.Advance(19, 1f, true, -1);
        Check(daily.Chance == 1, "single day to cap");
        foreach (string key in new[] { "outing_protection", "jackpot_bonus_items", "jackpot_growth_days" })
            ((ConfigEntry<int>)config.Get(key)).Reset();
        Check(OutingRules.ProtectedChance(0.2f) == 0 && StashFind.BonusItems == 1 && Tuning.GrowthDays == 5,
            "restore original balance");
        var reward = (ConfigEntry<int>)config.Get(Tuning.RewardStepKey);
        Check(reward.HasRange && Convert.ToInt32(reward.Min) == 0 && Convert.ToInt32(reward.Max) == 30
            && reward.Default == 10, "native 0-30 integer slider");
        var helper = (ConfigEntry<int>)config.Get("helper_fee");
        Check(helper.Tooltip().Contains(Copy.Get("balance_range_default", 0, 1000, 50)),
            "localized default and range in numeric tooltips");
        var sign = (ConfigEntry<bool>)config.Get("sign_reputation");
        Check(sign.Default && Tuning.SignReputationEnabled, "sign bonus enabled by default");
        var predictions = new List<ValueTuple<string, int, string>>
        {
            ValueTuple.Create("rm_scav", 45, "sign_ruined_machine"),
            ValueTuple.Create("rm_scav", 90, "sign_ruined_machine")
        };
        sign.Set(false);
        RuinedMachineSignPatch.ApplyReputation(predictions, 200);
        Check(predictions[0].Item2 == 45 && predictions[1].Item2 == 90, "disabled sign stays native");
        sign.Reset();
        RuinedMachineSignPatch.ApplyReputation(predictions, 200);
        Check(predictions[0].Item2 == 75 && predictions[1].Item2 == 90, "preserve higher native chance");
        var preview = new ReputationExpectationPreview();
        var cache = new LootTableCache();
        Check(Tuning.RewardStep == 10, "default stage bonus");
        foreach (int step in new[] { 0, 10, 30 })
        {
            set("reward_step", step);
            var settings = new LootSettings(100, 0, 75, 0, 0);
            for (int stage = 1; stage <= 3; stage++)
            {
                float target = 12.24f * (1 + stage * step / 100f);
                Check(Math.Abs(preview.Get(stage, settings).Base - target) < 0.01f, "preview tracks stage bonus");
                Check(PerkCatalog.For(stage * 20).Description.Contains((stage * step).ToString()),
                    "perk description shows cumulative bonus");
            }
            foreach (Region region in Region.All)
                foreach (int specialty in new[] { 25, 50, 75, 100 })
                {
                    var snapshot = new LootSettings(100, 0, specialty, 0, 0);
                    float expected = 12.24f * (1 + 3 * step / 100f);
                    // The pump's fixed container mix sets a floor even with growth disabled.
                    if (region.Id == "water" && specialty == 100 && step == 0)
                    {
                        expected = 13.45017f;
                        Check(Math.Abs(cache.Get(region, snapshot, false, 1, 20).Ev - expected) < 0.01f,
                            "pump floor at unlock");
                    }
                    float actual = cache.Get(region, snapshot, false, 1, 60).Ev;
                    Check(Math.Abs(actual - expected) < 0.01f, "target " + region.Id + " step=" + step
                        + " spec=" + specialty + " ev=" + actual);
                }
        }
        set("reward_step", 31);
        Check(Tuning.RewardStep == 30, "stage bonus capped");
        ((ConfigEntry<int>)config.Get("reward_step")).Reset();
        set("helper_fee", 99);
        set("outing_fee", 37);
        set("outing_attempts", 4);
        Check(ScavHelperService.Fee == 99 && OutingRules.Fee == 37 && OutingRules.Attempts(3, true) == 7,
            "service overrides");
        set("waste_loss", 0);
        Check(NuclearWaste.BasePointsPerBarrel == 0, "optional waste penalty");
        foreach (string key in new[] { "helper_fee", "outing_fee", "outing_attempts", "waste_loss" })
            ((ConfigEntry<int>)config.Get(key)).Reset();
    }

    private static ConfigEntry<bool> Load(string saved, string reputationCost = null, string reputationCurve = null)
    {
        config = (ModConfig)Activator.CreateInstance(typeof(ModConfig), BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.NonPublic, null, new object[] { Core.Id }, null);
        var raw = (Dictionary<string, string>)AccessTools.Field(typeof(ModConfig), "rawValues").GetValue(config);
        raw[Tuning.GroundWidthKey] = "19"; raw[Tuning.GroundHeightKey] = "31";
        if (saved != null) raw[Tuning.GroundEnabledKey] = saved;
        if (reputationCost != null) raw[Tuning.ReputationValuePerPointKey] = reputationCost;
        if (reputationCurve != null) raw[Tuning.ReputationCurveKey] = reputationCurve;
        AccessTools.Field(typeof(Tuning), "initialized").SetValue(null, false);
        AccessTools.Field(typeof(Tuning), "hasLive").SetValue(null, false);
        Tuning.Init();
        // Detach the filesystem owner; actual Unity JSON/file saving needs the game.
        foreach (ConfigEntry entry in (List<ConfigEntry>)AccessTools.Field(typeof(ModConfig), "entries").GetValue(config))
            AccessTools.Field(typeof(ConfigEntry), "<Config>k__BackingField").SetValue(entry, null);
        return (ConfigEntry<bool>)AccessTools.Field(typeof(Tuning), "groundEnabledEntry").GetValue(null);
    }
    // Bypass native config lookup; Unity config loading cannot run in standalone CLR.
    private static IEnumerable<CodeInstruction> ConfigBody(IEnumerable<CodeInstruction> instructions)
    {
        yield return new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(GroundOptionTests), "config"));
        yield return new CodeInstruction(OpCodes.Ret);
    }
    private static bool Ignore() { return false; }
    private static void Check(bool condition, string message)
    {
        ++checks; if (!condition) throw new Exception(message);
    }
}
