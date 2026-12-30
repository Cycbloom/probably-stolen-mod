using System;
using System.Linq;

namespace DumpingGroundMap
{
    internal static class GeorgioMilestones
    {
        internal const string OfferDayKey = "georgio_milestone_offer_day";
        internal const string TokenVisitArrivedKey = "georgio_visit_100_arrived";
        internal static void Register()
        {
            foreach (MilestoneVisit visit in MilestoneVisits.All)
                StoreClientListDict.storeClientDict[visit.ClientId] = visit.Factory;
        }
        internal static void Unregister()
        {
            foreach (MilestoneVisit visit in MilestoneVisits.All)
            {
                Func<StoreClient> existing;
                if (StoreClientListDict.storeClientDict.TryGetValue(visit.ClientId, out existing) && existing == visit.Factory)
                    StoreClientListDict.storeClientDict.Remove(visit.ClientId);
            }
        }
        private static bool Done(MilestoneVisit visit)
        {
            return ModHelper.GetModDataBool(Core.Id, visit.ReceiptKey, false)
                && (!visit.HasGuide || GeorgioGuide.Read(visit.Threshold).Status != 0)
                && (visit.Threshold != 100 || (ScavengerMilestones.TokenGiven && ScavengerMilestones.NoteGiven));
        }
        private static bool Pending(StoreClient client)
        {
            if (client == null) return false;
            if (client.identifier == GeorgioGuide.ClientId) return GeorgioGuide.Read().Status == 0;
            MilestoneVisit visit = MilestoneVisits.For(client.identifier);
            return visit != null && !Done(visit);
        }
        internal static void Prioritize(StoreClientManager manager)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || manager == null) return;
            var queue = manager.GetClientStack();
            int index = queue.FindIndex(Pending);
            if (index <= 0) return;
            StoreClient visitor = queue[index];
            queue.RemoveAt(index); queue.Insert(0, visitor);
        }
        internal static void Queue(StoreClientManager manager)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || manager == null) return;
            try
            {
                if (manager.GetClientStack().Any(Pending)) { Prioritize(manager); return; }
                int today = ScavengerOuting.Today();
                // High-reputation saves catch up one episode a day, including the route choice.
                if (today < 1 || ModHelper.GetModDataInt(Core.Id, OfferDayKey, -1) == today
                    || ModHelper.GetModDataInt(Core.Id, GeorgioGuide.VisitDayKey, -1) == today) return;
                if (GeorgioGuide.Read().Status == 0)
                { GeorgioGuide.Queue(manager); return; }
                MilestoneVisit visit = MilestoneVisits.Next(Reputation.PerkPoints, Done);
                if (visit == null) return;
                StoreClient client = CreateClient(visit);
                manager.AddNextClient(client);
                if (!manager.GetClientStack().Contains(client)) return;
                ModHelper.SetModDataInt(Core.Id, OfferDayKey, today);
                ModLogger.Info("Georgio milestone queued first: tier=" + visit.Threshold + " day=" + today);
            }
            catch (Exception error) { ModLogger.Warning("Georgio milestone queue: " + error.Message); }
        }

        internal static StoreClient CreateClient(MilestoneVisit visit)
        {
            StoreClient client = GeorgioGuide.CreateVisitor(visit.ClientId);
            bool tokenOwned = ScavengerMilestones.TokenGiven;
            Dialogue line = client.mainDialogue;
            for (int i = 1; i <= 4; ++i)
            {
                line.SetText(client.displayName, visit.Text(i, client.displayName, tokenOwned));
                if (i < 4) line = line.NextDialogue();
            }
            if (visit.HasGuide && GeorgioGuide.Read(visit.Threshold).Status == 0)
            {
                string[] destinations = visit.Threshold == 40 ? new[] { "vehicles", "med" }
                    : new[] { "electronics", "weapons" };
                foreach (string regionId in destinations)
                    GeorgioGuide.AddChoice(line, client.displayName, regionId, visit.Threshold, () => Finish(visit));
            }
            else
            {
                Dialogue ack = new Dialogue().SetText("PLAYER", visit.Acknowledgement(tokenOwned));
                ack.NextDialogue().SetText(client.displayName, visit.Goodbye(client.displayName))
                    .SetEndAction(() => { Finish(visit); GeorgioGuide.Dismiss(); });
                line.AddChoice(DirectoryMaster.Item("junk", true), "no choice", "", ack, null, null);
            }
            client.CompleteClientCreation(false);
            return client;
        }

        internal static void Arrived(StoreClient client)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || client == null) return;
            MilestoneVisit visit = MilestoneVisits.For(client.identifier);
            if (visit == null || visit.Threshold != 100) return;
            ModHelper.SetModDataBool(Core.Id, TokenVisitArrivedKey, true);
            if (HandOverGift()) ModLogger.Info("Georgio gift handover confirmed: token and note");
            else ModLogger.Info("Georgio gift handover pending: retry during this or next visit");
        }
        internal static bool Finish(MilestoneVisit visit)
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || visit == null) return false;
            if (Done(visit)) return true;
            if (visit.HasGuide && GeorgioGuide.Read(visit.Threshold).Status == 0) return false;
            if (visit.Threshold == 100 && (!ModHelper.GetModDataBool(Core.Id, TokenVisitArrivedKey, false)
                || !HandOverGift())) return false;
            ModHelper.SetModDataBool(Core.Id, visit.ReceiptKey, true);
            SaveVisit();
            ModLogger.Info("Georgio milestone completed: tier=" + visit.Threshold);
            return true;
        }
        private static void SaveVisit() { DeferredSave.Run("Georgio milestone completed"); }
        // Keep the Unity inventory boundary separate from visit scheduling and receipts.
        private static bool HandOverGift() { return ScavengerMilestones.TryGiveGift(); }
    }
}
