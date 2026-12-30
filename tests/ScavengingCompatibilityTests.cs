using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using DumpingGroundMap;
using HarmonyLib;

internal static class ScavengingCompatibilityTests
{
    private static int checks, captures, events, counted;
    private static string replacement;
    private static bool cancel;
    private static List<LootEntry> captured;
    private const string Owner = "test.dumping-ground.compatibility";
    internal static int Run()
    {
        ProjectionRules();
        ExtraDrawRules();
        ScopeRules();
        FurnaceLayout();
        StoppedPartnerRules();
        CashierLayoutRules();
        ArtisanRewardPackRules();
        foreach (bool partnerFirst in new[] { true, false }) PatchRules(partnerFirst);
        Console.WriteLine("PASS: " + checks + " scavenging compatibility checks (regional snapshots, reward packs, native hooks, both load orders)");
        return checks;
    }

    private static void ArtisanRewardPackRules()
    {
        // Unity inventory placement is isolated from the batch calculation.
        var rewards = new List<object>();
        var sizes = new List<int>();
        var pack = new object();
        int allowed = 2;
        Func<string, string, int, object> createPack = delegate(string output, string item, int size)
        {
            Check(output == "artisan_workshop_" + item + "_pack",
                "use the Artisan container for the actual reward item");
            sizes.Add(size);
            return allowed-- > 0 ? pack : null;
        };

        Check(ArtisanRewardPacks.AddPacks(rewards, "printer_plastic", 9, createPack) == 9
            && rewards.Count == 2 && sizes.Count == 2 && sizes[0] == 6 && sizes[1] == 3,
            "a remainder at half capacity makes a second pack");

        rewards.Clear();
        sizes.Clear();
        allowed = 1;
        Check(ArtisanRewardPacks.AddPacks(rewards, "printer_plastic", 9, createPack) == 6
            && rewards.Count == 1 && sizes.Count == 2,
            "a failed second pack leaves three loose items to award");

        rewards.Clear();
        sizes.Clear();
        Check(ArtisanRewardPacks.AddPacks(rewards, "printer_plastic", 5, createPack) == 0
            && rewards.Count == 0 && sizes.Count == 1,
            "a missing or unfillable first pack leaves the entire batch to award loose");

        sizes.Clear();
        allowed = 1;
        Check(ArtisanRewardPacks.AddPacks(rewards, "printer_plastic", 8, createPack) == 6
            && rewards.Count == 1 && sizes.Count == 1 && sizes[0] == 6,
            "two printer plastics past the recipe capacity remain loose");

        sizes.Clear();
        allowed = 2;
        Check(ArtisanRewardPacks.AddPacks(rewards, "scrap_metal", 3, createPack) == 0
            && ArtisanRewardPacks.AddPacks(rewards, "scrap_metal", 4, createPack) == 4
            && sizes.Count == 1 && sizes[0] == 4, "an eight-item recipe starts at four");

        sizes.Clear();
        Check(ArtisanRewardPacks.AddPacks(rewards, "energy_drink", 4, createPack) == 0
            && ArtisanRewardPacks.AddPacks(rewards, "energy_drink", 5, createPack) == 5
            && sizes.Count == 1 && sizes[0] == 5, "an odd recipe capacity rounds the halfway mark up");

        sizes.Clear();
        Check(ArtisanRewardPacks.AddPacks(rewards, "printer_plastic", 2, createPack) == 0
            && ArtisanRewardPacks.AddPacks(rewards, "water_filter", 4, createPack) == 0
            && sizes.Count == 0, "below-half batches and consuming recipes stay loose");
    }

    /// <summary>
    /// 技能额外抽取只走普通/外来槽：不能出现贵重品、80 档补给箱或 100 档钥匙卡。
    /// </summary>
    private static void ExtraDrawRules()
    {
        Check(!ExtraDrawScope.TakeExtra(), "draws outside a search stay base draws");
        ExtraDrawScope.BeginSearch();
        Check(!ExtraDrawScope.TakeExtra(), "first draw in a search is the base draw");
        Check(ExtraDrawScope.TakeExtra(), "second draw in the same search is an extra draw");
        Check(ExtraDrawScope.TakeExtra(), "later draws stay extra");
        ExtraDrawScope.EndSearch();
        Check(!ExtraDrawScope.TakeExtra(), "scope ends with the search");
        ExtraDrawScope.BeginSearch();
        ExtraDrawScope.TakeExtra();
        ExtraDrawScope.BeginSearch();
        Check(!ExtraDrawScope.TakeExtra(), "nested search starts its own base draw");
        ExtraDrawScope.EndSearch();
        Check(ExtraDrawScope.TakeExtra(), "outer search keeps counting after a nested search");
        ExtraDrawScope.EndSearch();

        foreach (Region region in Region.All)
        {
            EffectiveTable table = LootCalculator.Build(region, LootPreset.For(0).Settings, true, 0.5f, 100);
            for (int step = 0; step <= 20; ++step)
            {
                int index = table.PickOrdinaryIndex(step / 20f);
                Check(index >= 0, "every region has an ordinary slot for extra draws");
                LootKind kind = table.Slots[index].Kind;
                Check(kind == LootKind.Ordinary || kind == LootKind.Foreign,
                    "extra draws never pick valuables, supply crates or keycards");
            }
            Check(table.FallbackOrdinaryIndex() >= 0, "extra draw fallback finds an ordinary slot");
        }
    }

    private static void Check(bool condition, string message)
    {
        ++checks;
        if (!condition) throw new Exception("Scavenging compatibility: " + message);
    }

    private static void ProjectionRules()
    {
        foreach (Region region in Region.All)
        foreach (bool unlocked in new[] { false, true })
        {
            EffectiveTable table = LootCalculator.Build(region, LootPreset.For(0).Settings, unlocked, 0.5f, unlocked ? 100 : 0);
            foreach (string source in new[] { "dumpingGroundMedical", "householdTable", "makeshiftWeaponTable" })
            {
                List<LootEntry> projected = RegionalPoolProjection.Build(table, source, 1000f);
                double expectedTotal = 0d;
                Dictionary<string, double> expected = new Dictionary<string, double>();
                for (int i = 0; i < table.Count; ++i)
                {
                    string originalSource = ScavLoot.SourceTable(LootVariants.RealId(table.Items[i]));
                    bool matches = originalSource == source || (source == "dumpingGroundMedical" && originalSource == "medicalTable");
                    if (table.Slots[i].Kind != LootKind.Ordinary || !matches || table.Probs[i] <= 0f) continue;
                    string real = LootVariants.RealId(table.Items[i]);
                    double weight;
                    expected.TryGetValue(real, out weight);
                    expected[real] = weight + table.Probs[i];
                    expectedTotal += table.Probs[i];
                }
                Check(projected.Count == expected.Count, "projection contains only active ordinary items in this region/category");
                double sum = 0d;
                foreach (LootEntry entry in projected)
                {
                    Check(expected.ContainsKey(entry.id), "projection does not import vanilla items or locked valuables");
                    Check(Math.Abs(entry.weight / 1000d - expected[entry.id] / expectedTotal) < 0.00001d, "regional relative odds preserved");
                    sum += entry.weight;
                }
                Check(projected.Count == 0 || Math.Abs(sum - 1000d) < 0.01d, "skill overlay uses the native table's weight scale");
            }
        }
        EffectiveTable water = LootCalculator.Build(Region.All[7], LootPreset.For(0).Settings, false);
        int half = Array.IndexOf(water.Items, WaterSupplyPack.HalfTest);
        Check(half >= 0, "water fixture contains the partial supply pack");
        Check(RegionalPoolProjection.RestoreVariant(water, half, "water_test_container", () => { throw new Exception("unnecessary reroll"); }) == WaterSupplyPack.HalfTest, "unchanged real ID preserves partial pack without rerolling");
        Check(RegionalPoolProjection.RestoreVariant(water, half, "skill_new_item", () => 0f) == "skill_new_item", "new skill candidate survives");
        Check(RegionalPoolProjection.RestoreVariant(water, half, null, () => 0f) == null, "subscriber cancellation survives");
        Check(RegionalPoolProjection.Build(water, "householdTable", 0f).Count == 0, "empty native table safely bypasses overlay");
    }

    private static void ScopeRules()
    {
        var original = new List<LootEntry> { new LootEntry("toothpaste", 100f, "test") };
        List<LootEntry> snapshot;
        string token;
        Check(!RegionalRollScope.TrySnapshot("householdTable", out snapshot), "no scope outside a delegated roll");
        using (RegionalRollScope.Enter("householdTable", "toothpaste", original))
        {
            Check(RegionalRollScope.TrySnapshot("householdTable", out snapshot), "matching table gets a snapshot");
            snapshot[0].weight = 1f;
            Check(original[0].weight == 100f, "snapshot mutations cannot alter the source");
            Check(!RegionalRollScope.TryTake("householdTable", "anotherGroup", out token), "unrelated groups are untouched");
            try
            {
                using (RegionalRollScope.Enter("makeshiftWeaponTable", "box_cutter", original))
                {
                    Check(!RegionalRollScope.TrySnapshot("householdTable", out snapshot), "nested roll hides parent context");
                    throw new InvalidOperationException("synthetic roll failure");
                }
            }
            catch (InvalidOperationException) { }
            Check(RegionalRollScope.TrySnapshot("householdTable", out snapshot), "exception restores parent scope");
            Check(RegionalRollScope.TryTake("householdTable", "dumpingGroundTG", out token) && token == "toothpaste", "one draw consumes its preset");
            Check(!RegionalRollScope.TryTake("householdTable", "dumpingGroundTG", out token), "nested event draws cannot consume it twice");
            Check(!RegionalRollScope.TrySnapshot("householdTable", out snapshot), "event listeners see the normal registry after consumption");
        }
        Check(!RegionalRollScope.TrySnapshot("householdTable", out snapshot), "scope is gone after returning");
    }

    private static void FurnaceLayout()
    {
        foreach (float[] size in new[] {
            new[] {1280f, 720f}, new[] {1920f, 1080f}, new[] {2560f, 1440f},
            new[] {960f, 540f}, new[] {1280f, 1024f}, new[] {800f, 600f} })
        {
            float scale = Math.Min(size[0] / 1920f, size[1] / 1080f);
            float left = FurnaceLayoutRules.ReserveLeft(8f, size[0], size[1], 531f, 373f, 8f);
            // Independently apply the third-party Tick visibility formula.
            float body = Math.Min(360f * scale, Math.Min(left - 12f * scale, 373f * 96f / 88f));
            Check(body >= 64f * scale, "left-aligned ground leaves furnace visible at " + size[0] + "x" + size[1]);
            Check(left + 531f <= size[0] - 8f, "ground remains inside canvas after reserving furnace space");
            float right = size[0] - 531f - 8f;
            Check(FurnaceLayoutRules.ReserveLeft(right, size[0], size[1], 531f, 373f, 8f) == right, "sufficient right-aligned space is preserved");
        }
        float reported = FurnaceLayoutRules.ReserveLeft(8f, 1280f, 720f, 531f, 373f, 8f);
        Check(Math.Abs(reported - 256f) < 0.01f, "reported 1280x720 layout reserves full furnace lane");
        Check(FurnaceLayoutRules.ReserveLeft(8f, 500f, 300f, 490f, 250f, 8f) <= 10f, "tiny canvases never push ground outside viewport");
    }

    private static HarmonyMethod Method(string name) { return new HarmonyMethod(AccessTools.Method(typeof(ScavengingCompatibilityTests), name)); }

    private static bool cashierRunning;

    private static bool CashierRunningPrefix(string __0, ref bool __result)
    {
        __result = __0 == "better-cashier" && cashierRunning;
        return false;
    }

    private static void CashierLayoutRules()
    {
        var harmony = new Harmony(Owner);
        try
        {
            harmony.Patch(AccessTools.Method(typeof(ModHelper), "IsModRunning"), prefix: Method("CashierRunningPrefix"));
            cashierRunning = false;
            Check(ClientReasonPatch.UseVanillaNameLayout(), "Use vanilla layout without Better Cashier");
            cashierRunning = true;
            for (int refresh = 0; refresh < 3; refresh++)
                Check(!ClientReasonPatch.UseVanillaNameLayout(), "Leave name placement to Better Cashier on every refresh");
            cashierRunning = false;
            Check(ClientReasonPatch.UseVanillaNameLayout(), "Restore vanilla layout when Better Cashier stops");
        }
        finally { harmony.UnpatchAll(Owner); }
    }

    private static bool betterRunning;
    private static int betterCalls;

    private static void StoppedPartnerRules()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        FieldInfo methodField = typeof(BetterScavengingBridge).GetField("tryRoll", flags);
        FieldInfo probedField = typeof(BetterScavengingBridge).GetField("probed", flags);
        object oldMethod = methodField.GetValue(null), oldProbed = probedField.GetValue(null);
        var harmony = new Harmony(Owner);
        try
        {
            harmony.Patch(AccessTools.Method(typeof(ModHelper), "IsModRunning"), prefix: Method("BetterRunningPrefix"));
            methodField.SetValue(null, AccessTools.Method(typeof(ScavengingCompatibilityTests), "BetterTryRoll"));
            probedField.SetValue(null, true);
            betterCalls = 0;
            betterRunning = true;
            string item;
            Check(BetterScavengingBridge.TryRoll(out item) && item == "audit_crate" && betterCalls == 1,
                "Running Better Scavenging can use its cached roll method");
            betterRunning = false;
            Check(!BetterScavengingBridge.Available, "Stopped partner is unavailable even with a cached method");
            Check(!BetterScavengingBridge.TryRoll(out item) && item == null && betterCalls == 1,
                "Stopping the partner prevents further calls into its cached method");
            betterRunning = true;
            Check(BetterScavengingBridge.TryRoll(out item) && betterCalls == 2,
                "Running partner can resume without retaining a stopped-state result");
        }
        finally
        {
            harmony.UnpatchAll(Owner);
            methodField.SetValue(null, oldMethod);
            probedField.SetValue(null, oldProbed);
        }
    }

    private static bool BetterRunningPrefix(string __0, ref bool __result)
    {
        Check(__0 == "better_scavenging", "Bridge checks its partner's mod ID");
        __result = betterRunning;
        return false;
    }

    private static bool BetterTryRoll(string group, out string item)
    {
        ++betterCalls;
        item = "audit_crate";
        return true;
    }

    private static HarmonyMethod WithRealOrdering(Type patch, string name, string probe)
    {
        var method = new HarmonyMethod(AccessTools.Method(patch, name));
        method.method = AccessTools.Method(typeof(ScavengingCompatibilityTests), probe);
        return method;
    }

    private static void PatchRules(bool partnerFirst)
    {
        var own = new Harmony(Owner);
        var partner = new Harmony(ScavengingExpansionBridge.HarmonyId);
        MethodInfo roll = AccessTools.Method(typeof(LootRegistry), "RollInternal");
        MethodInfo spawn = AccessTools.Method(typeof(ScavengingCompatibilityTests), "SpawnProbe");
        MethodInfo search = AccessTools.Method(typeof(ScavengingCompatibilityTests), "SearchProbe");
        Action installOwn = delegate {
            own.CreateClassProcessor(typeof(RegionalSkillPoolPatch)).Patch();
            own.CreateClassProcessor(typeof(RegionalSkillRollPatch)).Patch();
            own.Patch(spawn, prefix: WithRealOrdering(typeof(DumpingGroundLootPatch), "Prefix", "ReplaceProbe"));
            own.Patch(search, postfix: WithRealOrdering(typeof(ScavengeReputationPatch), "Postfix", "CountProbe"));
        };
        Action installPartner = delegate {
            partner.Patch(roll, prefix: Method("CapturePrefix"), postfix: Method("OverlayPostfix"));
            partner.Patch(spawn, prefix: Method("SpawnCapturePrefix"), postfix: Method("SpawnCapturePostfix"));
            var extra = Method("ExtraLootPostfix"); extra.priority = Priority.Last;
            partner.Patch(search, postfix: extra);
        };
        try
        {
            own.Patch(AccessTools.Method(typeof(LootRegistry), "GetTableEntries"), prefix: Method("NativeEntriesPrefix"));
            own.Patch(AccessTools.Method(typeof(ModHelper), "IsModRunning"), prefix: Method("RunningPrefix"));
            own.Patch(AccessTools.Method(typeof(ModHook), "FireOnLootRolled"), prefix: Method("EventPrefix"));
            own.Patch(AccessTools.Method(typeof(ScavHelper), "EventModifier"), prefix: Method("EventModifierPrefix"));
            if (partnerFirst) { installPartner(); installOwn(); } else { installOwn(); installPartner(); }

            captures = 0;
            Check(SpawnProbe() == "regional" && captures == 1, "discovery state survives the replacement prefix in either load order");
            counted = 0;
            SearchProbe();
            Check(counted == 30, "skill-added loot is counted before reputation in either load order");
            Check(NativeLootEvents.JunkModifier() == -65f, "regional calculation uses the patched native junk modifier");

            EffectiveTable table = LootCalculator.Build(Region.All[7], LootPreset.For(0).Settings, false);
            int index = Array.IndexOf(table.Items, "toothpaste");
            captures = events = 0; replacement = "skill_new_item"; cancel = false;
            Check(ScavengingExpansionBridge.Resolve(table, index) == replacement, "native skill postfix can replace a regional item");
            Check(captures == 1 && events == 1 && captured.Count > 1, "skill receives the regional snapshot and one native loot event");
            Check(captured.TrueForAll(e => e.id != "native_only_item"), "skill never sees the unrelated vanilla pool");
            captures = events = 0; replacement = null;
            Check(ScavengingExpansionBridge.Resolve(table, index) == "toothpaste", "rank-zero/no-overlay path preserves the selected regional item");
            Check(captures == 1 && events == 1, "no-overlay path still fires once");
            cancel = true; replacement = "skill_new_item";
            Check(ScavengingExpansionBridge.Resolve(table, index) == null, "native event cancellation is not replaced by a skill");
        }
        finally { own.UnpatchAll(Owner); partner.UnpatchAll(ScavengingExpansionBridge.HarmonyId); cancel = false; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string SpawnProbe() { return "vanilla"; }
    private static bool ReplaceProbe(ref string __result) { __result = "regional"; return false; }
    private static void SpawnCapturePrefix(ref bool __state) { __state = true; }
    private static void SpawnCapturePostfix(bool __state) { if (__state) ++captures; }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<int> SearchProbe() { return new List<int> { 10 }; }
    private static void ExtraLootPostfix(List<int> __result) { __result.Add(20); }
    private static void CountProbe(List<int> __result) { foreach (int value in __result) counted += value; }
    private static void CapturePrefix(string tableId, ref List<LootEntry> __state) { ++captures; captured = __state = LootRegistry.GetTableEntries(tableId); }
    private static void OverlayPostfix(ref string __result, List<LootEntry> __state) { if (__state != null && replacement != null && __result != null) __result = replacement; }
    private static bool NativeEntriesPrefix(ref List<LootEntry> __result) { __result = new List<LootEntry> { new LootEntry("native_only_item", 1000f, "test") }; return false; }
    private static bool RunningPrefix(ref bool __result) { __result = true; return false; }
    private static bool EventPrefix(LootRollContext context) { ++events; if (cancel) context.itemId = null; return false; }
    private static bool EventModifierPrefix(ref float __result) { __result = -65f; return false; }
}
