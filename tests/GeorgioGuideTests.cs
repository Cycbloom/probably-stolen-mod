using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DumpingGroundMap;
using HarmonyLib;

internal static class GeorgioGuideTests
{
    private const string Owner = "test.dumping-ground.guide";
    private static int checks, today = 5, saves, points = 20;
    private static bool hasStore = true, rejectVisitor;
    private static bool tokenSpace = true;
    private static int tokens, notes, dismissals;
    private static string run = "a", replacement;
    private static readonly Dictionary<string, string> data = new Dictionary<string, string>();

    internal static int Run()
    {
        BookingRules();
        GiftRules();
        LootRules();
        LayoutRules();
        DialogueAndPersistence();
        Console.WriteLine("PASS: " + checks + " Georgio guide checks (first-customer queue, choice graph, save receipts, one-visit rules, stacked loot and localized footer widths)");
        return checks;
    }

    private static void BookingRules()
    {
        foreach (int tier in GeorgioGuide.Tiers)
        foreach (Region region in Region.All)
        {
            string id = region.Id;
            if (!GuideBooking.CanChoose(tier, id)) continue;
            var pending = new GuideBooking(id, 1, tier: tier);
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
                GuideBooking loaded = GuideBooking.Parse(booking.Encode(), tier);
                Check(loaded.Status == booking.Status && loaded.Day == booking.Day && loaded.RegionId == id && loaded.Tier == tier,
                    "pending, active and consumed state survive save/reload");
            }
        }
        Check(GuideBooking.Parse("").Status == 0, "existing saves can receive new guide independently of letters");
        foreach (Region region in Region.All)
        {
            Check(!GuideBooking.CanChoose(80, region.Id) && !GuideBooking.CanChoose(100, region.Id),
                "80 and 100 never offer a guided trip");
            foreach (int tier in GeorgioGuide.Tiers)
                Check(GuideBooking.CanChoose(tier, region.Id) == (tier == 20 ? region.Id == "scrap" || region.Id == "water"
                    : tier == 40 ? region.Id == "vehicles" || region.Id == "med" : region.Id == "electronics" || region.Id == "weapons"),
                    "each guide tier is limited to its two newly opened destinations");
        }
        Check(GuideBooking.Parse("vehicles:1:-1", 40).Status == 1
            && GuideBooking.Parse("vehicles:1:-1", 20).Status == 3, "receipts cannot migrate into a different tier");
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
        Check(GeorgioGuide.CanOffer(20, 0, 5, 4), "20 points alone unlocks offer without native story prerequisites");
        Check(!GeorgioGuide.CanOffer(19, 0, 5, 4), "20 points required");
        foreach (int status in new[] { 1, 2, 3 })
            Check(!GeorgioGuide.CanOffer(100, status, 5, 4), "rep recovery cannot reissue guide");
        Check(!GeorgioGuide.CanOffer(20, 0, 5, 5), "dismissed offer retries on another day");
        Check(!GeorgioGuide.CanOffer(20, 0, 0, -1), "offer waits for a real opening day");
    }

    private static void LootRules()
    {
        foreach (string id in new[] { "scrap", "water", "vehicles", "med", "electronics", "weapons" })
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
            Prefix(harmony, typeof(GeorgioMilestones), "SaveVisit", "Save");
            Body(harmony, AccessTools.Method(typeof(GeorgioMilestones), "HandOverGift"), "GiveGift");
            Body(harmony, AccessTools.Method(typeof(GeorgioGuide), "Dismiss"), "Dismiss");
            Prefix(harmony, typeof(ModLog), "Log", "Ignore");
            Prefix(harmony, typeof(ModLog), "Warning", "Ignore");
            Prefix(harmony, typeof(Reputation), "get_PerkPoints", "Points");
            Prefix(harmony, typeof(StoreClientFactionSetup), "InitScav", "Ignore");
            Prefix(harmony, typeof(StoreClient), "CompleteClientCreation", "Ignore");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "GetModData"), "ReadData");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "SetModData"), "WriteData");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "GetModDataInt"), "ReadInt");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "SetModDataInt"), "WriteInt");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "GetModDataBool"), "ReadBool");
            Body(harmony, AccessTools.Method(typeof(ModHelper), "SetModDataBool"), "WriteBool");
            Body(harmony, AccessTools.Method(typeof(StoreClientManager), "IsClientBlockedByKnownSnitch"), "Blocked");
            Body(harmony, AccessTools.Method(typeof(StoreClientManager), "IsClientBlockedByBannedCommissary"), "Allowed");
            // The beta's specialist filter reads scene-owned PlayerStore state.
            var specialistFilter = AccessTools.Method(typeof(StoreClientManager), "IsClientBlockedBySpecialist");
            if (specialistFilter != null) Body(harmony, specialistFilter, "Allowed");
            Body(harmony, AccessTools.Method(typeof(StoreClientManager), "IsClientBlockedByPopCulture"), "Allowed");
            Body(harmony, AccessTools.Method(typeof(LocHelper), "GetLocalizedClientName"), "ClientName");
            Body(harmony, AccessTools.Method(typeof(DirectoryMaster), "Item", new[] { typeof(string), typeof(bool) }), "Item");
            Body(harmony, AccessTools.Method(typeof(Dialogue), "AddChoice"), "Choice");
            Body(harmony, AccessTools.Method(typeof(Dialogue), "SetText", new[] { typeof(string), typeof(string) }), "Text");
            Core.Enabled = true;
            data.Clear(); run = "a";
            GeorgioGuide.Register();
            GeorgioMilestones.Register();
            QueueRules();
            MilestoneRules();
            LegacyGuideRules();
            LegacyNoteRules();
            SavingRules();
            StoreClient client = StoreClientListDict.storeClientDict[GeorgioGuide.ClientId]();
            Check(client.identifier == GeorgioGuide.ClientId && client.sourceModId == Core.Id && client.spriteName == "george",
                "native factory lookup restores dedicated mod client and original portrait");
            Check(client.clientIntent == StoreClient.ClientIntent.DIALOGUE, "visit is native dialogue intent");
            Dialogue line = client.mainDialogue;
            int lines = 1;
            while (line.nextDialogue != null) { line = line.nextDialogue; ++lines; }
            Check(lines == 4 && line.choices.Count == 2, "four Georgio lines followed directly by two destinations");
            for (int i = 0; i < line.choices.Count; ++i)
            {
                Dialogue choice = line.choices[i].Item2;
                Check(choice.title == "PLAYER" && choice.plainText.Length > 0, "native choice bubble displays player option");
                Check(choice.nextDialogue != null && choice.nextDialogue.endAction != null,
                    "all branches include NPC reply and end by dismissing visitor");
            }
            Check(GeorgioGuide.Read().Status == 0 && line.choices[0].Item3 != null
                && line.choices[1].Item3 != null, "both destinations grant a reward on choice");
            line.choices[0].Item3();
            Check(GeorgioGuide.Read().RegionId == "scrap" && GeorgioGuide.Read().Status == 1 && saves == 1,
                "choosing scrap persists reservation and requests save");
            Region scrap = Array.Find(Region.All, r => r.Id == "scrap");
            Region water = Array.Find(Region.All, r => r.Id == "water");
            string reservedBadge = GeorgioGuide.Badge(scrap);
            Check(reservedBadge.Length > 0 && GeorgioGuide.Summary().Contains(scrap.Name),
                "map shows reserved guide and destination without focusing it");
            Check(GeorgioGuide.Badge(water) == "" && !GeorgioGuide.Summary().Contains(water.Name),
                "guide badge appears only at the chosen destination");
            Check(GeorgioGuide.Read().Status == 1 && saves == 1,
                "drawing guide UI never starts or saves the reservation");
            line.choices[1].Item3();
            Check(GeorgioGuide.Read().RegionId == "scrap" && saves == 1, "repeated callback cannot replace or duplicate reward");
            Check(!line.IsChoiceEnabledAt(0) && !line.IsChoiceEnabledAt(1), "already claimed choices are disabled");
            run = "b";
            GeorgioGuide.Accept("water");
            Check(GeorgioGuide.Read().RegionId == "water", "another save has independent choice");
            run = "a";
            Check(GeorgioGuide.Read().RegionId == "scrap", "returning to save restores its own receipt");
            ModHelper.SetModData(Core.Id, GeorgioGuide.BookingKey, GeorgioGuide.Read().Begin(today).Encode());
            Check(GeorgioGuide.Badge(scrap).Length > 0 && GeorgioGuide.Badge(scrap) != reservedBadge,
                "first search changes the badge from booked to active");
            ++today;
            Check(GeorgioGuide.Badge(scrap) == "" && GeorgioGuide.Summary() == "",
                "expired active visit has no misleading guide UI");
            --today;
            GeorgioGuide.Leave(); GeorgioGuide.Leave();
            Check(GeorgioGuide.Read().Status == 3, "real runtime leave settles started booking idempotently");
            Check(GeorgioGuide.Badge(scrap) == "" && GeorgioGuide.Summary() == "",
                "leaving clears the guide badge and summary");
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
            GeorgioGuide.Unregister(); GeorgioMilestones.Unregister(); Core.Enabled = enabled; hasStore = true; harmony.UnpatchAll(Owner);
        }
    }

    private static void MilestoneRules()
    {
        run = "milestones"; today = 20; points = 100; tokens = 0; notes = 0;
        var manager = new StoreClientManager();
        var ordinary = new StoreClient { identifier = "ordinary" };
        manager.GetClientStack().Add(ordinary);
        GeorgioMilestones.Queue(manager);
        Check(manager.GetClientStack()[0].identifier == GeorgioGuide.ClientId,
            "high reputation still receives initial route choice first");
        manager.GetClientStack().RemoveAt(0);
        GeorgioGuide.Accept("water");
        GeorgioMilestones.Queue(manager);
        Check(manager.GetClientStack().Count == 1, "accepting route cannot create a second milestone on same day");

        foreach (MilestoneVisit visit in MilestoneVisits.All)
        {
            ++today;
            GeorgioMilestones.Queue(manager);
            StoreClient client = manager.GetClientStack()[0];
            Check(client.identifier == visit.ClientId && client.spriteName == "george"
                && manager.GetClientStack()[1] == ordinary, "tiers arrive one per day in ascending order and at queue head");
            Check(tokens == 0, "creating or scheduling any tier never gives token at opening");
            GeorgioMilestones.Queue(manager);
            Check(manager.GetClientStack().Count == 2, "repeat opening cannot duplicate scheduled milestone");
            manager.GetClientStack().Insert(0, new StoreClient { identifier = "late" });
            GeorgioMilestones.Prioritize(manager);
            Check(manager.GetClientStack()[0] == client, "later-tier visit also keeps priority before dispatch");
            manager.GetClientStack().RemoveAt(1);
            manager.GetClientStack().RemoveAt(0); // Native dispatch consumes the queue entry on arrival.
            Dialogue line = client.mainDialogue;
            int count = 1;
            while (line.nextDialogue != null) { line = line.nextDialogue; ++count; }
            Check(count == 4 && line.choices.Count == (visit.HasGuide ? 2 : 1) && line.choices[0].Item2.title == "PLAYER",
                "40/60 have two destinations; 80/100 only have a story acknowledgement");
            Action end = line.choices[0].Item2.nextDialogue.endAction;
            Check(end != null && !ReadBool(Core.Id, visit.ReceiptKey, false), "scheduling does not mark dialogue completed");
            if (visit.HasGuide)
            {
                Check(!GeorgioMilestones.Finish(visit), "guide scene cannot finish without its location choice");
                line.choices[0].Item3();
                GuideBooking booking = GeorgioGuide.Read(visit.Threshold);
                Check(booking.Status == 1 && booking.RegionId == (visit.Threshold == 40 ? "vehicles" : "electronics"),
                    "native choice reserves the matching tier and chosen area");
                line.choices[1].Item3();
                Check(GeorgioGuide.Read(visit.Threshold).RegionId == booking.RegionId,
                    "second choice callback cannot replace or duplicate the first reservation");
                Check(GeorgioGuide.Read().RegionId == "water" && GeorgioGuide.Read().Status == 1,
                    "later tiers preserve an unused 20-point reservation");
                Check(!line.IsChoiceEnabledAt(0) && !line.IsChoiceEnabledAt(1), "claimed tier disables both choices");
            }
            else
            {
                Check(line.choices[0].Item3 == null && GeorgioGuide.Read(80).Status == 0 && GeorgioGuide.Read(100).Status == 0,
                    "80/100 acknowledgement cannot grant guide help");
            }
            if (visit.Threshold != 100)
            {
                GeorgioMilestones.Arrived(client);
                Check(tokens == 0 && notes == 0, "40/60/80 actual arrivals do not give token or milestone note");
                end();
                Check(ReadBool(Core.Id, visit.ReceiptKey, false), "actual dialogue ending records independent completion");
                GeorgioMilestones.Queue(manager);
                Check(manager.GetClientStack().Count == 1, "finished scene cannot spawn next scene on same day");
            }
            else
            {
                Check(!GeorgioMilestones.Finish(visit) && tokens == 0, "100 completion cannot give a token before actual arrival");
                tokenSpace = false;
                GeorgioMilestones.Arrived(client); end();
                Check(tokens == 0 && !ReadBool(Core.Id, visit.ReceiptKey, false),
                    "full counter leaves 100-tier dialogue pending without phantom receipt");
                ++today; tokenSpace = true;
                GeorgioMilestones.Queue(manager);
                Check(manager.GetClientStack()[0].identifier == visit.ClientId && tokens == 0,
                    "full counter retries with another actual visit, never an automatic opening gift");
                StoreClient retry = manager.GetClientStack()[0]; manager.GetClientStack().RemoveAt(0);
                GeorgioMilestones.Arrived(retry);
                Check(tokens == 1 && ReadBool(Core.Id, ScavengerMilestones.LegacyTokenGivenKey, false),
                    "actual 100-tier arrival hands over exactly one token using legacy receipt");
                Check(notes == 1 && ReadBool(Core.Id, ScavengerMilestones.NoteGivenKey, false),
                    "100-tier arrival includes exactly one scavenger note with the token");
                Check(GeorgioMilestones.Finish(visit), "successful handover permits story completion");
                GeorgioMilestones.Arrived(retry);
                Check(tokens == 1 && GeorgioMilestones.Finish(visit), "repeated arrival or dialogue callbacks cannot duplicate token");
            }
        }
        ++today;
        GeorgioMilestones.Queue(manager);
        Check(manager.GetClientStack().Count == 1, "completed high-reputation save stops receiving milestone visitors");
        points = 19; ++today; GeorgioMilestones.Queue(manager);
        points = 100; ++today; GeorgioMilestones.Queue(manager);
        Check(manager.GetClientStack().Count == 1, "dropping and regaining reputation cannot replay completed scenes");

        run = "legacy-token";
        WriteBool(Core.Id, ScavengerMilestones.LegacyTokenGivenKey, true);
        var last = MilestoneVisits.All[3];
        StoreClient existingOwner = last.Factory();
        Check(existingOwner.mainDialogue.nextDialogue.plainText == last.Text(2, "Georgio", true),
            "legacy owner hears keep-your-token branch, without a second gift promise");
        GeorgioMilestones.Arrived(existingOwner);
        Check(tokens == 1 && GeorgioMilestones.Finish(last), "legacy token owner completes visit without receiving another token");
        Check(notes == 2, "legacy token owner receives only the missing note");
        run = "other-visitors";
        GeorgioMilestones.Arrived(ordinary); GeorgioMilestones.Arrived(null);
        Check(!ReadBool(Core.Id, GeorgioMilestones.TokenVisitArrivedKey, false) && tokens == 1,
            "vanilla visitors cannot trigger mod token delivery");
        Core.Enabled = false;
        GeorgioMilestones.Arrived(last.Factory());
        Check(tokens == 1, "disabled arrival cannot give a token");
        Core.Enabled = true;
        today = 5; points = 20; run = "a"; saves = 0;
    }

    private static void LegacyGuideRules()
    {
        run = "legacy-story"; today = 30; points = 100;
        ModHelper.SetModData(Core.Id, GeorgioGuide.BookingKey, "scrap:3:20");
        foreach (MilestoneVisit visit in MilestoneVisits.All) WriteBool(Core.Id, visit.ReceiptKey, true);
        WriteBool(Core.Id, ScavengerMilestones.NoteGivenKey, true);
        WriteBool(Core.Id, ScavengerMilestones.LegacyTokenGivenKey, true);
        var manager = new StoreClientManager();
        foreach (int tier in new[] { 40, 60 })
        {
            GeorgioMilestones.Queue(manager);
            StoreClient visitor = manager.GetClientStack()[0];
            Check(visitor.identifier == MilestoneVisits.All[tier == 40 ? 0 : 1].ClientId,
                "legacy completed story without a reward receipt catches up in order");
            manager.GetClientStack().RemoveAt(0);
            Dialogue line = visitor.mainDialogue;
            while (line.nextDialogue != null) line = line.nextDialogue;
            Check(line.choices.Count == 2, "legacy story replay offers the missing guide choice");
            line.choices[1].Item3(); line.choices[1].Item2.nextDialogue.endAction();
            Check(GeorgioGuide.Read(tier).RegionId == (tier == 40 ? "med" : "weapons"),
                "both alternative destinations can receive the guide reward");
            ++today;
        }
        GeorgioMilestones.Queue(manager);
        Check(manager.GetClientStack().Count == 0 && GeorgioGuide.Read(80).Status == 0 && GeorgioGuide.Read(100).Status == 0,
            "legacy 80/100 stories are not replayed or given new help");
        Region med = Array.Find(Region.All, r => r.Id == "med"), weapons = Array.Find(Region.All, r => r.Id == "weapons");
        Check(GeorgioGuide.Summary().Contains(med.Name) && GeorgioGuide.Summary().Contains(weapons.Name),
            "map summary includes independent pending reservations");
        Check(GeorgioGuide.Badge(med).Length > 0 && GeorgioGuide.Details(weapons).Length > 0,
            "later tiers use the existing map badges and effect descriptions");
        GuideBooking before = GeorgioGuide.Read(40);
        var search = new Harmony(Owner + ".search");
        Region selectedBefore = Picker.ChosenRegion;
        try
        {
            Prefix(search, typeof(GeorgioGuide), "get_Here", "AllowedSearch");
            Prefix(search, typeof(ScavHelper), "CanScavenge", "AllowedSearch");
            AccessTools.Property(typeof(Picker), "ChosenRegion").SetValue(null, med, null);
            GuideBooking started = GeorgioGuide.BeginSearch();
            Check(started != null && started.Tier == 40 && GeorgioGuide.ForRegion(med).Status == 2
                && GeorgioGuide.Read(60).Status == 1, "real search hook starts only the selected tier");
            Check(GeorgioGuide.BeginSearch() == null, "subsequent searches do not restart the guide visit");
            GeorgioGuide.CancelSearch(started);
            Check(GeorgioGuide.Read(40).Status == 1 && GeorgioGuide.Read().Status == 3,
                "cancelled search restores its own tier without rearming the old 20-point gift");
            GeorgioGuide.BeginSearch();
        }
        finally
        {
            AccessTools.Property(typeof(Picker), "ChosenRegion").SetValue(null, selectedBefore, null);
            search.UnpatchAll(Owner + ".search");
        }
        GeorgioGuide.Leave();
        Check(GeorgioGuide.Read(40).Status == 3 && GeorgioGuide.Read(60).Status == 1
            && GeorgioGuide.Badge(med) == "" && GeorgioGuide.Badge(weapons).Length > 0,
            "leaving consumes only started help and updates each region badge");
        Check(!GeorgioGuide.Accept("med", 40) && !GeorgioGuide.Accept("weapons", 80)
            && !GeorgioGuide.Accept("electronics", 100) && !GeorgioGuide.Accept("weapons", 40),
            "used tiers, unsupported tiers and wrong destinations cannot grant rewards");
        run = "independent-save";
        Check(GeorgioGuide.Read(40).Status == 0 && GeorgioGuide.Read(60).Status == 0 && GeorgioGuide.Summary() == "",
            "new save does not inherit other runs' guide help");
        run = "a"; today = 5; points = 20; saves = 0;
    }

    private static void LegacyNoteRules()
    {
        run = "legacy-missing-note"; today = 40; points = 100;
        foreach (MilestoneVisit visit in MilestoneVisits.All) WriteBool(Core.Id, visit.ReceiptKey, true);
        ModHelper.SetModData(Core.Id, GeorgioGuide.KeyFor(20), "scrap:3:1");
        ModHelper.SetModData(Core.Id, GeorgioGuide.KeyFor(40), "med:3:2");
        ModHelper.SetModData(Core.Id, GeorgioGuide.KeyFor(60), "weapons:3:3");
        WriteBool(Core.Id, ScavengerMilestones.LegacyTokenGivenKey, true);
        int tokensBefore = tokens, notesBefore = notes;
        var manager = new StoreClientManager();
        GeorgioMilestones.Queue(manager);
        Check(manager.GetClientStack().Count == 1 && manager.GetClientStack()[0].identifier == MilestoneVisits.All[3].ClientId,
            "completed 100-tier save with token but no note schedules a note-only visit");
        StoreClient visitor = manager.GetClientStack()[0]; manager.GetClientStack().RemoveAt(0);
        Check(tokens == tokensBefore && notes == notesBefore, "queueing note catch-up never delivers at opening");
        GeorgioMilestones.Arrived(visitor); GeorgioMilestones.Arrived(visitor);
        Check(tokens == tokensBefore && notes == notesBefore + 1 && ScavengerMilestones.NoteGiven,
            "actual catch-up arrival gives one missing note and never a second token");
        Check(GeorgioMilestones.Finish(MilestoneVisits.All[3]), "note catch-up can finish normally");
        ++today; GeorgioMilestones.Queue(manager);
        Check(manager.GetClientStack().Count == 0, "received note stops catch-up visits");
        run = "a"; today = 5; points = 20; saves = 0;
    }

    private static void GiftRules()
    {
        foreach (bool hadToken in new[] { false, true })
        foreach (bool hadNote in new[] { false, true })
        {
            bool tokenReceipt = hadToken, noteReceipt = hadNote;
            var placed = new List<string>();
            Check(ScavengerMilestones.Give(hadToken, hadNote,
                () => { Check(!hadToken, "never create an already received token"); return "token"; },
                () => { Check(!hadNote, "never create an already received note"); return "note"; },
                item => { placed.Add(item); return true; }, items => placed.RemoveAll(items.Contains),
                (token, note) => { tokenReceipt = token; noteReceipt = note; }), "missing gift parts can be delivered");
            Check(tokenReceipt && noteReceipt && placed.Count == (hadToken ? 0 : 1) + (hadNote ? 0 : 1),
                "all combinations deliver exactly the missing gift parts");
        }
        var partial = new List<string>();
        bool tokenGiven = false, noteGiven = false;
        Check(!ScavengerMilestones.Give(false, false, () => "token", () => "note",
            item => { if (partial.Count == 1) return false; partial.Add(item); return true; },
            items => partial.RemoveAll(items.Contains), (token, note) => { tokenGiven = token; noteGiven = note; })
            && partial.Count == 0 && !tokenGiven && !noteGiven,
            "room for token but not note rolls back both and retains pending receipts");
        bool failOnce = true;
        try
        {
            ScavengerMilestones.Give(false, false, () => "token", () => "note",
                item => { partial.Add(item); return true; }, items => partial.RemoveAll(items.Contains),
                (token, note) => {
                    tokenGiven = token;
                    if (failOnce) { failOnce = false; throw new Exception("partial receipt failure"); }
                    noteGiven = note;
                });
            Check(false, "receipt failure must be observable");
        }
        catch (Exception error) { Check(error.Message == "partial receipt failure", "receipt error preserved"); }
        Check(partial.Count == 0 && !tokenGiven && !noteGiven, "partial receipt writes and both items roll back together");
    }

    private static PlayerStore saveOwner;
    private static void SavingRules()
    {
        Check(SaveTiming.Allows(PlayerStore.StoreState.MORNING) && SaveTiming.Allows(PlayerStore.StoreState.CLOSED),
            "native morning and closed save points remain allowed");
        Check(!SaveTiming.Allows(PlayerStore.StoreState.OPEN) && !SaveTiming.Allows((PlayerStore.StoreState)999),
            "open shops and unknown phases cannot be force-saved");
        var saving = new Harmony(Owner + ".saving");
        try
        {
            saveOwner = (PlayerStore)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(PlayerStore));
            saveOwner.storeState = PlayerStore.StoreState.OPEN;
            saveOwner.storeClientManager = new StoreClientManager();
            saveOwner.storeClientManager.GetClientStack().Add(new StoreClient { identifier = "remaining" });
            Body(saving, AccessTools.PropertyGetter(typeof(PlayerStore), "Instance"), "SaveOwner");
            Check(!Reputation.SaveNow("Georgio milestone completed"),
                "actual SaveNow stops before touching scene or native save while shop is open");
            Check(saveOwner.storeState == PlayerStore.StoreState.OPEN && saveOwner.storeClientManager.GetClientStack().Count == 1,
                "guard preserves current phase and queue rather than regenerating or clearing clients");
        }
        finally { saving.UnpatchAll(Owner + ".saving"); saveOwner = null; }
    }
    private static PlayerStore SaveOwner() { return saveOwner; }

    private static void QueueRules()
    {
        var opening = (HarmonyPatch)Attribute.GetCustomAttribute(typeof(GuideClientPatch), typeof(HarmonyPatch));
        var dispatch = (HarmonyPatch)Attribute.GetCustomAttribute(typeof(GuideNextClientPatch), typeof(HarmonyPatch));
        Check(opening.info.declaringType == typeof(PlayerStore) && opening.info.methodName == "OnShutterOpened",
            "opening hook runs after both native daily and future queues are assembled");
        Check(dispatch.info.declaringType == typeof(PlayerStore) && dispatch.info.methodName == "GetNextClient",
            "dispatch hook restores priority immediately before native index-zero dequeue");
        run = "queue";
        var manager = new StoreClientManager();
        var nativeGeorgio = new StoreClient { identifier = "georgio1", spriteName = "george" };
        var ordinary = new StoreClient { identifier = "ordinary" };
        var scheduled = new StoreClient { identifier = "scheduled" };
        var queue = manager.GetClientStack();
        queue.AddRange(new[] { nativeGeorgio, ordinary, scheduled });
        points = 19;
        GeorgioGuide.Queue(manager);
        Check(queue.Count == 3 && queue[0] == nativeGeorgio, "below 20 leaves native queue untouched");
        points = 20;
        GeorgioGuide.Queue(manager);
        StoreClient guide = queue[0];
        Check(guide.identifier == GeorgioGuide.ClientId && queue.Count == 4,
            "native AddNextClient places guide first immediately at 20 without having met original actor");
        Check(queue[1] == nativeGeorgio && queue[2] == ordinary && queue[3] == scheduled,
            "original Georgio and other story visitors remain in their relative order");
        Check(ModHelper.GetModDataInt(Core.Id, GeorgioGuide.VisitDayKey, -1) == today,
            "successful native insertion records offer day");
        GeorgioGuide.Queue(manager);
        Check(queue.Count == 4 && queue[0] == guide, "repeated opening keeps a single existing visitor");

        var laterInsertion = new StoreClient { identifier = "later-morning-hook" };
        queue.Insert(0, laterInsertion);
        GeorgioGuide.Prioritize(manager);
        Check(queue[0] == guide && queue[1] == laterInsertion && queue[2] == nativeGeorgio,
            "dispatch prioritization restores first place after another morning insertion");
        Check(queue.Count == 5 && queue[3] == ordinary && queue[4] == scheduled,
            "dispatch prioritization preserves all other visitors and their order");

        var restored = new StoreClientManager();
        restored.GetClientStack().AddRange(queue);
        GeorgioGuide.Queue(restored);
        Check(restored.GetClientStack().Count == 5 && restored.GetClientStack()[0] == guide,
            "restored pending visitor is reused rather than duplicated");
        queue.RemoveAt(0);
        GeorgioGuide.Queue(manager);
        Check(queue.Count == 4 && queue[0] == laterInsertion,
            "already visited offer does not reappear on same-day reopening");
        ++today;
        GeorgioGuide.Queue(manager);
        Check(queue.Count == 5 && queue[0].identifier == GeorgioGuide.ClientId && queue[0] != guide,
            "unclaimed offer returns first next day");
        queue.RemoveAt(0);
        foreach (int status in new[] { 1, 2, 3 })
        {
            ModHelper.SetModData(Core.Id, GeorgioGuide.BookingKey, new GuideBooking("scrap", status, today).Encode());
            ++today;
            GeorgioGuide.Queue(manager);
            Check(queue.Count == 4, "reserved, started and completed guide never creates another offer");
        }

        run = "rejected";
        var rejected = new StoreClientManager();
        rejectVisitor = true;
        GeorgioGuide.Queue(rejected);
        Check(rejected.GetClientStack().Count == 0
            && ModHelper.GetModDataInt(Core.Id, GeorgioGuide.VisitDayKey, -1) == -1,
            "native rejected insertion leaves no day receipt");
        rejectVisitor = false;
        GeorgioGuide.Queue(rejected);
        Check(rejected.GetClientStack().Count == 1, "rejected insertion can retry successfully same day");
        rejected.GetClientStack().Insert(0, ordinary);
        Core.Enabled = false;
        GeorgioGuide.Queue(rejected); GeorgioGuide.Prioritize(rejected);
        Check(rejected.GetClientStack().Count == 2 && rejected.GetClientStack()[0] == ordinary,
            "disabled callbacks do not reorder or create customers");
        Core.Enabled = true; hasStore = false;
        GeorgioGuide.Queue(rejected); GeorgioGuide.Prioritize(rejected);
        Check(rejected.GetClientStack().Count == 2 && rejected.GetClientStack()[0] == ordinary,
            "callbacks without loaded save do not reorder or create customers");
        hasStore = true; today = 5; points = 20; run = "a";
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
    private static bool AllowedSearch(ref bool __result) { __result = true; return false; }
    private static bool Points(ref int __result) { __result = points; return false; }
    private static bool Save() { ++saves; return false; }
    private static string ReadData(string mod, string key, string fallback)
    { string value; return data.TryGetValue(run + ":" + key, out value) ? value : fallback; }
    private static void WriteData(string mod, string key, string value) { data[run + ":" + key] = value; }
    private static int ReadInt(string mod, string key, int fallback)
    { int value; return int.TryParse(ReadData(mod, key, ""), out value) ? value : fallback; }
    private static void WriteInt(string mod, string key, int value)
    { WriteData(mod, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
    private static bool ReadBool(string mod, string key, bool fallback)
    { bool value; return bool.TryParse(ReadData(mod, key, ""), out value) ? value : fallback; }
    private static void WriteBool(string mod, string key, bool value) { WriteData(mod, key, value.ToString()); }
    private static bool GiveGift()
    {
        return ScavengerMilestones.Give(ReadBool(Core.Id, ScavengerMilestones.LegacyTokenGivenKey, false),
            ReadBool(Core.Id, ScavengerMilestones.NoteGivenKey, false), () => "token", () => "note",
            item => { if (!tokenSpace) return false; if (item == "token") ++tokens; else ++notes; return true; },
            items => { foreach (string item in items) { if (item == "token" && tokenSpace) --tokens; else if (item == "note" && tokenSpace) --notes; } },
            (token, note) => { WriteBool(Core.Id, ScavengerMilestones.LegacyTokenGivenKey, token);
                WriteBool(Core.Id, ScavengerMilestones.NoteGivenKey, note); });
    }
    private static void Dismiss() { ++dismissals; }
    private static bool Blocked(StoreClient client) { return rejectVisitor; }
    private static bool Allowed(StoreClient client) { return false; }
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
