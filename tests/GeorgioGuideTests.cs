using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DumpingGroundMap;
using HarmonyLib;

internal static class GeorgioGuideTests
{
    private const string Owner = "test.dumping-ground.guide";
    private static int checks, today = 5, saves;
    private static bool hasStore = true;
    private static string run = "a", replacement;
    private static readonly Dictionary<string, string> data = new Dictionary<string, string>();

    internal static int Run()
    {
        BookingRules();
        LootRules();
        LayoutRules();
        DialogueAndPersistence();
        Console.WriteLine("PASS: " + checks + " Georgio guide checks (choice graph, save receipts, one-visit rules, stacked loot and localized footer widths)");
        return checks;
    }

    private static void BookingRules()
    {
        foreach (string id in new[] { "scrap", "water" })
        {
            var pending = new GuideBooking(id, 1);
            Check(pending.Applies(id, 5) && pending.Applies(id, 100), "unused reservation has no daily expiry");
            Check(!pending.Applies(id == "scrap" ? "water" : "scrap", 5), "only chosen destination benefits");
            Check(pending.Finish() == pending, "leaving without searching keeps reservation");
            var active = pending.Begin(5);
            Check(active.Status == 2 && active.Applies(id, 5), "first valid search starts benefit");
            Check(!active.Applies(id, 6) && active.Begin(6) == active, "started trip cannot renew on another day");
            var done = active.Finish();
            Check(done.Status == 3 && !done.Applies(id, 5) && done.Begin(6) == done, "leave consumes once and cannot rearm");
            foreach (GuideBooking booking in new[] { pending, active, done })
            {
                GuideBooking loaded = GuideBooking.Parse(booking.Encode());
                Check(loaded.Status == booking.Status && loaded.Day == booking.Day && loaded.RegionId == id,
                    "pending, active and consumed state survive save/reload");
            }
        }
        Check(GuideBooking.Parse("").Status == 0, "existing saves can receive new guide independently of letters");
        foreach (string bad in new[] { "bad", "gate:1:-1", "water:2:-1", "scrap:0:5", "water:4:7" })
            Check(GuideBooking.Parse(bad).Status == 3, "invalid/unknown receipt cannot duplicate rewards");
        Check(GuideBooking.Attempts(5, true) == 6 && GuideBooking.Attempts(10, true) == 11,
            "guide adds exactly one alongside native and paid outing bonuses");
        Check(GuideBooking.Attempts(0, true) == 0 && GuideBooking.Attempts(-1, true) == -1,
            "native inability to scavenge is preserved");
        Check(GuideBooking.Attempts(5, false) == 5, "other destinations have no extra attempt");
        Check(GuideBooking.WoundChance(0, true) == 0 && GuideBooking.WoundChance(10, true) == 5,
            "injury reduction preserves native immunity");
        Check(GuideBooking.WoundChance(RegionalEventRules.WoundChance(10, true), true) == 4,
            "injury multipliers compose without restoring prior risk");
        Check(GeorgioGuide.CanOffer(20, 0, true, false, false, false, 5, 4), "eligible visit is queued");
        Check(!GeorgioGuide.CanOffer(19, 0, true, false, false, false, 5, 4), "20 points required");
        foreach (int status in new[] { 1, 2, 3 })
            Check(!GeorgioGuide.CanOffer(100, status, true, false, false, false, 5, 4), "rep recovery cannot reissue guide");
        Check(!GeorgioGuide.CanOffer(20, 0, false, false, false, false, 5, 4), "original introduction comes first");
        Check(!GeorgioGuide.CanOffer(20, 0, true, true, false, false, 5, 4), "spaceflight departure defers visit");
        Check(!GeorgioGuide.CanOffer(20, 0, true, false, true, false, 5, 4), "arrested actor is not resurrected");
        Check(!GeorgioGuide.CanOffer(20, 0, true, false, false, true, 5, 4), "native visit and restored queue take precedence");
        Check(!GeorgioGuide.CanOffer(20, 0, true, false, false, false, 5, 5), "postponed dialogue retries on another day");
    }

    private static void LootRules()
    {
        foreach (string id in new[] { "scrap", "water" })
        foreach (int points in new[] { 20, 80, 100 })
        foreach (float junk in new[] { 0f, 50f, 100f })
        foreach (bool weekly in new[] { false, true })
        {
            Region region = Array.Find(Region.All, r => r.Id == id);
            var settings = new LootSettings(junk, 5f, 75f, 5f, 5f);
            var cache = new LootTableCache();
            RegionalEvent effect = weekly ? RegionalEvent.For(id) : null;
            EffectiveTable before = cache.Get(region, settings, points >= 80, 0.5f, points, effect);
            EffectiveTable after = cache.Get(region, settings, points >= 80, 0.5f, points, effect, null, true);
            Check(after.GuideBonus && after.RegionalEvent == effect, "guide coexists with weekly/native junk events");
            Check(after.Ev + 0.001f >= before.Ev && after.JunkChance <= before.JunkChance + 0.00001f,
                "guide never increases junk or reduces expected reward");
            float total = 0f;
            for (int i = 0; i < before.Count; ++i)
            {
                total += after.Probs[i];
                Check(after.Probs[i] >= 0 && !float.IsNaN(after.Probs[i]), "finite nonnegative probability");
                if (before.Slots[i].Kind != LootKind.Ordinary)
                    Check(after.Probs[i] == before.Probs[i], "valuable, crate and keycard chances are unchanged");
            }
            Check(Math.Abs(total - 1) < 0.001f, "ordinary-only rebalance preserves total mass");
            Check(ReferenceEquals(after, cache.Get(region, settings, points >= 80, 0.5f, points, effect, null, true)),
                "same guide table is cached");
            Check(ReferenceEquals(after, GuideLootRules.Apply(region, after, true)), "guide modifier is idempotent");
            EffectiveTable restored = cache.Get(region, settings, points >= 80, 0.5f, points, effect);
            Check(!restored.GuideBonus && Math.Abs(restored.JunkChance - before.JunkChance) < 0.000001f,
                "ending guide invalidates cached distribution");
            if (weekly) Check(after.WithoutRegionalEvent.GuideBonus, "weekly baseline also includes guide for accurate event EV");
        }
        Region gate = Region.All[0];
        EffectiveTable other = LootCalculator.Build(gate, LootPreset.For(0).Settings, false);
        Check(ReferenceEquals(other, GuideLootRules.Apply(gate, other, true)), "no modifier for unrelated areas");
    }

    private static void LayoutRules()
    {
        Check(Picker.FooterNoticeWidth(1380, 280) >= 280, "Spanish button can grow beyond former 164px cap");
        foreach (float width in new[] { 100f, 180f, 320f, 440f, 680f, 1380f })
        foreach (float preferred in new[] { 100f, 280f, 900f })
        {
            float actual = Picker.FooterNoticeWidth(width, preferred);
            Check(actual > 0 && actual + Math.Min(130f, width * .22f) + Math.Min(248f, width * .38f) + 24 <= width + .001f,
                "all footer buttons fit narrow windows and long translations");
        }
    }

    private static void DialogueAndPersistence()
    {
        var harmony = new Harmony(Owner);
        bool enabled = Core.Enabled;
        try
        {
            Prefix(harmony, typeof(PlayerStore), "get_HasInstance", "HasStore");
            Prefix(harmony, typeof(ScavengerOuting), "Today", "Today");
            Prefix(harmony, typeof(GeorgioGuide), "SaveReservation", "Save");
            Prefix(harmony, typeof(ModLog), "Log", "Ignore");
            Prefix(harmony, typeof(StoreClientFactionSetup), "InitScav", "Ignore");
            Prefix(harmony, typeof(StoreClient), "CompleteClientCreation", "Ignore");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "GetModData"), "ReadData");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "SetModData"), "WriteData");
            Body(harmony, AccessTools.Method(typeof(LocHelper), "GetLocalizedClientName"), "ClientName");
            Body(harmony, AccessTools.Method(typeof(DirectoryMaster), "Item", new[] { typeof(string), typeof(bool) }), "Item");
            Body(harmony, AccessTools.Method(typeof(Dialogue), "AddChoice"), "Choice");
            Body(harmony, AccessTools.Method(typeof(Dialogue), "SetText", new[] { typeof(string), typeof(string) }), "Text");
            Core.Enabled = true;
            data.Clear(); run = "a";
            GeorgioGuide.Register();
            StoreClient client = StoreClientListDict.storeClientDict[GeorgioGuide.ClientId]();
            Check(client.identifier == GeorgioGuide.ClientId && client.sourceModId == Core.Id && client.spriteName == "george",
                "native factory lookup restores dedicated mod client and original portrait");
            Check(client.clientIntent == StoreClient.ClientIntent.DIALOGUE, "visit is native dialogue intent");
            Dialogue line = client.mainDialogue;
            int lines = 1;
            while (line.nextDialogue != null) { line = line.nextDialogue; ++lines; }
            Check(lines == 4 && line.choices.Count == 3, "four Georgio lines followed by two destinations and postpone");
            for (int i = 0; i < line.choices.Count; ++i)
            {
                Dialogue choice = line.choices[i].Item2;
                Check(choice.title == "PLAYER" && choice.plainText.Length > 0, "native choice bubble displays player option");
                Check(choice.nextDialogue != null && choice.nextDialogue.endAction != null,
                    "all branches include NPC reply and end by dismissing visitor");
            }
            Check(GeorgioGuide.Read().Status == 0 && line.choices[2].Item3 == null, "postpone/preview never grant reward");
            line.choices[0].Item3();
            Check(GeorgioGuide.Read().RegionId == "scrap" && GeorgioGuide.Read().Status == 1 && saves == 1,
                "choosing scrap persists reservation and requests save");
            line.choices[1].Item3();
            Check(GeorgioGuide.Read().RegionId == "scrap" && saves == 1, "repeated callback cannot replace or duplicate reward");
            Check(!line.IsChoiceEnabledAt(0) && !line.IsChoiceEnabledAt(1), "already claimed choices are disabled");
            run = "b";
            GeorgioGuide.Accept("water");
            Check(GeorgioGuide.Read().RegionId == "water", "another save has independent choice");
            run = "a";
            Check(GeorgioGuide.Read().RegionId == "scrap", "returning to save restores its own receipt");
            ModHelper.SetModData(Core.Id, GeorgioGuide.BookingKey, GeorgioGuide.Read().Begin(today).Encode());
            GeorgioGuide.Leave(); GeorgioGuide.Leave();
            Check(GeorgioGuide.Read().Status == 3, "real runtime leave settles started booking idempotently");
            Core.Enabled = false;
            GeorgioGuide.Accept("water");
            Check(GeorgioGuide.Read().Status == 0 && GuideBooking.Parse(data["a:" + GeorgioGuide.BookingKey]).Status == 3,
                "disabled mod never awards or erases saved receipt");
            Core.Enabled = true; hasStore = false;
            GeorgioGuide.Accept("water");
            Check(GeorgioGuide.Read().Status == 0, "main menu never creates store for guide");
        }
        finally
        {
            GeorgioGuide.Unregister(); Core.Enabled = enabled; hasStore = true; harmony.UnpatchAll(Owner);
        }
    }

    private static void Prefix(Harmony h, Type type, string target, string method)
    {
        try { h.Patch(AccessTools.Method(type, target), prefix: new HarmonyMethod(typeof(GeorgioGuideTests), method)); }
        catch (Exception error) { throw new Exception("Guide test patch: " + type.Name + "." + target, error); }
    }
    private static void Body(Harmony h, MethodBase method, string target)
    {
        replacement = target;
        try { h.Patch(method, transpiler: new HarmonyMethod(typeof(GeorgioGuideTests), "ReplaceBody")); }
        catch (Exception error) { throw new Exception("Guide test body: " + method.DeclaringType.Name + "." + method.Name, error); }
    }
    private static IEnumerable<CodeInstruction> ReplaceBody(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        int count = original.GetParameters().Length + (original.IsStatic ? 0 : 1);
        for (int i = 0; i < count; ++i) yield return new CodeInstruction(OpCodes.Ldarg, i);
        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GeorgioGuideTests), replacement));
        yield return new CodeInstruction(OpCodes.Ret);
    }
    private static bool Ignore() { return false; }
    private static bool HasStore(ref bool __result) { __result = hasStore; return false; }
    private static bool Today(ref int __result) { __result = today; return false; }
    private static bool Save() { ++saves; return false; }
    private static string ReadData(string mod, string key, string fallback)
    { string value; return data.TryGetValue(run + ":" + key, out value) ? value : fallback; }
    private static void WriteData(string mod, string key, string value) { data[run + ":" + key] = value; }
    private static string ClientName(string key) { return "Georgio"; }
    private static GameItem Item(string id, bool copy) { return null; }
    private static Dialogue Text(Dialogue self, string title, string text)
    { self.title = title; self.plainText = text; return self; }
    private static Dialogue Choice(Dialogue self, GameItem item, string label, string tooltip, Dialogue next, Action action, Func<bool> enabled)
    {
        if (enabled != null) next.isDisabledFunc = d => !enabled();
        self.choices.Add(new ValueTuple<GameItem, Dialogue, Action>(item, next, action));
        return self;
    }
    private static void Check(bool condition, string message) { ++checks; if (!condition) throw new Exception(message); }
}
