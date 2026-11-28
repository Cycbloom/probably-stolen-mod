using System;

namespace DumpingGroundMap
{
    /// <summary>Handed over during Georgio's visit, never at shutter opening.</summary>
    internal static class ScavengerMilestones
    {
        internal const string TokenId = "scav_token";
        internal const string LegacyTokenGivenKey = "scav_medal_given";
        internal static bool TokenGiven
        { get { return Core.Enabled && PlayerStore.HasInstance && ModHelper.GetModDataBool(Core.Id, LegacyTokenGivenKey, false); } }

        internal static bool TryGiveToken()
        {
            if (!Core.Enabled || !PlayerStore.HasInstance) return false;
            if (TokenGiven) return true;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.frontInvinvElement == null || !entry.frontInvinvElement.CanTakeAnything()) return false;
                PlayerStore store = PlayerStore.Instance;
                return MilestoneDelivery.Give<GameItem>(false, null,
                    () => DirectoryMaster.Item(TokenId, true),
                    item => store.TryAddDirectSellingItemToTable(item, true, false, true, 0),
                    items => store.RemoveItemFromStoreInventory(items),
                    () => ModHelper.SetModDataBool(Core.Id, LegacyTokenGivenKey, true));
            }
            catch (Exception error)
            {
                ModLogger.Warning("Georgio token handover pending: " + error.Message);
                return false;
            }
        }
    }
}
