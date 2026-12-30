using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using DumpingGroundMap;
using HarmonyLib;

internal static class RulesTests
{
    private static int assertions;

    private static int Main(string[] args)
    {
        string binary = Path.GetFullPath(args[0]);
        string managed = Path.GetFullPath(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs request)
        {
            string name = new AssemblyName(request.Name).Name + ".dll";
            string path = name == "DumpingGroundMap.dll" ? binary : Path.Combine(managed, name);
            return File.Exists(path) ? Assembly.Load(File.ReadAllBytes(path)) : null;
        };
        try
        {
            using (var localization = new LocalizationTests())
            {
                assertions += localization.Run();
                assertions += AssetDiagnosticsTests.Run(localization.Tables);
                assertions += DebugToolsTests.Run(localization.Tables);
                assertions += LootJsonTests.Run();
                assertions += SoundFeedbackTests.Run();
                assertions += NuclearWasteTests.Run();
                assertions += GroundOptionTests.Run();
                assertions += ContainerWindowScaleTests.Run();
                assertions += GeorgioGuideTests.Run();
                if (args.Length > 3 && args[3] == "events") WriteRegionalEventReport(args[2]);
                else if (args.Length > 2) WriteBalanceReport(args[2]);
                else Run();
            }
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WriteRegionalEventReport(string path)
    {
        System.Text.StringBuilder csv = new System.Text.StringBuilder();
        csv.AppendLine("reputation,region,native_junk_weight,base_ev,event_ev,uplift,uplift_percent,junk_before,junk_after");
        foreach (int points in new[] { 0, 20, 40, 60, 80 })
        foreach (Region region in Region.All)
        foreach (float scale in new[] { 1f, 0.5f })
        {
            if (points < region.RequiredReputation) continue;
            EffectiveTable before = LootCalculator.Build(region, LootPreset.For(0).Settings, points >= 80, scale, points);
            EffectiveTable after = RegionalEventRules.Apply(region, before, RegionalEvent.For(region.Id));
            csv.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1},{2:F2},{3:F6},{4:F6},{5:F6},{6:F4},{7:F6},{8:F6}",
                points, region.Id, scale, before.Ev, after.Ev, after.EventEv, after.EventEv / before.Ev * 100f,
                before.JunkChance, after.JunkChance));
        }
        File.WriteAllText(path, csv.ToString(), new System.Text.UTF8Encoding(true));
        Console.WriteLine("Exported regional event expectations: " + path);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WriteBalanceReport(string path)
    {
        System.Text.StringBuilder csv = new System.Text.StringBuilder();
        csv.AppendLine("reputation,region,specialty,target_ev,actual_ev,junk_probability,item,category,probability,expected_item_value");
        foreach (int points in new[] { 0, 20, 40, 60 })
        foreach (Region region in Region.All)
        {
            if (region.RequiredReputation > points) continue;
            foreach (float specialty in new[] { 75f, 100f })
            {
                EffectiveTable table = LootCalculator.Build(region, new LootSettings(100f, 0f, specialty, 0f, 0f), false, 1f, points);
                for (int i = 0; i < table.Count; ++i)
                {
                    if (table.Probs[i] <= 0f) continue;
                    csv.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3:F6},{4:F6},{5:F6},{6},{7},{8:F8},{9:F6}",
                        points, region.Id, specialty, LootBalance.Target(points), table.Ev, table.JunkChance,
                        table.Items[i], region.Loot.CategoryOf(table.Items[i]), table.Probs[i],
                        LootCatalog.ExpectedValueOf(table.Items[i], region.Id)));
                }
            }
        }
        File.WriteAllText(path, csv.ToString(), new System.Text.UTF8Encoding(true));
        Console.WriteLine("Exported balance probabilities: " + path);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        assertions += LoggingTests.Run();
        DataAndProbabilityRules();
        RuinedMachineProbabilityRules();
        RuinedMachineSignRules();
        CacheRules();
        EventAdjustedLootRules();
        EventRules();
        StateRules();
        OutingAndMilestoneRules();
        JackpotWindowRules();
        DailyAndMinorWindowRules();
        JackpotNewsRules();
        ScavengerTrafficRulesTests();
        OverviewLayoutRules();
        MapSelectionRules();
        PumpWaterRules();
        ReputationBalanceRules();
        ExpectedRewardBreakdownRules();
        ReputationPreviewRules();
        RegionalSupplyRules();
        SettingsProfileRules();
        RegionalEventRulesTests();
        ForeignLootRules();
        ForeignUpgradeRules();
        RegionalImportRules();
        KentuckyTagRules();
        LargeFoodPoolRules();
        IntegratedValueRules();
        Check(RegionalGoods.Classify("dsp_0506", "householdTable") == GoodsKind.Household, "Cigar case counts as household");
        Check(RegionalGoods.Classify("future_item", "householdTable") == GoodsKind.Household, "New household items inherit category");
        Check(RegionalGoods.Classify("dsp_food", "packedFoodTable") == GoodsKind.Food, "Kentucky food joins food category");
        ForeignRegistryRules();
        CancelledForeignLootRules();
        LocalizedItemNameRules();
        PendingDebugRules();
        assertions += ScavengingCompatibilityTests.Run();
        Console.WriteLine("PASS: " + assertions + " assertions (loot/events, state, outings, milestones, jackpot modes/news, traffic)");
    }

    private static void Check(bool condition, string message)
    {
        ++assertions;
        if (!condition) throw new Exception(message);
    }

    private static void RuinedMachineSignRules()
    {
        for (int points = 0; points <= Reputation.MaxPoints + 1; points++)
        {
            var predictions = new List<ValueTuple<string, int, string>>
            {
                ValueTuple.Create("rm_scav", 45, "sign_ruined_machine"),
                ValueTuple.Create("scavGeneral", 20, "scav_token"),
                ValueTuple.Create("supplier", 75, "sign_water")
            };
            var ordinaryScavenger = predictions[1];
            var waterSupplier = predictions[2];
            int expected = Math.Min(75, 45 + 3 * (points / 20));

            RuinedMachineSignPatch.ApplyReputation(predictions, points);

            Check(predictions.Count == 3 &&
                predictions[0].Equals(ValueTuple.Create("rm_scav", expected, "sign_ruined_machine")) &&
                predictions[1].Equals(ordinaryScavenger) && predictions[2].Equals(waterSupplier),
                "Only the ruined machine sign scales with reputation at " + points);
        }

        var withoutSign = new List<ValueTuple<string, int, string>>
        {
            ValueTuple.Create("rm_scav", 45, "another_source")
        };
        RuinedMachineSignPatch.ApplyReputation(withoutSign, Reputation.MaxPoints);
        Check(withoutSign.Count == 1 && withoutSign[0].Item2 == 45,
            "Reputation does not add predictions or boost the same customer from another source");
    }

    private static void RuinedMachineProbabilityRules()
    {
        int[] regionIndices = { 1, 5, 6 };
        var settings = new LootSettings(100f, 3f, 75f, 1f, 1f);
        var cache = new LootTableCache();
        foreach (int regionIndex in regionIndices)
        {
            Region region = Region.All[regionIndex];
            EffectiveTable below80 = cache.Get(region, settings, false, reputation: 79, unlockedMachineTier: 3);
            Check(below80.HighChance == 0f && !Array.Exists(below80.Items, id => id == RuinedMachineLoot.Small),
                "No machine substitution before 80 reputation");
            EffectiveTable original = cache.Get(region, settings, true, reputation: 80);
            Check(!Array.Exists(original.Items, id => id == RuinedMachineLoot.Small), "A locked machine pool keeps the valuables");
            var noValuables = new LootSettings(100f, 0f, 75f, 1f, 1f);
            EffectiveTable baseline = cache.Get(region, noValuables, true, reputation: 80);
            int[] preferences = RuinedMachineLoot.WeightsFor(region.Id);
            for (int tier = 1; tier <= 3; ++tier)
            {
                EffectiveTable replacement = cache.Get(region, settings, true, reputation: 80, unlockedMachineTier: tier);
                int weight = 0;
                for (int i = 0; i < tier; ++i) weight += preferences[i];
                for (int i = 0; i < tier; ++i)
                {
                    Check(replacement.Items[replacement.HighStart + i] == RuinedMachineLoot.ItemIds[i],
                        "Each unlocked size is in this area's machine pool");
                    Near(replacement.Probs[replacement.HighStart + i], replacement.HighChance * preferences[i] / weight,
                        "Machine odds are weighted over unlocked sizes");
                }
                for (int i = tier; i < replacement.HighCount; ++i)
                    Check(replacement.Probs[replacement.HighStart + i] == 0f, "The old valuable pool does not stack");
                Near(replacement.Ev, original.Ev, "The replacement preserves the existing main drop expected value");
                Check(ReferenceEquals(cache.Get(region, settings, true, reputation: 80, unlockedMachineTier: tier), replacement),
                    "The machine tier is tracked by the loot cache");
            }
            EffectiveTable full = cache.Get(region, settings, true, reputation: 80, unlockedMachineTier: 3);
            var doubled = new LootSettings(100f, 6f, 75f, 1f, 1f);
            EffectiveTable more = cache.Get(region, doubled, true, reputation: 80, unlockedMachineTier: 3);
            Near(more.HighChance, 2f * full.HighChance, "Doubling the slider doubles machine odds without clipping");
            EffectiveTable originalSupplies = cache.Get(region, settings, true, reputation: 100);
            EffectiveTable machineSupplies = cache.Get(region, settings, true, reputation: 100, unlockedMachineTier: 3);
            Near(machineSupplies.ProbabilityOf(LootKind.SupplyCrate), originalSupplies.ProbabilityOf(LootKind.SupplyCrate),
                "The replacement leaves crate odds unchanged at default settings");
            Near(machineSupplies.ProbabilityOf(LootKind.Keycard), originalSupplies.ProbabilityOf(LootKind.Keycard),
                "The replacement leaves keycard odds unchanged at default settings");
            var parts = MainExpectation.From(original, region.Id);
            Near(parts.Valuable, original.Ev - baseline.Ev, "The valuable premium matches the net rise over ordinary loot");
            float gross = 0f;
            for (int i = original.HighStart; i < original.HighStart + original.HighCount; ++i)
                gross += original.Probs[i] * LootCatalog.ExpectedValueOf(original.Items[i], region.Id);
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Ruined machine EV {0}: each {1:F2}/{2:F2}/{3:F2}%, total {4:F2}%, gross {5:F2}, net {6:F2}",
                region.Id, full.Probs[full.HighStart] * 100f, full.Probs[full.HighStart + 1] * 100f,
                full.Probs[full.HighStart + 2] * 100f, full.HighChance * 100f, gross, parts.Valuable));
        }
        EffectiveTable otherArea = cache.Get(Region.All[0], settings, true, reputation: 80, unlockedMachineTier: 3);
        Near(otherArea.HighChance, 0.03f, "Other areas retain their valuable pool");
        Check(!Array.Exists(otherArea.Items, id => id == RuinedMachineLoot.Small), "The replacement is limited to themed areas");
        var disabled = new LootSettings(100f, 0f, 75f, 1f, 1f);
        Check(cache.Get(Region.All[1], disabled, true, reputation: 80, unlockedMachineTier: 3).HighChance == 0f,
            "The valuable chance slider can disable machine substitution");
    }

    private static void ForeignRegistryRules()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        FieldInfo tablesField = typeof(LootRegistry).GetField("tables", flags);
        FieldInfo groupsField = typeof(LootRegistry).GetField("groups", flags);
        FieldInfo dirtyField = typeof(LootRegistry).GetField("dirty", flags);
        object oldTables = tablesField.GetValue(null), oldGroups = groupsField.GetValue(null);
        object oldDirty = dirtyField.GetValue(null);
        var oldFactories = PreBuiltItemHelper.preBuiltItems;
        MethodInfo read = typeof(ForeignLoot).GetMethod("Read", flags);
        var foreign = new LootEntry("audit_foreign_a", 1f, "audit");
        var tables = new Dictionary<string, List<LootEntry>>
        {
            { "audit_native", new List<LootEntry> { new LootEntry("junk", 1000f, null) } },
            { "audit_mod", new List<LootEntry> { foreign } }
        };
        var group = new List<LootEntry>
        {
            new LootEntry("audit_native", 99f, null), new LootEntry("audit_mod", 1f, "audit")
        };
        try
        {
            tablesField.SetValue(null, tables);
            groupsField.SetValue(null, new Dictionary<string, List<LootEntry>> { { ForeignLoot.GroupId, group } });
            dirtyField.SetValue(null, false);
            PreBuiltItemHelper.preBuiltItems = new Dictionary<string, Func<GameItem>>
            {
                { "audit_foreign_a", null }, { "audit_foreign_b", null }
            };
            Func<ForeignLootTable> snapshot = () => (ForeignLootTable)read.Invoke(null, new object[] { false });
            ForeignLootTable first = snapshot();
            Near(first.NaturalShare, 0.01f, "Foreign registry preserves the group's 1% table share");
            foreach (float scale in new[] { 0.01f, 1f, 1000f, float.MaxValue })
            {
                foreign.weight = scale;
                ForeignLootTable scaled = snapshot();
                Near(scaled.NaturalShare, 0.01f, "Scaling a child table leaves its natural share unchanged");
                Check(first.SameContent(scaled), "Equivalent table weights preserve the snapshot cache identity");
            }
            foreign.weight = 1f;
            tables["audit_mod"].Add(new LootEntry("audit_foreign_b", 3f, "audit"));
            ForeignLootTable split = snapshot();
            Near(split.NaturalShare, 0.01f, "Adding table contents preserves the table's group share");
            Near(split.Weights[0] * 3f, split.Weights[1], "Native two-stage roll preserves the child table's 1:3 ratio");
            foreign.weight = 1.001f;
            Check(!split.SameContent(snapshot()), "Small foreign probability changes invalidate the cached distribution");
            foreign.weight = 1f;
            group.Add(new LootEntry("audit_empty", 100f, "audit"));
            tables["audit_empty"] = new List<LootEntry>();
            Near(snapshot().NaturalShare, 0.005f, "Empty table rolls remain in the native group denominator");
            group.Add(new LootEntry("audit_mod", float.NaN, "audit"));
            group.Add(new LootEntry("audit_mod", float.PositiveInfinity, "audit"));
            tables["audit_mod"].Add(new LootEntry("audit_foreign_a", float.NaN, "audit"));
            Near(snapshot().NaturalShare, 0.005f, "Non-finite weights do not poison the foreign snapshot");

            // Synthetic group with two independent injections into existing native tables.
            group.Clear();
            group.Add(new LootEntry("householdTable", 40f, null));
            group.Add(new LootEntry("packedFoodTable", 60f, null));
            PreBuiltItemHelper.preBuiltItems.Add("dsp_0510", null);
            PreBuiltItemHelper.preBuiltItems.Add("audit_package", null);
            tables["householdTable"] = new List<LootEntry> {
                new LootEntry("junk", 9f, null), new LootEntry("dsp_0510", 3f, "deep_space_pawn") };
            tables["packedFoodTable"] = new List<LootEntry> {
                new LootEntry("junk", 1f, null), new LootEntry("audit_package", 4f, "snack_expansion") };
            ForeignLootTable mixed = snapshot();
            Near(mixed.NaturalShare, 0.58f, "Combined share includes both native tables");
            foreach (Region area in Region.All)
            {
                EffectiveTable result = LootCalculator.Build(area,
                    new LootSettings(100f, 3f, 75f, 1f, 1f, Tuning.DefaultForeignPercent), true, 1f, 100, mixed);
                var plain = new ForeignLootTable(mixed.Ids, mixed.Weights, mixed.NaturalShare);
                Check(!mixed.SameContent(plain), "Source changes invalidate cache");
                EffectiveTable reference = LootCalculator.Build(area,
                    new LootSettings(100f, 3f, 75f, 1f, 1f, 100f), true, 1f, 100, plain);
                for (int j = 0; j < 2; ++j)
                {
                    bool food = j == 0;
                    float natural = food ? 0.48f : 0.10f;
                    int slot = Array.IndexOf(result.Items, food ? "audit_package" : "dsp_0510");
                    int category = area.Loot.CategoryIndex(food ? "category_food" : "category_household");
                    float local = 0f;
                    for (int k = 0; k < reference.HighStart; ++k)
                        if (category >= 0 && reference.Slots[k].Category == category) local += reference.Probs[k];
                    Near(reference.Probs[slot], natural, "Unmatched items keep native share");
                    Near(result.Probs[slot], natural * (1f + 0.75f * local), "Only matching categories boost goods");
                    var row = LootNoticeModel.Groups(result).Find(g => g.Slots.Contains(slot));
                    Check(!row.Foreign && row.Category == (category < 0 ? RegionalGoods.IntegratedCategory : category),
                        "Board groups reflect the regional slot");
                }
                if (area.Id == "refuse")
                {
                    Check(result.ProbabilityOf(LootKind.Foreign) > 0.58f, "Both goods gain in refuse");
                    var capped = LootCalculator.Build(area, new LootSettings(100f, 3f, 75f, 1f, 1f, 58.1f), true, 1f, 100, mixed);
                    Near(capped.ProbabilityOf(LootKind.Foreign), result.ProbabilityOf(LootKind.Foreign), "Specialty ignores generic cap");
                    Near(SumProbs(capped), 1f, "Integrated specialty stays normalized");
                    var zero = LootCalculator.Build(area, new LootSettings(100f, 3f, 0f, 1f, 1f, 100f), true, 1f, 100, mixed);
                    Near(zero.ProbabilityOf(LootKind.Foreign), 0.58f, "Zero specialty restores natural share");
                    var weekly = RegionalEventRules.Apply(area, result, RegionalEvent.All[2]);
                    var guided = GuideLootRules.Apply(area, weekly, true);
                    Check(guided.Slots[guided.ForeignStart].Category == area.Loot.CategoryIndex("category_food"),
                        "Regional classification survives event and guide rebuilds");
                }
                Near(SumProbs(result), 1f, "Mixed foreign loot remains normalized");
                foreach (float p in result.Probs) Check(p >= 0f, "No negative slots");
            }

            // Simulate both partners updating and an unrelated mod adding to the same table.
            group.Clear();
            group.Add(new LootEntry("householdTable", 20f, null));
            group.Add(new LootEntry("packedFoodTable", 25f, null));
            group.Add(new LootEntry("futureTable", 5f, null));
            group.Add(new LootEntry("audit_native", 50f, null));
            tables["householdTable"] = new List<LootEntry> { new LootEntry("future_box", 1f, "deep_space_pawn") };
            tables["packedFoodTable"] = new List<LootEntry> { new LootEntry("new_meal", 1f, "snack_expansion"),
                new LootEntry("other_food", 4f, "unrelated") };
            tables["futureTable"] = new List<LootEntry> { new LootEntry("new_rare", 1f, "deep_space_pawn") };
            foreach (string id in new[] { "future_box", "new_meal", "other_food", "new_rare" })
                PreBuiltItemHelper.preBuiltItems.Add(id, null);
            ForeignLootTable updated = snapshot();
            Check(updated.Count == 4 && Array.IndexOf(updated.Ids, "dsp_0510") < 0, "Update removes obsolete IDs");
            int box = Array.IndexOf(updated.Ids, "future_box"), meal = Array.IndexOf(updated.Ids, "new_meal");
            int other = Array.IndexOf(updated.Ids, "other_food"), rare = Array.IndexOf(updated.Ids, "new_rare");
            Check(updated.Kinds[box] == GoodsKind.Household && updated.Kinds[meal] == GoodsKind.Food
                && updated.Kinds[other] == GoodsKind.Generic && updated.Kinds[rare] == GoodsKind.Other,
                "New items classified by owner and current source");
            foreach (float cap in new[] { 0f, 5f, 100f })
            {
                var settings = new LootSettings(100f, 0f, 0f, 0f, 0f, cap);
                var t = LootCalculator.Build(Region.All[2], settings, false, 1f, 60, updated);
                Near(t.Probs[t.ForeignStart + box], .20f, "Kentucky independent of generic cap");
                Near(t.Probs[t.ForeignStart + meal], .05f, "Fox independent of generic cap");
                Near(t.Probs[t.ForeignStart + rare], .05f, "New integrated table retains native odds");
                Near(t.Probs[t.ForeignStart + other], Math.Min(.2f, cap / 100f), "Generic allowance used only by third party");
                Near(SumProbs(t), 1f, "Separated shares sum to one");
                var eventTable = LootCalculator.Build(Region.All[2], settings, false, 0f, 60, updated);
                var weekly = RegionalEventRules.Apply(Region.All[2], eventTable, RegionalEvent.For("refuse"));
                var guided = GuideLootRules.Apply(Region.All[2], weekly, true);
                Check(guided.Probs[guided.ForeignStart + other] <= cap / 100f + .00001f, "Generic cap survives event overlays");
                Near(SumProbs(guided), 1f, "Overlay preserves separated shares");
            }
            tables["packedFoodTable"][0].weight = 4f;
            var changed = snapshot();
            Near(changed.Weights[meal], .125f, "Refreshed partner weight comes from registry");
            tables["packedFoodTable"][0].sourceModId = "renamed_mod";
            var renamed = snapshot();
            Check(!changed.SameContent(renamed) && renamed.Kinds[meal] == GoodsKind.Generic,
                "Unknown new mod ID returns to generic pool");
        }
        finally
        {
            tablesField.SetValue(null, oldTables);
            groupsField.SetValue(null, oldGroups);
            dirtyField.SetValue(null, oldDirty);
            PreBuiltItemHelper.preBuiltItems = oldFactories;
            ForeignLoot.Invalidate();
        }
    }

    private static void CancelledForeignLootRules()
    {
        EffectiveTable table = LootCalculator.Build(Region.All[0], new LootSettings(100f, 0f, 100f, 0f, 0f, 5f),
            false, 1f, 0, new ForeignLootTable(new[] { "audit_foreign" }, new[] { 1f }, 0.01f));
        foreach (string cancelled in new string[] { null, "" })
        {
            int events = 0, spawns = 0;
            bool fallback;
            object item = LootRollResolver.CreateWithFallback(table, table.ForeignStart,
                (t, i) => { ++events; return LootRollResolver.Resolve(t.Items[i], t.Items[i], "audit", c => c.itemId = cancelled); },
                token => { ++spawns; return new object(); }, out fallback);
            Check(item == null && !fallback && events == 1 && spawns == 0,
                "Cancelled foreign roll fires once, spawns nothing and never retries");
        }
        foreach (bool cancelFallback in new[] { false, true })
        {
            int events = 0, spawns = 0;
            bool fallback;
            object item = LootRollResolver.CreateWithFallback(table, table.ForeignStart,
                (t, i) => { ++events; return events == 2 && cancelFallback ? null : t.Items[i]; },
                token => { ++spawns; return token == "audit_foreign" ? null : new object(); }, out fallback);
            Check(fallback && events == 2 && spawns == (cancelFallback ? 1 : 2),
                "A failed foreign factory retries once and respects cancellation on the fallback");
            Check((item == null) == cancelFallback, "Only an uncancelled valid fallback produces an item");
        }
        int ordinarySpawns = 0;
        bool ordinaryFallback;
        LootRollResolver.CreateWithFallback<object>(table, table.FallbackOrdinaryIndex(), (t, i) => t.Items[i],
            token => { ++ordinarySpawns; return null; }, out ordinaryFallback);
        Check(!ordinaryFallback && ordinarySpawns == 1, "A failed ordinary factory is not retried");
    }

    private static void LocalizedItemNameRules()
    {
        var cache = new ItemNameCache();
        int reads = 0;
        string translated = "中文物品";
        Func<string, string> resolve = id => { ++reads; return translated; };
        Check(cache.Get("zh-CN", "item", resolve) == translated, "Names resolve in the current locale");
        cache.Get("zh-cn", "item", resolve);
        Check(reads == 1, "Repeated lookups in the same locale reuse the cached name");
        translated = "English item";
        Check(cache.Get("en", "item", resolve) == translated && reads == 2, "Changing locale resolves the same item again");
        translated = "中文物品";
        Check(cache.Get("zh-CN", "item", resolve) == translated && reads == 3, "Switching back cannot retain an English name");
        translated = null;
        Check(cache.Get("zh-CN", "missing", resolve) == null, "Missing names stay unresolved");
        translated = "Loaded later";
        Check(cache.Get("zh-CN", "missing", resolve) == translated, "Missing names are retried after assets become available");
    }

    /// <summary>
    /// 调试点数交接文件：读写往返、缺字段默认值、坏数据容错、不变文化。
    /// 真实 IO 走 ModHelper，游戏外不可用，这里只覆盖纯解析/序列化部分。
    /// </summary>
    private static void PendingDebugRules()
    {
        PendingDebugPoints.Record source = PendingDebugPoints.Empty();
        source.Pending = true;
        source.Run = "run-abc";
        source.Slot = 3;
        source.Points = 12.5f;
        string text = PendingDebugPoints.Format(source);

        PendingDebugPoints.Record read = PendingDebugPoints.Parse(text);
        Check(read.Pending, "pending debug flag survives round trip");
        Check(read.Run == "run-abc", "pending debug run id survives round trip");
        Check(read.Slot == 3, "pending debug slot survives round trip");
        Check(Math.Abs(read.Points - 12.5f) < 0.0001f, "pending debug points survive round trip");

        PendingDebugPoints.Record empty = PendingDebugPoints.Parse("");
        Check(!empty.Pending && empty.Slot == -1 && empty.Run == "", "empty pending file means nothing queued");

        PendingDebugPoints.Record unbound = PendingDebugPoints.Empty();
        unbound.Pending = true;
        unbound.Points = 7f;
        PendingDebugPoints.Record unboundRead = PendingDebugPoints.Parse(PendingDebugPoints.Format(unbound));
        Check(unboundRead.Pending && unboundRead.Slot == -1 && unboundRead.Run == "",
            "unbound pending record keeps empty run and -1 slot");

        PendingDebugPoints.Record crlf = PendingDebugPoints.Parse("flag=1\r\nrun=x\r\nslot=2\r\npoints=3.5\r\n");
        Check(crlf.Pending && crlf.Run == "x" && crlf.Slot == 2 && Math.Abs(crlf.Points - 3.5f) < 0.0001f,
            "CRLF pending file parses");

        PendingDebugPoints.Record partial = PendingDebugPoints.Parse("run=y\nflag=1\nunknown=zzz\nslot=oops\n");
        Check(partial.Pending && partial.Run == "y" && partial.Slot == -1 && partial.Points == 0f,
            "partial pending file falls back to defaults");

        PendingDebugPoints.Record off = PendingDebugPoints.Parse("flag=0\npoints=99\n");
        Check(!off.Pending, "flag=0 pending file is ignored");

        System.Globalization.CultureInfo saved = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            PendingDebugPoints.Record culture = PendingDebugPoints.Empty();
            culture.Pending = true;
            culture.Points = 1.5f;
            string german = PendingDebugPoints.Format(culture);
            Check(german.IndexOf("points=1.5", StringComparison.Ordinal) >= 0,
                "pending debug points use invariant decimal point");
            Check(Math.Abs(PendingDebugPoints.Parse(german).Points - 1.5f) < 0.0001f,
                "pending debug points parse under comma-decimal culture");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = saved;
        }
    }

    private static void OverviewLayoutRules()
    {
        foreach (float[] canvas in new[] {
            new[] { 1920f, 1080f }, new[] { 1920f, 810f },
            new[] { 1920f, 1440f }, new[] { 1280f, 720f }, new[] { 960f, 540f } })
        {
            UnityEngine.Vector2 map = Picker.OverviewSize(canvas[0], canvas[1]);
            Check(map.x > 0f && map.y > 0f, "Map has visible dimensions");
            Near(map.x / map.y, 2f, "Overview artwork keeps its 2:1 aspect");
            Check(map.x + 60f <= canvas[0] - 64f, "Overview fits horizontal margins");
            float buttons = Math.Min(164f, map.x * 0.32f) + Math.Min(130f, map.x * 0.22f)
                + Math.Min(248f, map.x * 0.38f) + 24f;
            Check(buttons <= map.x, "All three actions fit even on short screens");
            Check(map.y + 340f <= canvas[1] - 48f, "Overview keeps event details and actions within the screen");
        }
        UnityEngine.Vector2 wide = Picker.OverviewSize(1920f, 1080f);
        Check(wide.x * wide.y >= 4f * 680f * 340f, "Widescreen artwork has at least four times the previous area");
    }

    private static void MapSelectionRules()
    {
        Check(Region.All.Length == 8, "Overview has eight complete search destinations");
        HashSet<string> ids = new HashSet<string>();
        foreach (Region region in Region.All)
        {
            Check(ids.Add(region.Id), "Destination ids are unique");
            int ground = MapLayout.Pick(region.X, region.Y);
            Check(ground >= 0 && Region.All[ground] == region, "Ground anchor selects its own area: " + region.Id);
            int roof = MapLayout.Pick(region.X, region.Y + 0.12f);
            Check(roof >= 0 && Region.All[roof] == region, "Landmark body selects its area: " + region.Id);
            int nearby = MapLayout.Pick(region.X + 0.04f, region.Y - 0.035f);
            Check(nearby >= 0 && Region.All[nearby] == region, "Nearby ground belongs to the landmark: " + region.Id);
            Check(StashTemplate.For(region.Id) != null, "Every area has a hidden stash: " + region.Id);
            UnityEngine.Rect frame = MapArt.Frame(region.Id);
            Check(frame.width > 0f && frame.height > 0f && frame.xMin >= 0f && frame.yMin >= 0f
                && frame.xMax <= 1f && frame.yMax <= 1f, "Each landmark has a valid nonempty atlas frame: " + region.Id);
            Check(region.X - MapArt.Width(region.Id) * 0.5275f >= 0f
                && region.X + MapArt.Width(region.Id) * 0.5275f <= 1f
                && region.Y + MapArt.Height(region.Id) * 1.055f <= 1f,
                "Hovered artwork remains within the overview: " + region.Id);
        }
        foreach (float[] outside in new[] {
            new[] { -0.01f, 0.5f }, new[] { 1.01f, 0.5f }, new[] { 0.5f, -0.01f },
            new[] { 0.5f, 1.01f }, new[] { 0.02f, 0.5f }, new[] { 0.98f, 0.5f },
            new[] { 0.5f, 0.02f }, new[] { 0.98f, 0.98f } })
            Check(MapLayout.Pick(outside[0], outside[1]) == -1, "Perimeter and off-map clicks cannot choose a destination");
        Check(MapLayout.Pick(0.70f, 0.12f) == -1, "Remote foreground scrap is inert");
        Check(UnlockCost.For("electronics") == 60 && UnlockCost.For("vehicles") == 40,
            "Electronics and vehicles have different unlock batches");
        Check(UnlockCost.For("water") == 20, "Pump opens with the first reputation tier");
        foreach (string id in new[] { "electronics", "vehicles", "water" })
        {
            Check(!ReferenceEquals(ScavLoot.Get(id), ScavLoot.Vanilla), "New areas have independent loot tables");
            Check(LootCatalog.CrateFor(id) != null && LootCatalog.CardFor(id) != null, "New areas have matching supply crates and cards");
        }
    }

    private static void Near(float actual, float expected, string message)
    {
        Check(Math.Abs(actual - expected) < 0.00002f, message + ": " + actual + " vs " + expected);
    }

    /// <summary>
    /// 外来池：份额取「设置上限」与「自然占比」的较小值，池空/关闭时不改变
    /// 总概率与 EV，外来块排在贵重品之后、箱卡之前。
    /// </summary>
    private static void IntegratedValueRules()
    {
        string[] ids = { "dsp_food", "fox_pack", "dsp_0439", "other_unpriced" };
        string[] sources = { "packedFoodTable", "packedFoodTable", "householdTable", null };
        float[] weights = { .01f, .03f, .002f, .005f };
        var plain = new ForeignLootTable(ids, weights, .047f, sources);
        var priced = new ForeignLootTable(ids, weights, .047f, sources, null, new[] { 80f, 10f, 350f, 0f });
        Check(!plain.SameContent(priced), "Price-only change invalidates cached expectations");
        var settings = new LootSettings(100f, 3f, 75f, 1f, 1f, 5f);
        var preview = new ReputationExpectationPreview();
        float before = preview.Get(4, settings, plain).Total;
        Check(preview.Get(4, settings, priced).Total > before, "Milestones use integrated item values");
        foreach (Region r in Region.All)
        {
            var basis = LootCalculator.Build(r, settings, true, .8f, 100, plain);
            var actual = LootCalculator.Build(r, settings, true, .8f, 100, priced);
            var weekly = RegionalEventRules.Apply(r, actual, RegionalEvent.For(r.Id));
            var unpricedWeekly = RegionalEventRules.Apply(r, basis, RegionalEvent.For(r.Id));
            for (int i = 0; i < actual.Count; ++i)
            {
                Check(actual.Probs[i] == basis.Probs[i], "Valuation leaves base odds unchanged");
                Check(weekly.Probs[i] == unpricedWeekly.Probs[i], "Valuation leaves event odds unchanged");
            }
            foreach (var t in new[] { actual, weekly, GuideLootRules.Apply(r, weekly, true) })
            {
                var groups = LootNoticeModel.Groups(t);
                var food = groups.Find(g => g.SummaryKind == GoodsKind.Food);
                Check(food != null && food.Slots.Count == 2, "Both partners share a single food row");
                Check(groups.FindAll(g => g.SummaryKind.HasValue).Count == 2, "Summaries exclude unrelated imports");
                int j = t.ForeignStart;
                float p, contribution;
                food.Totals(t, r.Id, out p, out contribution);
                Near(p, t.Probs[j] + t.Probs[j + 1], "Summary totals drop chances");
                Near(contribution, 80f * t.Probs[j] + 10f * t.Probs[j + 1], "Summary weights item prices by probability");
                double expected = 0d;
                for (int i = 0; i < t.Count; ++i) expected += t.Probs[i] * t.ExpectedValueAt(i, r.Id);
                Near(t.Ev, (float)expected, "Final EV includes imports once");
                var parts = MainExpectation.From(t, r.Id);
                Near(parts.Base + parts.Valuable + parts.Supply + parts.Event, t.Ev, "Priced components sum to the displayed total");
            }
        }
    }

    private static void LargeFoodPoolRules()
    {
        const int count = 1312;
        string[] ids = new string[count], sources = new string[count];
        float[] weights = new float[count];
        for (int i = 0; i < count; ++i)
        {
            ids[i] = "food_test_" + i;
            sources[i] = "packedFoodTable";
            weights[i] = i < 665 ? 1f : i < 1005 ? 0.1f : 0.039f;
        }
        var pool = new ForeignLootTable(ids, weights, .0464f, sources);
        Region refuse = Region.All[2];
        var settings = new LootSettings(100f, 3f, 75f, 1f, 1f, 100f);
        var basis = LootCalculator.Build(refuse, settings, true, 1f, 100, pool);
        var weekly = RegionalEventRules.Apply(refuse, basis, RegionalEvent.For(refuse.Id));
        var guided = GuideLootRules.Apply(refuse, weekly, true);
        foreach (EffectiveTable table in new[] { basis, weekly, guided })
        {
            double sum = 0d;
            foreach (float probability in table.Probs) sum += probability;
            Check(Math.Abs(1d - sum) < 0.000001d, "Large food pool remains normalized through overlays");
            Check(table.ForeignCount == count, "Every food item gets exactly one slot");
            var rows = LootNoticeModel.Groups(table).FindAll(g => g.SummaryKind.HasValue);
            Check(rows.Count == 1 && rows[0].Slots.Count == count, "1,312 food items need one summary row");
            int first = table.ForeignStart;
            Check(Math.Abs(table.Probs[first] / table.Probs[first + 665] - 10f) < .0001f,
                "Retail packaging keeps its configured weight");
        }
    }

    private static void KentuckyTagRules()
    {
        const string house = "householdTable";
        Func<string[], GoodsKind> classify = tags => RegionalGoods.ClassifyKentucky("dsp_future", house, tags);
        Check(classify(new[] { "奢侈品", "食物" }) == GoodsKind.Food, "Luxury food stays food");
        Check(classify(new[] { "食物", "垃圾" }) == GoodsKind.Junk, "Spoiled food counts as junk");
        Check(classify(new[] { "奢侈品", "医疗品" }) == GoodsKind.Medicine, "Luxury medicine stays medicine");
        Check(classify(new[] { "烟酒类", "麻醉品", "医疗品" }) == GoodsKind.Medicine, "Medical overrides smoking");
        Check(classify(new[] { "艺术品", "奢侈品" }) == GoodsKind.Valuable, "Luxury art is valuable");
        Check(classify(new[] { "艺术品", "日用品" }) == GoodsKind.Household, "Ordinary collectibles remain household");
        Check(classify(new[] { "储藏", "奢侈品" }) == GoodsKind.Household, "Container stays household");
        Check(classify(new[] { "电子设备" }) == GoodsKind.Electronics, "New electronics recognized");
        Check(classify(new[] { "新标签" }) == GoodsKind.Household, "Unknown tag uses native table");
        Check(RegionalGoods.ClassifyKentucky("dsp_0385", house, null) == GoodsKind.Medicine, "Missing catalog fallback");
        Check(RegionalGoods.ClassifyKentucky("dsp_0453", house, new[] { "医疗品" }) == GoodsKind.Medicine,
            "Updated tags override obsolete exceptions");
        Check(RegionalGoods.ClassifyKentucky("dsp_0520", "dsp_rareScav", new[] { "食物" }) == GoodsKind.Other,
            "Dedicated rare table takes precedence");
        var original = new ForeignLootTable(new[] { "dsp_future" }, new[] { .01f }, .01f, new[] { house });
        var changed = new ForeignLootTable(original.Ids, original.Weights, original.NaturalShare, original.Sources,
            new[] { GoodsKind.Medicine });
        Check(!original.SameContent(changed), "Tag-only classification changes invalidate the cache");
    }

    private static void RegionalImportRules()
    {
        const string house = "householdTable", food = "packedFoodTable";
        var ids = new[] { "dsp_0472", "dsp_0439", "dsp_0389", "dsp_0458", "dsp_0496",
            "dsp_0360", "fox_single", "fox_package", "fox_meal", "dsp_0520" };
        var sources = new[] { "junkTable", house, house, house, house, house, food, food, food, "dsp_rareScav" };
        var weights = new[] { .09f, .002f, .003f, .003f, .003f, .001f, .04f, .004f, .004f, .005f };
        var pool = new ForeignLootTable(ids, weights, .155f, sources);
        Check(!RegionalGoods.IsIntegrated("other"), "Only Kentucky can classify its valuables");
        Check(RegionalGoods.Classify("dsp_0453", house) == GoodsKind.Electronics, "Digital watch belongs with electronics");
        Check(RegionalGoods.Classify("dsp_0450", house) == GoodsKind.Valuable, "Luxury watch is gated");
        foreach (Region r in Region.All)
        {
            var settings = new LootSettings(100f, 3f, 75f, 1f, 1f, 100f);
            EffectiveTable locked = LootCalculator.Build(r, settings, false, 1f, 60, pool);
            EffectiveTable open = LootCalculator.Build(r, settings, true, 1f, 100, pool);
            int start = open.ForeignStart;
            int gem = start + 1;
            Near(locked.Probs[gem], 0f, "No early valuable imports");
            Near(open.Probs[gem], .002f, "Gem shares the unlocked valuable budget");
            Check(open.Slots[gem].Kind == LootKind.Valuable && open.IsImported(gem), "Valuable retains origin");
            Near(open.ProbabilityOf(LootKind.Valuable), .03f, "Valuable budget stays fixed");
            Near(open.Probs[start + 9], .005f, "Rare source keeps native probability");
            Check(open.Slots[start + 9].Category == RegionalGoods.IntegratedCategory, "Rare roll stays separate");
            Near(open.Probs[start], .09f, "Junk draws from existing junk");
            Near(open.JunkChance, open.Probs[Array.IndexOf(open.Items, "junk")] + open.Probs[start], "Junk total includes imports");
            var dry = LootCalculator.Build(r, new LootSettings(0f, 0f, 75f, 1f, 1f, 100f), true, 1f, 100, pool);
            Near(dry.Probs[start] + dry.Probs[gem], 0f, "Junk and valuable switches honored");
            var scaled = LootCalculator.Build(r, settings, true, 0f, 100, pool);
            Near(scaled.Probs[start] + scaled.JunkChance, 0f, "Native junk event covers imports");
            if (r.Id == "med") Check(open.Probs[start + 2] > .003f, "Medicine receives regional bonus");
            if (r.Id == "electronics") Check(open.Probs[start + 3] > .003f, "Camera receives regional bonus");
            if (r.Id == "refuse") Check(open.Probs[start + 4] > .003f && open.Probs[start + 5] > .001f,
                "Toys and milk receive household and food bonuses");
            var weekly = RegionalEventRules.Apply(r, open, RegionalEvent.For(r.Id));
            var guided = GuideLootRules.Apply(r, weekly, true);
            foreach (EffectiveTable t in new[] { locked, open, dry, scaled, weekly, guided })
            {
                Near(SumProbs(t), 1f, "Import normalization");
                Near(t.Probs[start + 6], 10f * t.Probs[start + 7], "Keep package ratio");
                Near(t.Probs[start + 7], t.Probs[start + 8], "Keep meal ratio");
                Near(t.ProbabilityOf(LootKind.Valuable), t.HighChance, "All valuable slots counted");
                for (int k = 0; k <= 100; ++k) Check(t.PickOrdinaryIndex(k / 100f) != gem, "No valuable on extra roll");
            }
            Check(weekly.Probs[start] < open.Probs[start], "Event reduces imported junk");
            if (r.Id == "refuse") Check(weekly.Probs[start + 7] > open.Probs[start + 7], "Packages participate in food event");
            var capped = LootCalculator.Build(r, new LootSettings(0f, 3f, 75f, 1f, 1f, 2f), true, 1f, 100, pool);
            capped = GuideLootRules.Apply(r, RegionalEventRules.Apply(r, capped, RegionalEvent.For(r.Id)), true);
            Near(SumProbs(capped), 1f, "Capped event normalized");
            Check(capped.ProbabilityOf(LootKind.Foreign) > .02f && capped.Probs[gem] > 0f, "Integrated slots ignore generic cap");
        }
    }

    private static void ForeignUpgradeRules()
    {
        var saved = new Dictionary<string, string> { { "foreign_loot_percent", "5" } };
        Check(!Tuning.LegacyForeignCap(saved).HasValue, "Upgrade old default to generic cap");
        saved["foreign_loot_percent"] = "0";
        Check(Tuning.LegacyForeignCap(saved) == 0f, "Preserve disabled cap");
        saved["foreign_loot_percent"] = "7.5";
        Check(Tuning.LegacyForeignCap(saved) == 7.5f, "Preserve custom cap");
        Near(Tuning.DefaultForeignPercent, 5f, "Generic default restored");
        saved["foreign_loot_share_cap"] = "100";
        Check(!Tuning.LegacyForeignCap(saved).HasValue, "Upgrade previous default to generic cap");
        saved["foreign_loot_share_cap"] = "23.5";
        Check(Tuning.LegacyForeignCap(saved) == 23.5f, "Preserve recent custom cap");
        saved[Tuning.ForeignPercentKey] = "5";
        Check(!Tuning.LegacyForeignCap(saved).HasValue, "Never override a new explicit cap");
    }

    private static void ForeignLootRules()
    {
        Region region = Region.All[0];
        EffectiveTable baseline = LootCalculator.Build(region, new LootSettings(100f, 0f, 100f, 0f, 0f), false, 1f, 0);

        EffectiveTable empty = LootCalculator.Build(region, new LootSettings(100f, 0f, 100f, 0f, 0f, 2f),
            false, 1f, 0, ForeignLootTable.Empty);
        Check(empty.ForeignCount == 0, "Empty foreign pool adds no slots");
        Check(empty.SpecialStart == empty.HighStart + empty.HighCount, "Crates start right after valuables");
        Near(empty.Ev, baseline.Ev, "Empty pool leaves EV untouched");
        Near(SumProbs(empty), 1f, "Empty pool keeps total probability at 1");

        ForeignLootTable fullPool = new ForeignLootTable(new[] { "foreign_full" }, new[] { 1f }, 1f);
        EffectiveTable saturated = LootCalculator.Build(region, new LootSettings(100f, 3f, 100f, 0f, 0f, 100f),
            true, 1f, 100, fullPool);
        Near(saturated.ProbabilityOf(LootKind.Foreign), 0.965f, "Reserve valuables and regional floor");
        Near(SumProbs(saturated), 1f, "Saturated foreign pool stays normalized");

        // 自然占比 0.5%，上限 2% → 按 0.5% 出。
        ForeignLootTable small = new ForeignLootTable(new[] { "foreign_a" }, new[] { 1f }, 0.005f);
        EffectiveTable smallTable = LootCalculator.Build(region, new LootSettings(100f, 0f, 100f, 0f, 0f, 2f),
            false, 1f, 0, small);
        Check(smallTable.ForeignCount == 1, "Small pool adds one slot");
        Near(smallTable.ProbabilityOf(LootKind.Foreign), 0.005f, "Natural share caps the foreign slice");
        Check(smallTable.SpecialStart == smallTable.ForeignStart + 1, "Crates move past the foreign block");
        Near(SumProbs(smallTable), 1f, "Foreign slice keeps total probability at 1");

        // 自然占比 6%，上限 2% → 压到 2%，池内按 3:1 分配。
        ForeignLootTable large = new ForeignLootTable(new[] { "foreign_a", "foreign_b" }, new[] { 3f, 1f }, 0.06f);
        EffectiveTable largeTable = LootCalculator.Build(region, new LootSettings(100f, 0f, 100f, 0f, 0f, 2f),
            false, 1f, 0, large);
        Check(largeTable.ForeignCount == 2, "Large pool adds both slots");
        Near(largeTable.ProbabilityOf(LootKind.Foreign), 0.02f, "Configured cap wins over a larger natural share");
        Near(largeTable.Probs[largeTable.ForeignStart + 1] * 3f, largeTable.Probs[largeTable.ForeignStart],
            "Pool keeps the native 3:1 weight ratio");
        Near(SumProbs(largeTable), 1f, "Capped foreign slice keeps total probability at 1");

        EffectiveTable off = LootCalculator.Build(region, new LootSettings(100f, 0f, 100f, 0f, 0f, 0f),
            false, 1f, 0, large);
        Check(off.ForeignCount == 0, "Zero cap disables the pool");
        Near(off.Ev, baseline.Ev, "Zero cap restores baseline EV");

        // 专精 0%：普通物品全部来自原版分支，份额由「垃圾 + 普通」等比承担。
        LootSettings none = new LootSettings(100f, 0f, 0f, 0f, 0f, 5f);
        EffectiveTable noneBase = LootCalculator.Build(region, new LootSettings(100f, 0f, 0f, 0f, 0f), false, 1f, 0);
        EffectiveTable noneTable = LootCalculator.Build(region, none, false, 1f, 0, large);
        Near(noneTable.JunkChance, noneBase.JunkChance * 0.95f,
            "At 0% specialty junk pays its proportional share of the foreign slice");
        Near(OrdinaryProb(noneTable, "scrap_metal"), OrdinaryProb(noneBase, "scrap_metal") * 0.95f,
            "At 0% specialty ordinary items pay the rest of the foreign slice");
        Near(SumProbs(noneTable), 1f, "Non-specialty deduction keeps total probability at 1");

        // 专精 100%：普通物品全在专精分支，外来份额只能从垃圾里出，
        // 这些物品的概率一件都不许变。
        LootSettings full = new LootSettings(100f, 0f, 100f, 0f, 0f, 5f);
        EffectiveTable fullTable = LootCalculator.Build(region, full, false, 1f, 0, large);
        Near(fullTable.JunkChance, baseline.JunkChance - 0.05f,
            "At full specialty the foreign slice comes out of junk");
        Near(OrdinaryProb(fullTable, "scrap_metal"), OrdinaryProb(baseline, "scrap_metal"),
            "At full specialty specialty items keep their chance");
        Near(SumProbs(fullTable), 1f, "Full specialty deduction keeps total probability at 1");

        // 专精 100% 且垃圾关闭：非专精部分为空，只能从专精物品等比补足。
        LootSettings dry = new LootSettings(0f, 0f, 100f, 0f, 0f, 5f);
        EffectiveTable dryBase = LootCalculator.Build(region, new LootSettings(0f, 0f, 100f, 0f, 0f), false, 1f, 0);
        EffectiveTable dryTable = LootCalculator.Build(region, dry, false, 1f, 0, large);
        Near(dryTable.JunkChance, 0f, "Junk stays empty when it was disabled");
        Near(OrdinaryProb(dryTable, "scrap_metal"), OrdinaryProb(dryBase, "scrap_metal") * 0.95f,
            "Specialty items cover the foreign slice only when non-specialty is empty");
        Near(SumProbs(dryTable), 1f, "Specialty fallback keeps total probability at 1");

        // 专精 50%：主题表独有的物品走专精分支，概率不动；原版独有与垃圾下降。
        LootSettings half = new LootSettings(100f, 0f, 50f, 0f, 0f, 5f);
        EffectiveTable halfBase = LootCalculator.Build(region, new LootSettings(100f, 0f, 50f, 0f, 0f), false, 1f, 0);
        EffectiveTable halfTable = LootCalculator.Build(region, half, false, 1f, 0, large);
        Check(OrdinaryProb(halfBase, "metal_ingot") > 0f, "Theme-only item is part of the base table");
        Near(OrdinaryProb(halfTable, "metal_ingot"), OrdinaryProb(halfBase, "metal_ingot"),
            "Theme-only items are untouched while non-specialty still covers the slice");
        Check(OrdinaryProb(halfTable, "kotton_fabric") < OrdinaryProb(halfBase, "kotton_fabric"),
            "Vanilla-only items give up part of their chance");
        Check(halfTable.JunkChance < halfBase.JunkChance,
            "Junk gives up part of its chance alongside the vanilla branch");
        Near(SumProbs(halfTable), 1f, "Mixed-specialty deduction keeps total probability at 1");
    }

    private static float SumProbs(EffectiveTable table)
    {
        float sum = 0f;
        for (int i = 0; i < table.Count; ++i) sum += table.Probs[i];
        return sum;
    }

    /// <summary>普通槽里某个 id 的概率合计（贵重品/箱卡分区不算）。</summary>
    private static float OrdinaryProb(EffectiveTable table, string id)
    {
        float sum = 0f;
        for (int i = 0; i < table.HighStart; ++i)
            if (table.Items[i] == id) sum += table.Probs[i];
        return sum;
    }

    private static void PumpWaterRules()
    {
        int[] grades = new int[6];
        for (int roll = 0; roll < 100; ++roll) ++grades[PumpWater.GradeForRoll(roll)];
        Check(grades[0] < grades[1] && grades[1] < grades[2] && grades[2] < grades[3],
            "Water quality grows more common toward ghostwater from the clean end");
        Check(grades[3] > grades[4] && grades[4] > grades[5],
            "Water quality grows rarer beyond ghostwater toward the dirty end");
        Check(grades[2] == grades[4] && grades[1] == grades[5],
            "Native grades equally far from ghostwater have equal chances");
        foreach (int capacity in new[] { 250000, 450000, 750000, 2000000, 6000000 })
        {
            int[] buckets = new int[9];
            for (int i = 0; i < 1000; ++i)
            {
                int parts = PumpWater.FillParts(capacity, (i + 0.5f) / 1000f);
                Check(parts >= capacity / 10 && parts <= capacity, "Water is present and fits the native capacity");
                ++buckets[Math.Min(8, (int)Math.Round(parts * 100d / capacity) / 10 - 1)];
            }
            for (int i = 1; i <= 4; ++i)
                Check(buckets[i] > buckets[i - 1], "Water volume becomes more common toward mid-fill");
            for (int i = 5; i < buckets.Length; ++i)
                Check(buckets[i] < buckets[i - 1], "Water volume becomes rarer toward a full container");
            Near(PumpWater.FillParts(capacity, 0.5f) / (float)capacity, 0.55f, "Median fill stays near half-full");
            Check(PumpWater.FillParts(capacity, 0f) == capacity / 10, "Minimum fill is ten percent");
            Check(PumpWater.FillParts(capacity, 1f) == capacity, "Maximum fill never overflows");
        }
        RegionLootTable pump = ScavLoot.Get("water");
        Check(pump.Weights[Array.IndexOf(pump.Items, "bottled_water")]
            > pump.Weights[Array.IndexOf(pump.Items, "small_bottled_water")]
            && pump.Weights[Array.IndexOf(pump.Items, "large_bottled_water")]
            > pump.Weights[Array.IndexOf(pump.Items, "water_jug")], "Middle-sized water containers are more common");
        Check(Array.IndexOf(pump.Items, "empty_beer_bottle") < 0
            && Array.IndexOf(pump.Items, "wine_bottle") < 0, "Pump never substitutes non-water junk bottles");
        HashSet<string> treatment = new HashSet<string> { WaterSupplyPack.HalfTest, WaterSupplyPack.HalfTablets, "hydroreed_filter",
            "water_filter", "full_water_test_strip_box", "full_water_purification_tablet_box", "uv_filter",
            "water_filter_adv", "portable_water_purifier" };
        StashTemplate jackpot = StashTemplate.For("water");
        foreach (RewardGroup group in jackpot.Groups)
        foreach (string id in group.Ids)
            Check(treatment.Contains(id), "Pump jackpot batches only give water treatment or testing supplies: " + id);
        foreach (string id in jackpot.ValuableIds)
            Check(treatment.Contains(id), "Pump jackpot valuables are equipment, never bottles: " + id);
        Array minor = (Array)typeof(StashFind.MinorBox).GetField("All", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        int minorCount = 0;
        foreach (StashFind.MinorBox box in minor)
        {
            if (box.RegionId != "water") continue;
            ++minorCount;
            Check(treatment.Contains(box.ItemId), "Pump minor batches never contain bottles, jugs or ration packs");
            Check(LootCatalog.ValueOf(box.ItemId) == box.UnitPrice, "Minor batch quantity uses the item base price");
        }
        Check(minorCount >= 4, "Pump keeps varied minor rewards");
        Check(PumpWater.IsContainer("mini_bottle") && !PumpWater.IsContainer("water_tablet_container")
            && !PumpWater.IsContainer("water_filter") && !PumpWater.IsContainer("mini_alcohol_bottle"),
            "Only refillable native water containers get randomized contents");
        foreach (string loose in new[] { "water_tablet", "water_test_strip", "water_tablet_container", "water_test_container" })
            Check(Array.IndexOf(pump.Items, loose) < 0, "Pump never rolls loose consumables or empty packaging: " + loose);
        foreach (Region region in Region.All)
        {
            foreach (string token in region.Loot.Items)
            {
                string container = WaterSupplyPack.ContainerId(token);
                if (container == null) continue;
                int contents = WaterSupplyPack.Count(token);
                Check(contents >= 5, "Supply packs always contain at least half their native contents");
                float unitPrice = container == "water_test_container" ? 3f : 6f;
                Near(LootCatalog.ValueOf(token), 1f + contents * unitPrice, "Pack valuation includes the actual contents");
            }
        }
        Check(WaterSupplyPack.Count("full_water_test_strip_box") == 10
            && WaterSupplyPack.Count("full_water_purification_tablet_box") == 9,
            "Full pack quantities match native prebuilt boxes");
        Check(LootVariants.RealId(WaterSupplyPack.HalfTest) == "water_test_container"
            && LootVariants.RealId(WaterSupplyPack.HalfTablets) == "water_tablet_container",
            "Half packs expose native container ids to loot subscribers");
    }

    private static void ReputationBalanceRules()
    {
        int[] thresholds = { 0, 20, 40, 60 };
        float[] targets = { 12.24f, 13.464f, 14.688f, 15.912f };
        for (int stage = 0; stage < thresholds.Length; ++stage)
        {
            int opened = 0;
            foreach (Region region in Region.All)
            {
                if (region.RequiredReputation > thresholds[stage]) continue;
                ++opened;
                foreach (float specialty in new[] { 0f, 25f, 50f, 75f, 100f })
                {
                    EffectiveTable table = LootCalculator.Build(region, new LootSettings(100f, 0f, specialty, 0f, 0f), false, 1f, thresholds[stage]);
                    Check(Math.Abs(table.Ev - targets[stage]) < 0.01f,
                        "Common tier target: " + region.Id + " rep=" + thresholds[stage] + " specialty=" + specialty + " actual=" + table.Ev);
                    Check(table.JunkChance >= 0.44999f && table.JunkChance <= 0.55001f, "Baseline junk stays within 45-55 percent");
                    EffectiveTable reducedJunk = LootCalculator.Build(region, new LootSettings(50f, 0f, specialty, 0f, 0f), false, 1f, thresholds[stage]);
                    Check(Math.Abs(reducedJunk.Ev - (targets[stage] * 1.5f - 1.5f)) < 0.01f,
                        "Custom junk settings retain parity across all open destinations");
                    if (region.Id == "water" && specialty > 0f)
                    {
                        float[] sizes = new float[4];
                        string[] ids = { "small_bottled_water", "bottled_water", "large_bottled_water", "water_jug" };
                        float containers = 0f, treatment = 0f, household = 0f;
                        for (int i = 0; i < table.Count; ++i)
                        {
                            int size = Array.IndexOf(ids, table.Items[i]);
                            if (size >= 0) { sizes[size] += table.Probs[i]; containers += table.Probs[i]; }
                            if (region.Loot.CategoryOf(table.Items[i]) == 2) treatment += table.Probs[i];
                            if (region.Loot.CategoryOf(table.Items[i]) == 3) household += table.Probs[i];
                        }
                        if (specialty >= 75f) Check(containers > treatment, "Pump containers outnumber all treatment supplies");
                        if (specialty == 100f)
                        {
                            Near(containers, 0.31f, "All nine percentage points removed from household goods go to water containers");
                            Near(household, 0.09f, "Pump household share is half the previous eighteen percent");
                            Near(treatment, 0.10f, "Treatment share is preserved");
                        }
                        Near(sizes[0] / containers, 0.05f, "Small bottles retain their size share");
                        Near(sizes[1] / containers, 0.45f, "Standard bottles retain their size share");
                        Near(sizes[2] / containers, 0.45f, "Large bottles retain their size share");
                        Near(sizes[3] / containers, 0.05f, "Water jugs retain their size share");
                    }
                }
            }
            Check(opened == 2 + stage * 2, "Each tier opens exactly two more destinations");
        }
        Near(LootBalance.Target(100), targets[3], "Base reward stops growing after reputation 60");
        Near(LootBalance.Target(-20), targets[0], "Negative reputation cannot lower the starting tier");
        LootTableCache cache = new LootTableCache();
        LootSettings settings = new LootSettings(100f, 0f, 100f, 0f, 0f);
        Region gate = Region.All[0];
        EffectiveTable before = cache.Get(gate, settings, false, 1f, 19);
        EffectiveTable after = cache.Get(gate, settings, false, 1f, 20);
        Check(!ReferenceEquals(before, after) && after.Ev > before.Ev, "Crossing a reputation tier refreshes an old destination");
        Check(ReferenceEquals(after, cache.Get(gate, settings, false, 1f, 39)), "Reputation within a tier reuses the table");
        EffectiveTable at40 = cache.Get(gate, settings, false, 1f, 40);
        EffectiveTable at60 = cache.Get(gate, settings, false, 1f, 60);
        Check(!ReferenceEquals(after, at40) && !ReferenceEquals(at40, at60), "Both later base tiers invalidate the old cached table");
        Near(at60.Ev, targets[3], "Oldest destination reaches the final base target");
        Near(LootCalculator.Build(Region.All[5], settings, false, 1f, 0).Ev, targets[3],
            "Locked electronics preview uses its opening tier rather than an unreachable starting tier");
        Near(cache.Get(gate, settings, false, 1f, 0).Ev, targets[0], "Loading a lower-reputation save removes the old tier");
        Check(Array.IndexOf(ScavLoot.Get("scrap").Items, "blank_module") < 0
            && Array.IndexOf(ScavLoot.Get("vehicles").Items, "blank_module") < 0,
            "Modules are no longer shared by all three industrial themes");
        foreach (string id in new[] { "scrap", "vehicles" })
        foreach (RewardGroup group in StashTemplate.For(id).Groups)
        foreach (string item in group.Ids)
            Check(item.IndexOf("module", StringComparison.Ordinal) < 0,
                "Industrial jackpot batches preserve material/tool identity: " + id + "/" + item);
    }

    private static void ReputationPreviewRules()
    {
        ReputationExpectationPreview preview = new ReputationExpectationPreview();
        int[] counts = { 2, 4, 6, 8, 8, 8 };
        LootSettings settings = LootPreset.For(0).Settings;
        MainExpectation previous = null;
        for (int i = 0; i < counts.Length; ++i)
        {
            int points = ReputationExpectationPreview.Milestones[i];
            Check(ReputationExpectationPreview.OpenCount(points) == counts[i], "Preview averages only areas open at its hypothetical reputation");
            MainExpectation row = preview.Get(i, settings);
            float independentTotal = 0f;
            foreach (Region region in Region.All)
                if (region.RequiredReputation <= points)
                    independentTotal += LootCalculator.Build(region, settings, points >= 80, 1f, points).Ev;
            Near(row.Total, independentTotal / counts[i], "Milestone EV equals the open-area mean at the requested reputation");
            Near(row.Total, row.Base + row.Valuable + row.Supply, "Milestone breakdown sums to the displayed total");
            Near(row.Event, 0f, "Permanent progression comparison excludes calendar events");
            if (points < 80)
            {
                Near(row.Valuable, 0f, "Future rare unlock never leaks into lower reputation previews");
                Near(row.Supply, 0f, "Future supply unlock never leaks into lower reputation previews");
            }
            else
            {
                Check(row.Valuable > 0f, "80-point preview includes valuable uplift");
                if (points < 100) Near(row.Supply, 0f, "80-point preview keeps supplies locked");
                else Check(row.Supply > 0f, "100-point preview includes supply uplift");
            }
            if (i > 0) Check(row.Total > previous.Total, "Progression preview shows higher permanent rewards");
            previous = row;
        }
        Near(preview.Get(4, settings).Base, preview.Get(5, settings).Base, "100-point supplies preserve the base EV target");
        MainExpectation original = preview.Get(0, settings);
        Check(ReferenceEquals(original, preview.Get(0, settings)), "Unchanged settings reuse all milestone calculations");
        LootSettings lessJunk = new LootSettings(50f, 3f, 75f, 1f, 1f);
        Check(preview.Get(0, lessJunk).Total > original.Total, "Live junk slider recomputes the milestone preview");
        Near(preview.Get(0, settings).Total, original.Total, "Restoring defaults restores the preview values");
        LootSettings foreignSettings = new LootSettings(100f, 3f, 75f, 1f, 1f, 5f);
        MainExpectation withoutForeign = preview.Get(0, foreignSettings, ForeignLootTable.Empty);
        ForeignLootTable foreign = new ForeignLootTable(new[] { "foreign_preview_item" }, new[] { 1f }, 0.05f);
        MainExpectation withForeign = preview.Get(0, foreignSettings, foreign);
        Check(!ReferenceEquals(withoutForeign, withForeign), "Changed foreign pool invalidates milestone cache");
        Check(withForeign.Total < withoutForeign.Total, "Unpriced foreign items use the same conservative estimate as actual drops");
    }

    private static void ExpectedRewardBreakdownRules()
    {
        foreach (Region region in Region.All)
        foreach (int points in new[] { 0, 60, 80, 100 })
        foreach (float junk in new[] { 0f, 50f, 100f, 150f })
        foreach (float scale in new[] { 0.5f, 1f, 2f })
        {
            LootSettings settings = new LootSettings(junk, 3f, 75f, 0.5f, 0.5f);
            EffectiveTable basis = LootCalculator.Build(region, settings, false, scale, points);
            EffectiveTable withRares = LootCalculator.Build(region, settings, true, scale, points);
            MainExpectation parts = MainExpectation.From(withRares, region.Id);
            Check(Math.Abs(parts.Total - withRares.Ev) < 0.001f, "Three displayed EV terms sum to actual main-roll EV");
            Check(Math.Abs(parts.Base - basis.Ev) < 0.001f, "Base display is the no-rare counterfactual under the same settings");
            Check(Math.Abs(parts.Valuable + parts.Supply - (withRares.Ev - basis.Ev)) < 0.001f,
                "Rare and crate uplifts exclude the ordinary items they replace");
            MainExpectation noRares = MainExpectation.From(basis, region.Id);
            Near(noRares.Valuable, 0f, "No valuable share gives zero valuable uplift");
            Near(noRares.Supply, 0f, "No crate/card share gives zero crate/card uplift");
        }
        Near(RewardExpectation.MeanMinorCount(200f, 10f), 12f, "Cheap minor rewards respect the twelve-item cap");
        Near(RewardExpectation.MeanMinorCount(200f, 20f), 10f, "Symmetric amount interval averages ten items");
        Near(RewardExpectation.MeanMinorCount(200f, 60f), 3.4f, "Minor count integrates rounded quantity thresholds");
        Near(RewardExpectation.MeanMinorCount(200f, 500f), 1f, "Expensive minor rewards keep the one-item floor");
        Near(StashFind.MinorBox.ExpectedValue("unknown_area", 200f), 0f, "An area without minor rewards has zero payout");
        Check(StashFind.MinorBox.ExpectedValue("gate", 200f) > 0f, "Gate now has useful general minor rewards");
        float gateJackpot = 80f + 201.5f + 38400f / 124f;
        Check(Math.Abs(RewardExpectation.MeanJackpotValue(StashTemplate.For("gate")) - gateJackpot) < 0.001f,
            "Jackpot payout includes group count means and weighted valuable selection");
        RewardExpectation rewards = new RewardExpectation(20f, 10f, 500f, 200f);
        Near(rewards.JackpotEv, 100f, "Jackpot EV is chance times conditional payout");
        Near(rewards.MinorEv, 16f, "Minor EV accounts for jackpot precedence");
        Near(new RewardExpectation(100f, 100f, 500f, 200f).MinorEv, 0f, "Guaranteed jackpot suppresses the minor reward");
        Near(new RewardExpectation(0f, 10f, 500f, 200f).MinorEv, 20f, "Unavailable jackpot leaves the full minor chance");
        Near(new RewardExpectation(0f, 0f, 500f, 200f).JackpotEv, 0f, "Disabled jackpot contributes zero");
    }

    private static void RegionalSupplyRules()
    {
        Dictionary<string, string> nativeCards = new Dictionary<string, string> {
            { "loot_crate_service", "ser_keycard" }, { "loot_crate_engineering", "eng_keycard" },
            { "loot_crate_medical", "med_keycard" }, { "loot_crate_security", "sec_keycard" } };
        HashSet<string> crateProfiles = new HashSet<string>();
        HashSet<string> minorProfiles = new HashSet<string>();
        foreach (Region region in Region.All)
        {
            SupplyEntry[] supplies = SupplyPool.For(region.Id);
            int totalWeight = 0;
            string profile = "";
            foreach (SupplyEntry entry in supplies)
            {
                Check(entry.Weight > 0 && nativeCards[entry.CrateId] == entry.CardId,
                    "Regional crates use their genuinely compatible native card");
                totalWeight += entry.Weight;
                profile += entry.CrateId + ":" + entry.Weight + ";";
            }
            Check(totalWeight == 100 && supplies.Length > 0, "Every area has a complete weighted crate/card pool");
            Check(crateProfiles.Add(profile), "Every area's supply type distribution is distinct");
            foreach (int points in new[] { 79, 80, 99, 100, 101 })
            {
                EffectiveTable tier = LootCalculator.Build(region, new LootSettings(100f, 3f, 75f, 1f, 1f),
                    points >= 80, 1f, points);
                Near(tier.ProbabilityOf(LootKind.Valuable), points >= 80 ? 0.03f : 0f,
                    "Valuables retain the 80-point gate independently of supplies");
                Near(tier.ProbabilityOf(LootKind.SupplyCrate), points >= 100 ? 0.01f : 0f,
                    "Supply crates unlock exactly at 100 reputation");
                Near(tier.ProbabilityOf(LootKind.Keycard), points >= 100 ? 0.01f : 0f,
                    "Matching keycards unlock exactly at 100 reputation");
            }
            EffectiveTable table = LootCalculator.Build(region, new LootSettings(100f, 0f, 100f, 0.5f, 0.5f), true, 1f, 100);
            Near(table.ProbabilityOf(LootKind.SupplyCrate), 0.005f, "More crate types do not multiply the configured total chance");
            Near(table.ProbabilityOf(LootKind.Keycard), 0.005f, "More card types do not multiply the configured total chance");
            foreach (SupplyEntry entry in supplies)
            {
                float crate = 0f, card = 0f;
                for (int i = 0; i < table.Count; ++i)
                {
                    if (table.Items[i] == entry.CrateId) crate += table.Probs[i];
                    if (table.Items[i] == entry.CardId) card += table.Probs[i];
                }
                Near(crate, 0.005f * entry.Weight / 100f, "Crates follow their regional pool weight");
                Near(card, crate, "Compatible card types follow the same pool proportions");
            }
            string[] minor = StashFind.MinorBox.ItemsFor(region.Id);
            Check(minor.Length >= 4, "Every area, including Gate, has a varied minor-reward pool");
            foreach (string item in minor)
                Check(Array.IndexOf(region.Loot.Items, item) >= 0, "Minor rewards belong to the area's ordinary theme: " + region.Id + "/" + item);
            Array.Sort(minor, StringComparer.Ordinal);
            Check(minorProfiles.Add(string.Join(";", minor)), "No two areas share an identical minor-reward pool");
        }
    }

    private static void SettingsProfileRules()
    {
        Near(Tuning.ClampJunk(-1f), 0f, "Junk slider clamps its lower bound");
        Near(Tuning.ClampJunk(125f), 125f, "Junk settings above one hundred remain usable");
        Near(Tuning.ClampJunk(151f), 150f, "Junk slider clamps at one hundred fifty");
        Near(Tuning.ClampJunk(float.NaN), 100f, "Invalid junk setting falls back to the new default");
        LootPreset normal = LootPreset.For(0), enhanced = LootPreset.For(1);
        Near(normal.Junk, 100f, "Default profile restores the standard junk baseline");
        Near(normal.High, Tuning.DefaultHighPercent, "Default profile restores valuable chance");
        Near(normal.Crate, 1f, "Default profile restores one percent crate chance");
        Near(normal.Card, 1f, "Default profile restores one percent card chance");
        Near(normal.Minor, Tuning.DefaultMinorPercent, "Default profile restores minor reward chance");
        Near(normal.MinorValue, Tuning.DefaultMinorValue, "Default profile restores minor reward value");
        Near(normal.StashCap, Tuning.DefaultStashCap, "Default profile restores jackpot cap");
        Check(enhanced.Junk < normal.Junk && enhanced.SpecialtyPercent > normal.SpecialtyPercent,
            "Enhanced profile improves ordinary loot and regional focus");
        Check(enhanced.High > normal.High && enhanced.Crate >= normal.Crate && enhanced.Card >= normal.Card
            && enhanced.Minor > normal.Minor && enhanced.MinorValue > normal.MinorValue && enhanced.StashCap > normal.StashCap,
            "Enhanced profile improves valuables and bonuses without reducing crate or card chance");
        foreach (Region region in Region.All)
        {
            EffectiveTable highJunk = LootCalculator.Build(region, new LootSettings(150f, 0f, 75f, 0f, 0f), false, 1f, 60);
            Near(highJunk.JunkChance, 0.75f, "150 percent multiplier means 75 percent ordinary junk");
            EffectiveTable ordinary = LootCalculator.Build(region, normal.Settings, false, 1f, 60);
            EffectiveTable boosted = LootCalculator.Build(region, enhanced.Settings, false, 1f, 60);
            Check(boosted.Ev > ordinary.Ev, "Enhanced profile yields more basic value before rare unlocks");
            Near(boosted.ProbabilityOf(LootKind.Valuable), 0f, "Preset never bypasses the valuable reputation gate");
            Near(boosted.ProbabilityOf(LootKind.SupplyCrate), 0f, "Preset never bypasses the crate reputation gate");
        }
    }

    private static void RegionalEventRulesTests()
    {
        for (int seed = 1; seed <= 160; ++seed)
        foreach (int week in new[] { 0, 7, 28, 700 })
        foreach (int mask in new[] { 0, 5, 15, 63, 255 })
        {
            int[] plan = RegionalEventSchedule.Plan(week, week, mask, seed, null);
            int[] repeated = RegionalEventSchedule.Plan(week, week, mask, seed, null);
            int[] counts = new int[7];
            for (int i = 0; i < plan.Length; ++i)
            {
                Check(plan[i] == repeated[i], "Weekly plan is deterministic for the saved seed");
                if ((mask & (1 << i)) == 0) Check(plan[i] == -1, "Locked regions are not scheduled");
                else
                {
                    Check(plan[i] >= week && plan[i] < week + 7, "Every eligible region has one event within the week");
                    ++counts[plan[i] - week];
                }
            }
            foreach (int count in counts) Check(count <= 2, "At most two regional events share a date");
            int[] retained = RegionalEventSchedule.Plan(week, week + 4, mask, seed, plan);
            for (int i = 0; i < plan.Length; ++i) Check(retained[i] == plan[i], "Loading mid-week never moves an existing date");
        }
        int[] early = RegionalEventSchedule.Plan(7, 7, 5, 1234, null);
        int[] unlocked = RegionalEventSchedule.Plan(7, 11, 255, 1234, early);
        for (int i = 0; i < unlocked.Length; ++i)
        {
            if (early[i] >= 0) Check(unlocked[i] == early[i], "Midweek unlock leaves old events fixed");
            else Check(unlocked[i] == -1 || unlocked[i] >= 11, "New unlocks start tomorrow or later");
        }
        int[] lastDay = RegionalEventSchedule.Plan(7, 13, 255, 99, null);
        Check(Array.FindAll(lastDay, d => d == 13).Length == 2, "Partial week respects the two-event capacity");
        Near(RegionalEventRules.WoundChance(10f, true), 8f, "Gate event reduces relative wound risk");
        Near(RegionalEventRules.WoundChance(0f, true), 0f, "Regional event preserves injury immunity");
        Near(RegionalEventRules.WoundChance(10f, false), 10f, "Inactive regional event leaves wound chance alone");

        HashSet<string> definitions = new HashSet<string>();
        foreach (RegionalEvent effect in RegionalEvent.All) Check(definitions.Add(effect.RegionId), "Each area has one distinct event definition");
        Check(definitions.Count == Region.All.Length, "All eight regions have an event");
        foreach (int points in new[] { 0, 20, 40, 60 })
        foreach (Region region in Region.All)
        {
            if (region.RequiredReputation > points) continue;
            EffectiveTable before = LootCalculator.Build(region, LootPreset.For(0).Settings, false, 1f, points);
            EffectiveTable after = RegionalEventRules.Apply(region, before, RegionalEvent.For(region.Id));
            float growth = after.EventEv / before.Ev;
            Check(growth >= 0.10f && growth <= 0.20f, "Default event yields are within the 10-20 percent ordinary-reward budget");
        }
        foreach (Region region in Region.All)
        foreach (int reputation in new[] { 0, 20, 40, 60, 80 })
        foreach (float junk in new[] { 0f, 50f, 100f, 150f })
        foreach (float specialty in new[] { 25f, 75f, 100f })
        foreach (float scale in new[] { 0f, 0.5f, 1f, 1.5f })
        {
            RegionalEvent effect = RegionalEvent.For(region.Id);
            EffectiveTable before = LootCalculator.Build(region, new LootSettings(junk, 3f, specialty, 1f, 1f), reputation >= 80, scale, reputation);
            float[] untouched = (float[])before.Probs.Clone();
            EffectiveTable after = RegionalEventRules.Apply(region, before, effect);
            float probability = 0f, expected = 0f;
            for (int i = 0; i < after.Count; ++i)
            {
                Check(after.Items[i] == before.Items[i], "Events preserve slot order for the live probability window");
                Check(after.Probs[i] >= 0f, "Event probabilities remain nonnegative");
                Near(before.Probs[i], untouched[i], "Applying regional effects never mutates the no-event table");
                if (before.Slots[i].Kind != LootKind.Ordinary)
                    Near(after.Probs[i], before.Probs[i], "Regional events preserve each valuable, crate and card probability");
                probability += after.Probs[i];
                expected += after.Probs[i] * after.ExpectedValueAt(i, region.Id);
            }
            Near(probability, 1f, "Regional probabilities are normalized even with native events");
            Near(expected, after.Ev, "Event EV matches the displayed final probabilities and item state");
            Check(after.Ev + 0.0001f >= before.Ev, "An event never reduces expected loot value at extreme settings");
            Check(after.EventEv >= 0f, "Event uplift displays zero rather than negative zero at floating-point boundaries");
            Check(after.JunkChance <= before.JunkChance + 0.00001f, "Regional event never raises junk probability");
            MainExpectation parts = MainExpectation.From(after, region.Id);
            Near(parts.Base + parts.Valuable + parts.Supply + parts.Event, after.Ev, "Four-part EV decomposition includes exactly one regional uplift");
            Near(parts.Event, after.Ev - before.Ev, "Regional uplift uses the same-day no-regional-event counterfactual");
            Check(ReferenceEquals(after, RegionalEventRules.Apply(region, after, effect)), "Regional effects cannot be applied twice");
            if (region.Id == "water")
            {
                float[] sizes = new float[4];
                string[] ids = { "small_bottled_water", "bottled_water", "large_bottled_water", "water_jug" };
                float sum = 0f;
                for (int i = 0; i < ids.Length; ++i)
                {
                    int slot = Array.FindIndex(after.Items, id => id == ids[i]);
                    sizes[i] = after.Probs[slot]; sum += sizes[i];
                }
                if (specialty == 100f && sum > 0f)
                {
                    Near(sizes[0] / sum, 0.05f, "Pump event preserves small-bottle share");
                    Near(sizes[1] / sum, 0.45f, "Pump event preserves standard-bottle share");
                    Near(sizes[2] / sum, 0.45f, "Pump event preserves large-bottle share");
                    Near(sizes[3] / sum, 0.05f, "Pump event preserves jug share");
                }
            }
        }
        foreach (string id in new[] { "small_bottled_water", "bottled_water", "large_bottled_water", "water_jug" })
            Check(PumpWater.ExpectedValue(id, LootCatalog.ValueOf(id), true) > PumpWater.ExpectedValue(id, LootCatalog.ValueOf(id)),
                "Pump event water-state value uses the same shifted fill distribution");
        double ordinaryFill = 0d, eventFill = 0d;
        for (int i = 0; i < 1000; ++i)
        {
            float u = (i + 0.5f) / 1000f;
            int ordinary = PumpWater.FillParts(2000, u), boosted = PumpWater.FillParts(2000, u, true);
            Check(boosted >= ordinary && boosted <= 2000 && boosted >= 200,
                "Event water samples shift up without empty or overflowing containers");
            ordinaryFill += ordinary; eventFill += boosted;
        }
        Check(eventFill > ordinaryFill * 1.1d, "Pump event meaningfully increases mean water volume");
        Region gate = Region.All[0];
        LootTableCache cache = new LootTableCache();
        LootSettings settings = new LootSettings(100f, 3f, 75f, 1f, 1f);
        EffectiveTable normal = cache.Get(gate, settings, true, 0.5f, 80);
        EffectiveTable active = cache.Get(gate, settings, true, 0.5f, 80, RegionalEvent.For(gate.Id));
        Check(!ReferenceEquals(normal, active), "Event start invalidates the area's cached table");
        Check(ReferenceEquals(active, cache.Get(gate, settings, true, 0.5f, 80, RegionalEvent.For(gate.Id))), "Same event reuses the current table");
        EffectiveTable expired = cache.Get(gate, settings, true, 0.5f, 80);
        Near(expired.Ev, normal.Ev, "Event expiry restores the ordinary table");
        Check(expired.RegionalEvent == null, "Expired table carries no stale event");
    }

    private static void DataAndProbabilityRules()
    {
        foreach (Region region in Region.All)
        {
            foreach (string id in region.Loot.Items)
                Check(LootCatalog.ValueOf(id) > 0f, "Missing value: " + id);
            foreach (ValuableDefinition entry in LootCatalog.Valuables)
            {
                Check(entry.WeightFor(region.Id) > 0, "Invalid regional weight: " + entry.Id);
                Check(LootCatalog.ValueOf(entry.Id) > 0f, "Missing valuable value: " + entry.Id);
            }
            foreach (float junk in new[] { 0f, 50f, 100f, 150f })
            foreach (float specialty in new[] { 0f, 25f, 50f, 75f, 100f })
            foreach (float high in new[] { 0f, 3f, 30f })
            foreach (bool unlocked in new[] { false, true })
            {
                LootSettings settings = new LootSettings(junk, high, specialty, 5f, 5f);
                EffectiveTable table = LootCalculator.Build(region, settings, unlocked, 1f, unlocked ? 100 : 0);
                float sum = 0f;
                HashSet<int> shown = new HashSet<int>();
                foreach (LootNoticeGroup group in LootNoticeModel.Groups(table))
                    foreach (int slot in group.Slots)
                        Check(shown.Add(slot), "A board slot appears twice");
                float displayed = 0f;
                foreach (int slot in shown) displayed += table.Probs[slot];
                displayed += table.ProbabilityOf(LootKind.SupplyCrate) + table.ProbabilityOf(LootKind.Keycard);
                Near(displayed, 1f, "Board omitted a positive slot: " + region.Id);
                for (int i = 0; i < table.Count; ++i)
                {
                    Check(!float.IsNaN(table.Probs[i]) && table.Probs[i] >= 0f, "Invalid probability");
                    sum += table.Probs[i];
                    Check(LootCatalog.ValueOf(table.Items[i]) > 0f, "Unvalued final slot");
                }
                Near(sum, 1f, "Probability mass");
                if (!unlocked)
                {
                    Near(table.ProbabilityOf(LootKind.Valuable), 0f, "Locked valuable pool");
                    Near(table.ProbabilityOf(LootKind.SupplyCrate), 0f, "Locked crate pool");
                    Near(table.ProbabilityOf(LootKind.Keycard), 0f, "Locked keycard pool");
                }
                if (junk == 0f) Near(table.JunkChance, 0f, "Zero junk setting");
                if (unlocked)
                {
                    float crate = table.ProbabilityOf(LootKind.SupplyCrate);
                    Check(crate > 0f && crate <= 0.050001f, "Reserved shares respect the available probability mass");
                    Near(crate, table.ProbabilityOf(LootKind.Keycard), "Equal reserved settings scale together");
                    if (table.JunkChance + high / 100f + 0.1f <= 0.995f)
                        Near(crate, 0.05f, "Unconstrained crate absolute probability");
                }
                Check(table.PickIndex(0f) >= 0 && table.PickIndex(1f) >= 0, "Sampling edges");
            }

            EffectiveTable normal = LootCalculator.Build(region, new LootSettings(50f, 3f, 75f, 0.5f, 0.5f), true);
            int[] samples = new int[normal.Count];
            const int count = 10000;
            for (int i = 0; i < count; ++i) ++samples[normal.PickIndex((i + 0.5f) / count)];
            for (int i = 0; i < normal.Count; ++i)
                Check(Math.Abs(samples[i] / (float)count - normal.Probs[i]) < 0.00021f, "Sampling distribution mismatch");
            bool ordinaryExtractor = false, valuableExtractor = false;
            foreach (LootNoticeGroup group in LootNoticeModel.Groups(normal))
                foreach (int slot in group.Slots)
                    if (normal.Items[slot] == "module_extractor")
                    {
                        if (group.Valuable) valuableExtractor = true;
                        else ordinaryExtractor = true;
                    }
            bool extractorInBase = Array.IndexOf(region.Loot.Items, "module_extractor") >= 0;
            Check(valuableExtractor && (!extractorInBase || ordinaryExtractor), "Ordinary/valuable duplicate must be shown separately");
        }
        bool rejected = false;
        try { new RegionLootTable(new[] { "junk" }, new[] { 0 }); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Reject non-positive weights");
    }

    private static void CacheRules()
    {
        Region region = Region.All[1];
        LootTableCache cache = new LootTableCache();
        LootSettings original = new LootSettings(50f, 3f, 75f, 0.5f, 0.5f);
        EffectiveTable locked = cache.Get(region, original, false);
        Check(ReferenceEquals(locked, cache.Get(region, original, false)), "Stable cache");
        EffectiveTable unlocked = cache.Get(region, original, true);
        Check(!ReferenceEquals(locked, unlocked), "80-point threshold invalidates cache");
        Check(unlocked.ProbabilityOf(LootKind.Valuable) > 0f, "Unlock applied");
        Check(cache.Get(region, original, false).ProbabilityOf(LootKind.Valuable) == 0f, "Reload below threshold");
        EffectiveTable at99 = cache.Get(region, original, true, 1f, 99);
        Check(ReferenceEquals(at99, cache.Get(region, original, true, 1f, 80)), "80 to 99 reuses the same no-supply table");
        EffectiveTable at100 = cache.Get(region, original, true, 1f, 100);
        Check(!ReferenceEquals(at99, at100), "100-point supply unlock invalidates the cache despite unchanged base tier");
        Check(at100.ProbabilityOf(LootKind.SupplyCrate) > 0f && at100.ProbabilityOf(LootKind.Keycard) > 0f,
            "Refreshed 100-point table contains both supplies");
        Check(ReferenceEquals(at100, cache.Get(region, original, true, 1f, 101)), "Above 100 reuses the unlocked supply table");
        EffectiveTable reload99 = cache.Get(region, original, true, 1f, 99);
        Check(!ReferenceEquals(at100, reload99), "Loading a lower-reputation save removes cached supply unlock");
        Near(reload99.ProbabilityOf(LootKind.SupplyCrate), 0f, "Reloaded 99-point table has no crates");
        Near(reload99.ProbabilityOf(LootKind.Keycard), 0f, "Reloaded 99-point table has no keycards");
        foreach (LootSettings changed in new[] {
            new LootSettings(49f,3f,75f,0.5f,0.5f), new LootSettings(50f,4f,75f,0.5f,0.5f),
            new LootSettings(50f,3f,100f,0.5f,0.5f), new LootSettings(50f,3f,75f,1f,0.5f),
            new LootSettings(50f,3f,75f,0.5f,1f) })
        {
            EffectiveTable before = cache.Get(region, original, true);
            Check(!ReferenceEquals(before, cache.Get(region, changed, true)), "Every calculation input invalidates cache");
        }
    }

    private static void EventAdjustedLootRules()
    {
        Near(ProbabilityMath.JunkScaleFromModifier(-50f), 0.5f, "Fresh dump halves junk weight");
        Near(ProbabilityMath.JunkScaleFromModifier(-50f - 50f), 0f, "Native modifiers add before clamping");
        Near(ProbabilityMath.JunkScaleFromModifier(-150f), 0f, "Junk weight never becomes negative");
        Near(ProbabilityMath.JunkScaleFromModifier(50f), 1.5f, "Positive junk event");
        foreach (Region region in Region.All)
        foreach (bool unlocked in new[] { false, true })
        foreach (float junk in new[] { 0f, 50f, 100f, 150f })
        foreach (float specialty in new[] { 0f, 75f, 100f })
        {
            LootSettings settings = new LootSettings(junk, 30f, specialty, 5f, 5f);
            EffectiveTable basis = LootCalculator.Build(region, settings, unlocked);
            foreach (float scale in new[] { 0f, 0.5f, 1f, 1.5f, 2f })
            {
                EffectiveTable table = LootCalculator.Build(region, settings, unlocked, scale);
                // Independent odds formula: leave every non-junk weight intact.
                float denominator = 1f - basis.JunkChance + basis.JunkChance * scale;
                float expectedValue = 0f, total = 0f;
                for (int i = 0; i < table.Count; ++i)
                {
                    float expected = basis.Probs[i] * (basis.Items[i] == "junk" ? scale : 1f) / denominator;
                    Near(table.Probs[i], expected, "Event-adjusted probability: " + region.Id + "/" + table.Items[i]);
                    Check(table.Probs[i] >= 0f && !float.IsNaN(table.Probs[i]), "Event probabilities are finite and nonnegative");
                    expectedValue += expected * LootCatalog.ExpectedValueOf(table.Items[i], region.Id);
                    total += table.Probs[i];
                }
                Near(total, 1f, "Event table remains normalized");
                Check(Math.Abs(table.Ev - expectedValue) < 0.002f, "Expected value uses event probabilities");
                Near(table.JunkChance, basis.JunkChance * scale / denominator, "Displayed junk chance is normalized, not directly halved");
                Near(table.HighChance, table.ProbabilityOf(LootKind.Valuable), "Valuable subtotal follows the event");
                Near(table.ProbabilityOf(LootKind.SupplyCrate), basis.ProbabilityOf(LootKind.SupplyCrate) / denominator, "Crate share follows the event once");
                Near(table.ProbabilityOf(LootKind.Keycard), basis.ProbabilityOf(LootKind.Keycard) / denominator, "Card share follows the event once");
                foreach (float edge in new[] { 0f, 1f })
                    Check(table.Probs[table.PickIndex(edge)] > 0f, "Sampling edges never select a zero-probability item");
            }
        }

        foreach (Region region in Region.All)
        foreach (float scale in new[] { 0f, 0.5f, 1f, 1.5f, 2f })
        {
            EffectiveTable table = LootCalculator.Build(region, new LootSettings(50f, 3f, 75f, 0.5f, 0.5f), true, scale);
            int[] sampled = new int[table.Count];
            const int samples = 10000;
            for (int i = 0; i < samples; ++i) ++sampled[table.PickIndex((i + 0.5f) / samples)];
            for (int i = 0; i < table.Count; ++i)
                Check(Math.Abs(sampled[i] / (float)samples - table.Probs[i]) < 0.00021f, "Every event-adjusted displayed probability matches sampling");
        }

        LootTableCache cache = new LootTableCache();
        Region area = Region.All[1];
        LootSettings original = new LootSettings(50f, 3f, 75f, 0.5f, 0.5f);
        EffectiveTable normal = cache.Get(area, original, true);
        EffectiveTable reduced = cache.Get(area, original, true, 0.5f);
        Check(!ReferenceEquals(normal, reduced) && reduced.JunkChance < normal.JunkChance, "Starting an event invalidates the cached table");
        Check(ReferenceEquals(reduced, cache.Get(area, original, true, 0.5f)), "Unchanged event reuses the table");
        EffectiveTable increased = cache.Get(area, original, true, 1.5f);
        Check(!ReferenceEquals(reduced, increased) && increased.JunkChance > normal.JunkChance, "Changing an event updates the cached table");
        EffectiveTable restored = cache.Get(area, original, true);
        Near(restored.JunkChance, normal.JunkChance, "Event end restores the configured junk chance without editing settings");
        Near(restored.Ev, normal.Ev, "Event end restores expected value");
    }

    private static void EventRules()
    {
        string result = LootRollResolver.Resolve("virtual_bad", "real", "medicalTable", c => {
            Check(c.itemId == "real" && c.groupId == "dumpingGroundTG" && c.tableId == "medicalTable", "Event context");
            c.itemId = "replacement";
        });
        Check(result == "replacement", "Subscriber replacement must win");
        Check(LootRollResolver.Resolve("virtual_bad", "real", "table", c => { }) == "virtual_bad", "Keep unchanged variant");
        Check(LootRollResolver.Resolve("virtual_bad", "real", "table", c => c.itemId = null) == null, "Subscriber can cancel");
    }

    private static void StateRules()
    {
        GroundExpand.BeginScavenge();
        GroundExpand.BeginScavenge();
        GroundExpand.EndScavenge();
        Check(GroundExpand.SearchActive, "Nested ground search remains active until outer call exits");
        Exception originalError = new Exception("test search failure");
        Check(ReferenceEquals(originalError, ScavengeGroundScopePatch.Finalizer(originalError, true)), "Preserve search exception");
        Check(!GroundExpand.SearchActive, "Finalizer clears failed search scope");
        GroundExpand.BeginScavenge();
        GroundExpand.ResetForSetup();
        Check(!GroundExpand.SearchActive, "Scene setup resets search scope");
        Near(PerkCatalog.MinorMultiplier(59), 0.1f, "Below tier 60");
        Near(PerkCatalog.MinorMultiplier(60), 1f, "At tier 60");
        Check(PerkCatalog.For(100).Description.Contains("夜间服务"), "Tier 100 describes the actual night service");
        bool wentOut = true;
        bool original = wentOut;
        RestoreScope outer = new RestoreScope(() => wentOut = original);
        wentOut = false;
        RestoreScope inner = null; // Nested call sees the already suppressed field and skips.
        if (inner != null) inner.Restore();
        outer.Restore();
        Check(wentOut, "Nested suppression restores original field");
        int restored = 0;
        RestoreScope scope = new RestoreScope(() => ++restored);
        scope.Restore(); scope.Restore();
        Check(restored == 1, "Postfix/finalizer restoration is idempotent");
        object owner = new object();
        RunIdentity identity = new RunIdentity(owner, "run_a", 1);
        Check(identity.Matches(owner, "run_a", 1), "Same save owner");
        Check(!identity.Matches(new object(), "run_a", 1), "Reload replaces owner even in same run");
        Check(!identity.Matches(owner, "run_b", 1) && !identity.Matches(owner, "run_a", 2), "Cross-run/slot save rejected");
    }

    private static void OutingAndMilestoneRules()
    {
        StoreService service = new StoreService();
        service.isUsing = true;
        OutingRules.Configure(service, 99);
        Check(service.tooltip == ScavengerOuting.TooltipKey, "Native tooltip field must hold a translation key, not literal prose");
        string tooltip = null;
        Check(!OutingTooltipPatch.Resolve(service.tooltip, () => "花 20 信用点", ref tooltip)
            && tooltip == "花 20 信用点", "Our tooltip key resolves before the native translation lookup");
        tooltip = "native result";
        Check(OutingTooltipPatch.Resolve("another_service_tooltip", () => { throw new Exception("unrelated lookup intercepted"); }, ref tooltip)
            && tooltip == "native result", "Other UI translations stay on the native path");
        Check(!service.unlocked && !service.isUsing && service.cost == 20, "Locked service cannot remain selected");
        OutingRules.Configure(service, 100);
        Check(service.unlocked && service.cost == 20 && !service.isMandatory, "100 reputation unlocks optional 20-credit service");
        service.isUsing = true;
        OutingRules.Configure(service, 150);
        Check(service.isUsing && service.cost == 20, "Refreshing the panel preserves an explicit booking");
        int benefitDay = OutingRules.BenefitDay(7);
        Check(benefitDay == 8 && !OutingRules.Active(7, benefitDay), "Booking cannot buff the same night");
        Check(OutingRules.Active(8, benefitDay) && !OutingRules.Active(9, benefitDay), "Benefit lasts exactly the following day");
        Check(!OutingRules.Active(-1, -1) && OutingRules.BenefitDay(-1) == -1, "No active service without a valid day");
        Check(OutingRules.Attempts(5, true) == 7 && OutingRules.Attempts(7, true) == 9, "Service stacks with scavenger start");
        Check(OutingRules.Attempts(5, false) == 5 && OutingRules.Attempts(0, true) == 0, "Expiry and native inability preserved");

        List<string> onCounter = new List<string>();
        bool received = false;
        bool full = true;
        Func<string, bool> place = item => {
            if (full && item == "note") return false;
            onCounter.Add(item); return true;
        };
        Action<List<string>> rollback = items => { foreach (string item in items) onCounter.Remove(item); };
        Check(!MilestoneDelivery.Give(true, () => "token", () => "note", place, rollback, () => received = true),
            "Full counter defers the token-and-note bundle");
        Check(onCounter.Count == 0 && !received, "Failed note rolls token back without marking receipt");
        full = false;
        Check(MilestoneDelivery.Give(true, () => "token", () => "note", place, rollback, () => received = true)
            && received && onCounter.Count == 2, "Retry delivers and marks both items");
        onCounter.Clear(); received = false;
        Check(MilestoneDelivery.Give(false, () => { throw new Exception("duplicate token"); }, () => "note", place,
            rollback, () => received = true) && onCounter.Count == 1, "Legacy player receives only the new letter");
        onCounter.Clear();
        bool failed = false;
        try { MilestoneDelivery.Give(true, () => "token", () => "note", place, rollback, () => { throw new Exception("save receipt failed"); }); }
        catch (Exception) { failed = true; }
        Check(failed && onCounter.Count == 0, "Receipt failure also rolls the whole bundle back");
    }

    private static PlayerStore TrafficSave(int nightDay)
    {
        PlayerStore store = (PlayerStore)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(PlayerStore));
        store.startScenarioId = ScavengerStart.ScenarioId;
        store.healthData = new HealthData();
        store.healthData.wentToAfterhoursLastNight = true;
        store.afterhourState = new Dictionary<string, AfterhourLocationState>();
        store.afterhourState.Add(ScavengerStart.DumpingGroundId,
            new AfterhourLocationState { visits = 1, lastVisitDay = nightDay });
        store.nightLogs = new List<string>();
        return store;
    }

    private static void ScavengerTrafficRulesTests()
    {
        foreach (int night in new[] { 1, 2, 12, 99 })
        {
            PlayerStore store = TrafficSave(night);
            Check(ScavengerTrafficRules.ProtectsNightReport(store, night), "Dump visit suppresses the false penalty report that night");
            Check(ScavengerTrafficRules.ProtectsMorning(store, night + 1), "The same saved visit protects tomorrow's traffic");
            Check(!ScavengerTrafficRules.ProtectsMorning(store, night)
                && !ScavengerTrafficRules.ProtectsMorning(store, night + 2), "Protection belongs only to the following morning");
            Check(!ScavengerTrafficRules.ProtectsNightReport(store, night + 1), "Yesterday's visit cannot suppress tonight's unrelated report");

            // Recreate only fields the native save persists, without any MapUI instance.
            PlayerStore reloaded = TrafficSave(store.afterhourState[ScavengerStart.DumpingGroundId].lastVisitDay);
            Check(ScavengerTrafficRules.ProtectsMorning(reloaded, night + 1), "Morning reload preserves the exemption without transient map history");
            foreach (int unpenalizedCount in new[] { 0, 1, 6, 7 })
            {
                RestoreScope scope = ScavengerCustomerPatch.BeginProtectedCount(reloaded, night + 1);
                Check(scope != null && !reloaded.healthData.wentToAfterhoursLastNight, "Native customer count sees the exempt state before its own clamp");
                Check(ScavengerCustomerPatch.BeginProtectedCount(reloaded, night + 1) == null, "Nested counts do not overwrite the restoration state");
                int count = Math.Max(0, Math.Min(6, unpenalizedCount - (reloaded.healthData.wentToAfterhoursLastNight ? 1 : 0)));
                Check(count == Math.Max(0, Math.Min(6, unpenalizedCount)), "Exemption respects both native clamp boundaries");
                scope.Restore(); scope.Restore();
                Check(reloaded.healthData.wentToAfterhoursLastNight, "Counting restores real night activity even after repeated cleanup");
            }

            const string warning = "Missed one customer after going out last night.";
            // Match the serialized output of native AddNightLog without its newer-runtime TrimStart(char) dependency.
            reloaded.nightLogs.Add("<color=#9c3738>" + warning + "</color>");
            reloaded.nightLogs.Add(warning);
            reloaded.nightLogs.Add("<color=#9c3738>Other night activity report.</color>");
            Check(ScavengerTrafficRules.RemoveMisleadingReport(reloaded, night + 1, warning) == 2,
                "Old saved penalty reports are removed only when the matching night was exempt");
            Check(reloaded.nightLogs.Count == 1 && reloaded.nightLogs[0].Contains("Other night activity"), "Unrelated night reports remain intact");
            Check(ScavengerTrafficRules.RemoveMisleadingReport(reloaded, night + 1, warning) == 0, "Repeated report repair is idempotent");
        }

        PlayerStore ordinary = TrafficSave(1);
        ordinary.startScenarioId = "another_start";
        ordinary.nightLogs.Add("<color=#9c3738>Penalty</color>");
        Check(!ScavengerTrafficRules.ProtectsMorning(ordinary, 2)
            && !ScavengerTrafficRules.ProtectsNightReport(ordinary, 1), "Other starts retain native customer penalties and report");
        Check(ScavengerTrafficRules.RemoveMisleadingReport(ordinary, 2, "Penalty") == 0, "No cleanup of another start's legitimate penalty");
        PlayerStore elsewhere = TrafficSave(1);
        elsewhere.afterhourState.Clear();
        elsewhere.afterhourState.Add("commissary", new AfterhourLocationState { visits = 1, lastVisitDay = 1 });
        Check(!ScavengerTrafficRules.ProtectsMorning(elsewhere, 2)
            && !ScavengerTrafficRules.ProtectsNightReport(elsewhere, 1), "Other destinations do not gain the dump exemption");
        Check(ScavengerCustomerPatch.BeginProtectedCount(elsewhere, 2) == null
            && elsewhere.healthData.wentToAfterhoursLastNight, "Ineligible counting leaves night activity unchanged");
        PlayerStore neverVisited = TrafficSave(0);
        neverVisited.afterhourState[ScavengerStart.DumpingGroundId].visits = 0;
        Check(!ScavengerTrafficRules.ProtectsMorning(neverVisited, 1), "Default native zero-day visit data never grants a free customer");
        PlayerStore stayedHome = TrafficSave(1);
        stayedHome.healthData.wentToAfterhoursLastNight = false;
        Check(!ScavengerTrafficRules.ProtectsMorning(stayedHome, 2), "Staying home does not add a second exemption");
        Check(!ScavengerTrafficRules.ProtectsMorning(null, 2)
            && !ScavengerTrafficRules.ProtectsNightReport(null, 1), "No save means no exemption");

        FieldInfo singleton = AccessTools.Field(typeof(PlayerStore), "instance");
        object previous = singleton.GetValue(null);
        bool enabled = Core.Enabled;
        try
        {
            Core.Enabled = true;
            PlayerStore player = TrafficSave(1);
            singleton.SetValue(null, player);
            MethodInfo specialist = AccessTools.Method(typeof(ScavengerSpecialistPatch), "Postfix");
            foreach (string start in new[] { ScavengerStart.ScenarioId, "junker", "another_start" })
            {
                player.startScenarioId = start;
                object[] junker = { "junker", false };
                object[] water = { "water", false };
                specialist.Invoke(null, junker);
                specialist.Invoke(null, water);
                Check((bool)junker[1] == (start == ScavengerStart.ScenarioId) && !(bool)water[1],
                    "The mod start only adds the Junker specialization group to its own profession");
                if (start == "junker")
                    Check(!ScavengerTrafficRules.ProtectsMorning(player, 2),
                        "Native Junker keeps its own next-day customer rules");
            }
        }
        finally
        {
            singleton.SetValue(null, previous);
            Core.Enabled = enabled;
        }

        Check(!ScavHelperService.CanCarry("dumping_ground_stash"), "The helper leaves the native persistent stash for the game");
        Check(ScavHelperService.CanCarry("ruined_machine_small"), "A Junker ruined machine find can be carried like normal loot");
    }

    private static void JackpotNewsRules()
    {
        FieldInfo singleton = typeof(StoreStation).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
        object previous = singleton.GetValue(null);
        FieldInfo playerSingleton = typeof(PlayerStore).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
        object previousPlayer = playerSingleton.GetValue(null);
        PlayerStore player = (PlayerStore)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(PlayerStore));
        player.startingPerks = new List<StartingPerk>();
        playerSingleton.SetValue(null, player);
        StoreStation station = (StoreStation)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(StoreStation));
        singleton.SetValue(null, station);
        try
        {
            foreach (int hitDay in new[] { 1, 2, 12, 99 })
            {
                int today = hitDay + 1;
                station.dayCounter = today;
                StoreEventManager manager = new StoreEventManager();
                station.storeEventManager = manager;
                StoreEvent ev = new StoreEvent();
                ev.identifier = "dgm_stash_test";
                ev.newsName = "Jackpot news";
                ev.displayName = "Food surplus";
                ev.duration = ev.totalDuration = 1;
                ev.cooldown = 60;
                StashFind.QueueNewsForToday(manager, ev);
                Check(manager.futurEvents.Count == 1 && ReferenceEquals(manager.futurEvents[0], ev), "News enters the native queue");
                Check(manager.futurEventsDay[0] == 0, "Opening-day news is due immediately, never delayed by the day number");
                Check(ev.startDay == today && ev.IsKnown, "Native queue assigns today's calendar date and reveals the event");
                Check((int)StoreEventManager.GetEventDayType(ev, today) == 4, "Calendar sees a single-day event, not an out-of-range blank continuation");
                Check(ev.GetDisplayName() == "Food surplus", "Calendar retains the event title");
                Check(manager.GetActiveEventOnDay(today, false, false).Contains(ev), "Calendar includes the jackpot on the following day");
                Check(!manager.GetActiveEventOnDay(today + 1, false, false).Contains(ev), "Jackpot market event does not spill into a later day");
                Check(manager.GetActiveEvents().Count == 0, "The normal opening-day handler remains responsible for activation");
                manager.HandleFuturEvent();
                Check(manager.futurEvents.Count == 0 && manager.futurEventsDay.Count == 0, "Native opening-day handling consumes the news immediately");
                Check(manager.GetActiveEvents().Contains(ev) && !ev.isHiddenFromNewsPaper, "News is active and eligible for the native newspaper that day");
                Check(ev.startDay == today && (int)StoreEventManager.GetEventDayType(ev, today) == 4, "Activation preserves the titled single-day calendar entry");
                manager.HandleFuturEvent();
                Check(manager.GetActiveEvents().Count == 1, "Repeated future-queue handling cannot duplicate the same news");
            }

            station.dayCounter = 2;
            StoreEventManager legacyManager = new StoreEventManager();
            station.storeEventManager = legacyManager;
            StoreEvent legacy = new StoreEvent();
            legacy.identifier = "dgm_stash_refuse";
            legacy.duration = legacy.totalDuration = 1;
            legacyManager.QueueFuturEvent(legacy, 2, true);
            legacyManager.futurEventsDay[0] = 1; // 旧版第 2 天 OnDayStart 已减过一次。
            StoreEvent unrelated = new StoreEvent();
            unrelated.identifier = "another_mod_event";
            unrelated.duration = 1;
            legacyManager.QueueFuturEvent(unrelated, 5, true);
            Check(StashFind.RepairLegacyNews(legacyManager, 1, 2, "refuse") == 0, "Legacy repair never publishes before its receipt date");
            Check(StashFind.RepairLegacyNews(legacyManager, 2, 2, "gate") == 0, "Legacy repair is constrained to the saved jackpot region");
            Check(StashFind.RepairLegacyNews(legacyManager, 2, 2, "refuse") == 1, "The reported day-2 save repairs its delayed jackpot news");
            Check(legacy.startDay == 2 && legacyManager.GetActiveEvents().Contains(legacy), "Repaired news is active today for calendar and newspaper");
            Check(legacyManager.futurEvents.Count == 1 && ReferenceEquals(legacyManager.futurEvents[0], unrelated)
                && legacyManager.futurEventsDay[0] == 5, "Repair preserves unrelated events and their countdowns");
            Check(StashFind.RepairLegacyNews(legacyManager, 2, 2, "refuse") == 0
                && legacyManager.GetActiveEvents().Count == 1, "Repeated load cannot duplicate repaired news");

            StoreEventManager currentManager = new StoreEventManager();
            StoreEventManager pending = new StoreEventManager();
            pending.futurEvents.Add(legacy);
            pending.futurEventsDay.Add(1);
            pending.futurEvents.Add(unrelated);
            pending.futurEventsDay.Add(5);
            StashFind.CancelPendingNews(pending);
            Check(pending.futurEvents.Count == 1 && pending.futurEvents[0] == unrelated
                && pending.futurEventsDay.Count == 1 && pending.futurEventsDay[0] == 5,
                "disabling price drops removes only pending jackpot events and their countdowns");
            StoreEvent current = new StoreEvent();
            current.identifier = "dgm_stash_refuse";
            current.duration = 1;
            StashFind.QueueNewsForToday(currentManager, current);
            Check(StashFind.RepairLegacyNews(currentManager, 2, 2, "refuse") == 0
                && currentManager.futurEvents.Count == 1, "Correctly scheduled news is never treated as a legacy error");
        }
        finally
        {
            singleton.SetValue(null, previous);
            playerSingleton.SetValue(null, previousPlayer);
        }
    }

    private static void JackpotWindowRules()
    {
        Check(Tuning.DefaultStashWindow, "Existing saves keep adaptive mode by default");
        float window = JackpotChanceRules.Start;
        int phase = 0;
        foreach (float expected in new[] { 0.1f, 0.2f, 0.4f, 0.8f, 0.85f })
        {
            JackpotChanceRules.AfterMiss(ref window, ref phase, 1f, true);
            Near(window, expected, "Adaptive slow-start then linear growth");
        }
        JackpotChanceRules.AfterHit(ref window, ref phase, 1f, true);
        Near(window, 0.425f, "Adaptive win halves chance");
        JackpotChanceRules.AfterMiss(ref window, ref phase, 1f, true);
        Near(window, 0.475f, "After a win growth stays linear");
        for (int i = 0; i < 100; ++i) JackpotChanceRules.AfterMiss(ref window, ref phase, 1f, true);
        Near(window, 1f, "Adaptive window stops at cap");

        foreach (float cap in new[] { 0.1f, 1f, 5f })
        {
            window = 0.075f; phase = 0;
            Near(JackpotChanceRules.Current(window, cap, false), cap, "Fixed mode starts at the effective cap");
            for (int i = 0; i < 20; ++i)
            {
                JackpotChanceRules.AfterMiss(ref window, ref phase, cap, false);
                JackpotChanceRules.AfterHit(ref window, ref phase, cap, false);
                Near(JackpotChanceRules.Current(window, cap, false), cap, "Fixed mode never grows or halves");
            }
            Near(window, 0.075f, "Fixed mode freezes saved window progress");
            Check(phase == 0, "Fixed mode freezes the adaptive phase");
            Near(JackpotChanceRules.Current(window, cap, true), 0.075f, "Re-enable resumes paused progress");
        }
        Near(JackpotChanceRules.Current(0.8f, 0.1f, true), 0.1f, "Low-reputation effective cap applies in adaptive mode");
        Near(JackpotChanceRules.Current(0.8f, 0.1f, false), 0.1f, "Low-reputation effective cap applies in fixed mode");
        window = 0.05f; phase = 0;
        JackpotChanceRules.AfterHit(ref window, ref phase, 1f, true);
        Near(window, 0.05f, "Adaptive win retains minimum chance");
    }

    private static void DailyAndMinorWindowRules()
    {
        foreach (float cap in new[] { 0.1f, 1f, 2f, 5f })
        {
            JackpotDailyState state = new JackpotDailyState();
            Check(state.Advance(10, cap, true, -1), "Daily window initializes on the current date");
            float start = state.Chance;
            for (int day = 1; day <= 5; ++day)
            {
                Check(state.Advance(10 + day, cap, true, -1), "A new date advances the jackpot window once");
                Near(state.Chance, start + (cap - start) * day / 5f, "Five missed days linearly reach the jackpot cap");
                for (int search = 0; search < 20; ++search)
                    Check(!state.Advance(10 + day, cap, true, -1), "Repeated searches and previews on the same date never grow the jackpot window");
            }
            Near(state.Chance, cap, "Five missed natural days reach each configured cap");
            Check(!state.Advance(15, cap, true, 15), "Winning does not change the current day's fixed probability");
            state.Advance(16, cap, true, 15);
            Near(state.Chance, Math.Max(JackpotChanceRules.Start, cap * 0.5f), "A winning day halves the next day's jackpot probability");
            float reduced = state.Chance;
            for (int day = 1; day <= 5; ++day)
            {
                state.Advance(16 + day, cap, true, 15);
                Near(state.Chance, reduced + (cap - reduced) * day / 5f, "Recovery after a win also takes five missed days");
            }
            float saved = state.Chance;
            int savedMissDays = state.MissDays;
            state.Advance(100, cap, false, -1);
            Near(state.Chance, saved, "Disabling the daily window freezes its saved probability");
            Check(state.MissDays == savedMissDays, "Disabled calendar days do not accumulate missed-day growth");
            state.Advance(100, cap, true, -1);
            Near(state.Chance, saved, "Re-enabling does not catch up paused days");
            state.Advance(1000000, cap, true, -1);
            Near(state.Chance, cap, "Long calendar gaps safely catch up to the cap");
        }
        JackpotDailyState pendingWin = new JackpotDailyState();
        pendingWin.Advance(1, 1f, true, -1);
        pendingWin.Advance(6, 1f, true, -1);
        pendingWin.Advance(8, 1f, true, 7);
        Near(pendingWin.Chance, 0.5f, "Catch-up applies a pending winning day at its correct date");
        pendingWin.Advance(10000, 1f, true, 7);
        Near(pendingWin.Chance, 1f, "Catch-up continues after a pending win");
        pendingWin.Advance(10000, 5f, true, 7);
        Near(pendingWin.Chance, 1f, "Increasing the cap preserves current odds");
        pendingWin.Advance(10005, 5f, true, 7);
        Near(pendingWin.Chance, 5f, "New cap is reached within a fresh five-day cycle");
        pendingWin.Advance(10005, 0.1f, true, 7);
        Near(pendingWin.Chance, 0.1f, "Lower cap immediately limits the daily window");
        JackpotDailyState changingCap = new JackpotDailyState();
        changingCap.Advance(1, 1f, true, -1);
        changingCap.Advance(6, 1f, true, -1);
        changingCap.Advance(7, 2f, true, 6);
        Near(changingCap.Chance, 0.5f, "Changing cap on a new day still consumes yesterday's win");

        Check(Tuning.DefaultMinorWindow, "The new minor window is enabled by default");
        float minor = MinorChanceRules.StartFor(3f); int phase = 0;
        Near(minor, 0.3f, "Minor default window starts at 0.3 percent");
        foreach (float expected in new[] { 0.6f, 1.2f, 2.4f, 2.5f, 2.6f })
        {
            MinorChanceRules.AfterSearch(ref minor, ref phase, 3f, true, false);
            Near(minor, expected, "Minor misses first double then add 0.1 percentage points per search");
        }
        MinorChanceRules.AfterSearch(ref minor, ref phase, 3f, true, true);
        Near(minor, 1.3f, "Minor win halves its independent window");
        MinorChanceRules.AfterSearch(ref minor, ref phase, 3f, true, false);
        Near(minor, 1.4f, "Minor recovery remains additive after a win");
        float paused = minor; int pausedPhase = phase;
        MinorChanceRules.AfterSearch(ref minor, ref phase, 3f, false, false);
        MinorChanceRules.AfterSearch(ref minor, ref phase, 3f, false, true);
        Near(minor, paused, "Fixed minor mode pauses both miss and win updates");
        Check(phase == pausedPhase, "Fixed minor mode preserves its phase");
        Near(MinorChanceRules.Current(minor, 3f, false), 3f, "Fixed minor mode uses the cap directly");
        MinorChanceRules.AfterSearch(ref minor, ref phase, 0f, true, false);
        Near(minor, paused, "Zero minor cap pauses window progress");
        Near(MinorChanceRules.Current(minor, 0f, true), 0f, "Zero cap disables minor awards");
        foreach (float cap in new[] { 0.1f, 1f, 3f, 5f, 10f })
        {
            minor = MinorChanceRules.StartFor(cap); phase = 0;
            for (int search = 0; search < 200; ++search)
            {
                float current = MinorChanceRules.Current(minor, cap, true);
                Check(current >= 0f && current <= cap, "Minor window always respects its configured cap");
                Near(current * PerkCatalog.MinorMultiplier(0), current / 10f, "Low reputation scales current minor odds, not just its cap");
                MinorChanceRules.AfterSearch(ref minor, ref phase, cap, true, search % 23 == 0);
            }
        }
        Near(MinorChanceRules.Current(float.NaN, 3f, true), 0.3f, "Invalid stored minor state falls back to its starting probability");
        RewardExpectation parts = new RewardExpectation(1f, 0.6f, 1000f, 200f);
        Near(parts.JackpotEv, 10f, "Daily jackpot EV uses current actual odds");
        Near(parts.MinorEv, 200f * 0.006f * 0.99f, "Minor EV uses current window odds and jackpot precedence");
    }
}
