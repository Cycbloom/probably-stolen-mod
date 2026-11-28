using System;
using System.Linq;

namespace DumpingGroundMap
{
    internal static class GeorgioGuide
    {
        internal const string ClientId = Core.Id + ".georgio_guide_20";
        internal const string BookingKey = "georgio_guide_20";
        internal const string VisitDayKey = "georgio_guide_offer_day";
        private static readonly Func<StoreClient> factory = CreateClient;

        internal static void Register() { StoreClientListDict.storeClientDict[ClientId] = factory; }
        internal static void Unregister()
        {
            Func<StoreClient> existing;
            if (StoreClientListDict.storeClientDict.TryGetValue(ClientId, out existing) && existing == factory)
                StoreClientListDict.storeClientDict.Remove(ClientId);
        }

        internal static GuideBooking Read()
        {
            return !Core.Enabled || !PlayerStore.HasInstance ? new GuideBooking()
                : GuideBooking.Parse(ModHelper.GetModData(Core.Id, BookingKey, ""));
        }
        private static void Write(GuideBooking booking)
        { ModHelper.SetModData(Core.Id, BookingKey, booking.Encode()); }

        internal static bool PreviewFor(Region region)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || region == null) return false;
            GuideBooking booking = Read();
            return (booking.Status == 1 || booking.Status == 2)
                && booking.Applies(region.Id, ScavengerOuting.Today());
        }
        internal static bool Here
        {
            get { return Core.Enabled && PlayerStore.HasInstance && Picker.IsAtDump(MapUIManager.Instance)
                && PreviewFor(Picker.ChosenRegion); }
        }
        internal static string Details(Region region)
        {
            return PreviewFor(region) ? Copy.Get(Read().Status == 1 ? "guide_reserved" : "guide_active", LocHelper.GetLocalizedClientName("name_georgio"))
                + "\n" + Copy.Get("guide_effects") : "";
        }

        internal static string Badge(Region region)
        {
            return PreviewFor(region) ? Copy.Get(Read().Status == 1 ? "guide_badge_reserved" : "guide_badge_active",
                LocHelper.GetLocalizedClientName("name_georgio")) : "";
        }

        internal static string Summary()
        {
            string regionId = Read().RegionId;
            Region region = Array.Find(Region.All, r => r.Id == regionId);
            string badge = Badge(region);
            return badge.Length > 0 ? region.Name + " · " + badge : "";
        }

        internal static GuideBooking BeginSearch()
        {
            if (!Here || !ScavHelper.CanScavenge()) return null;
            GuideBooking before = Read();
            if (before.Status != 1) return null;
            Write(before.Begin(ScavengerOuting.Today()));
            ModLogger.Info("Georgio guide started: " + before.RegionId);
            return before;
        }
        internal static void CancelSearch(GuideBooking before)
        { if (before != null && Core.Enabled && PlayerStore.HasInstance) Write(before); }
        internal static void Leave()
        {
            if (!Core.Enabled || !PlayerStore.HasInstance) return;
            GuideBooking before = Read(), after = before.Finish();
            if (after == before) return;
            Write(after);
            ModLogger.Info("Georgio guide completed: " + before.RegionId);
        }

        internal static bool CanOffer(int points, int status, int today, int lastOfferDay)
        {
            return points >= 20 && status == 0 && today >= 1 && today != lastOfferDay;
        }

        internal static void Prioritize(StoreClientManager manager)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || manager == null || Read().Status != 0) return;
            var queue = manager.GetClientStack();
            int index = queue.FindIndex(c => c != null && c.identifier == ClientId);
            if (index <= 0) return;
            StoreClient visitor = queue[index];
            queue.RemoveAt(index);
            queue.Insert(0, visitor);
        }

        internal static void Queue(StoreClientManager manager)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || manager == null) return;
            try
            {
                if (Read().Status != 0) return;
                // A restored visitor is moved, never recreated. Native Georgio visits
                // have their own IDs and remain in their existing relative order.
                if (manager.GetClientStack().Any(c => c != null && c.identifier == ClientId))
                {
                    Prioritize(manager);
                    return;
                }
                int today = ScavengerOuting.Today();
                if (!CanOffer(Reputation.Points, Read().Status, today,
                    ModHelper.GetModDataInt(Core.Id, VisitDayKey, -1))) return;
                StoreClient client = CreateClient();
                manager.AddNextClient(client);
                // AddNextClient can silently reject a visitor. A rejected queue is not a receipt.
                if (!manager.GetClientStack().Contains(client)) return;
                ModHelper.SetModDataInt(Core.Id, VisitDayKey, today);
                ModLogger.Info("Georgio guide offer queued first: day=" + today
                    + " points=" + Reputation.Points + " queued=" + manager.GetClientStack().Count);
            }
            catch (Exception error) { ModLogger.Warning("Georgio guide queue: " + error.Message); }
        }

        internal static StoreClient CreateClient()
        {
            StoreClient client = CreateVisitor(ClientId);
            Dialogue line = client.mainDialogue;
            for (int i = 1; i <= 4; ++i)
            {
                line.SetText(client.displayName, Copy.Get("guide_line_" + i, client.displayName));
                if (i < 4) line = line.NextDialogue();
            }
            AddChoice(line, client.displayName, "scrap");
            AddChoice(line, client.displayName, "water");
            client.CompleteClientCreation(false);
            return client;
        }

        internal static StoreClient CreateVisitor(string id)
        {
            var client = new StoreClient();
            client.identifier = id;
            client.nonShootable = true;
            client.arrestable = false;
            client.displayName = LocHelper.GetLocalizedClientName("name_georgio");
            client.spriteName = "george";
            client.clientFaction = "FACTION_LOWER_LEVEL";
            StoreClientFactionSetup.InitScav(client);
            client.clientIntent = StoreClient.ClientIntent.DIALOGUE;
            ModHelper.SetClientSource(client, Core.Id);
            return client;
        }

        private static void AddChoice(Dialogue line, string name, string regionId)
        {
            Dialogue choice = new Dialogue().SetText("PLAYER", Copy.Get("guide_choose_" + regionId));
            choice.NextDialogue().SetText(name, Copy.Get("guide_accept", name)).SetEndAction(Dismiss);
            line.AddChoice(DirectoryMaster.Item("junk", true), "no choice", Copy.Get("guide_effects"), choice,
                () => Accept(regionId), () => Core.Enabled && Read().Status == 0);
        }
        internal static void Dismiss()
        { if (DialogUIManager.Instance != null) DialogUIManager.Instance.CurrentClientLeave(1f); }
        internal static void Accept(string regionId)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || !GuideBooking.ValidRegion(regionId) || Read().Status != 0) return;
            Write(new GuideBooking(regionId, 1));
            SaveReservation();
            ModLogger.Info("Georgio guide reserved: " + regionId);
        }
        private static void SaveReservation() { DeferredSave.Run("Georgio guide reservation"); }
    }
}
