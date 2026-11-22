using System;
using System.Collections.Generic;
using System.Globalization;

namespace DumpingGroundMap
{
    /// <summary>Only completed disposal operations charge for waste that actually left their inventory.</summary>
    internal static class NuclearWaste
    {
        internal const string ItemId = "nuclear_waste";
        internal const int BasePointsPerBarrel = 1;
        internal const string PendingNoteKey = "nuclear_waste_note_pending";

        internal static Dictionary<GameItem, int> GroundSnapshot(EmporiumEntry entry)
        { return Snapshot(entry.afterhourInventory); }

        internal static Dictionary<GameItem, int> CounterSnapshot(EmporiumEntry entry)
        { return Snapshot(entry.frontInvinvElement); }

        internal static Dictionary<GameItem, int> Snapshot(GraphNodeStorage root)
        {
            var result = new Dictionary<GameItem, int>();
            if (root == null) return result;
            return Collect(GraphUtils.FindAllChildrenType<GameItem>(root, null, null),
                item => item.identifier == ItemId, item => item.unitCount);
        }

        internal static Dictionary<T, int> Collect<T>(IEnumerable<T> items,
            Func<T, bool> isWaste, Func<T, int> units) where T : class
        {
            var result = new Dictionary<T, int>();
            foreach (T item in items)
                if (item != null && isWaste(item) && !result.ContainsKey(item))
                    result.Add(item, Math.Max(1, units(item)));
            return result;
        }

        internal static int Removed<T>(Dictionary<T, int> before, Dictionary<T, int> after) where T : class
        {
            long count = 0;
            if (before == null || after == null) return 0;
            foreach (var pair in before)
            {
                int remaining;
                after.TryGetValue(pair.Key, out remaining);
                count += Math.Max(0, pair.Value - remaining);
            }
            return (int)Math.Min(int.MaxValue, count);
        }

        internal static string WarningText(bool offer = false)
        {
            string difficulty;
            float multiplier = Reputation.ReadLossMultiplier(out difficulty);
            string perBarrel = (BasePointsPerBarrel * multiplier).ToString("0.##", CultureInfo.InvariantCulture);
            if (offer) return Copy.Get("nuclear_waste_offer_warning", perBarrel);
            return Copy.Get("nuclear_waste_warning", BasePointsPerBarrel,
                multiplier.ToString("0.##", CultureInfo.InvariantCulture),
                perBarrel);
        }

        internal static void Accepted<T>(Dictionary<T, int> before, Dictionary<T, int> after) where T : class
        {
            if (!Core.Enabled || Removed(after, before) <= 0) return;
            // A full counter must not silently lose the note or issue another set of barrels.
            ModHelper.SetModDataBool(Core.Id, PendingNoteKey, true);
            DeliverNote();
        }

        internal static void DeliverNote()
        {
            if (!Core.Enabled || !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            try
            {
                if (!ModHelper.GetModDataBool(Core.Id, PendingNoteKey, false)) return;
                bool delivered = MilestoneDelivery.Give<GameItem>(false, null,
                    () => PreBuiltItemHelper.CreateHandnote(WarningText(), Copy.Get("nuclear_waste_note_title"),
                        Copy.Get("nuclear_waste_note_author"), 1),
                    item => PlayerStore.Instance.TryAddDirectSellingItemToTable(item, true, false, true, 0),
                    items => PlayerStore.Instance.RemoveItemFromStoreInventory(items),
                    () => ModHelper.SetModDataBool(Core.Id, PendingNoteKey, false));
                if (delivered) ModLogger.Info("[nuclear-waste] disposal warning note delivered");
            }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] note pending: " + ex.Message); }
        }

        internal static void Disposed<T>(Dictionary<T, int> before, Dictionary<T, int> after, string source) where T : class
        {
            if (!Core.Enabled) return;
            int barrels = Removed(before, after);
            if (barrels <= 0) return;
            long removed = Reputation.Remove((long)barrels * BasePointsPerBarrel * Reputation.ValuePerPoint);
            ModLogger.Info("[nuclear-waste] disposal source=" + source + " barrels=" + barrels
                + " removedValue=" + removed + " total=" + Reputation.TotalValue);
            try
            {
                string message = Copy.Get("nuclear_waste_disposed", barrels,
                    (removed / (double)Reputation.ValuePerPoint).ToString("0.##", CultureInfo.InvariantCulture));
                Notify(message, source);
            }
            catch (Exception ex) { ModLogger.Warning("[nuclear-waste] notice unavailable: " + ex.Message); }
        }

        private static void Notify(string message, string source)
        {
            if (source == "trash" && PlayerStore.HasInstance) PlayerStore.Instance.nightLogs.Add(message);
            else if (EmporiumEntry.Instance != null) StoreUIManager.Instance.Notify(message, "default");
        }
    }
}
