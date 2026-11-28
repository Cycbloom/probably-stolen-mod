using System;

namespace DumpingGroundMap
{
    /// <summary>Handed over during Georgio's visit, never at shutter opening.</summary>
    internal static class ScavengerMilestones
    {
        internal const string TokenId = "scav_token";
        internal const string LegacyTokenGivenKey = "scav_medal_given";
        internal const string NoteGivenKey = "scav_note_100_given";
        internal static bool TokenGiven
        { get { return Core.Enabled && PlayerStore.HasInstance && ModHelper.GetModDataBool(Core.Id, LegacyTokenGivenKey, false); } }
        internal static bool NoteGiven
        { get { return Core.Enabled && PlayerStore.HasInstance && ModHelper.GetModDataBool(Core.Id, NoteGivenKey, false); } }

        internal static bool TryGiveGift()
        {
            if (!Core.Enabled || !PlayerStore.HasInstance) return false;
            bool tokenGiven = TokenGiven, noteGiven = NoteGiven;
            if (tokenGiven && noteGiven) return true;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.frontInvinvElement == null || !entry.frontInvinvElement.CanTakeAnything()) return false;
                PlayerStore store = PlayerStore.Instance;
                return Give<GameItem>(tokenGiven, noteGiven,
                    () => DirectoryMaster.Item(TokenId, true),
                    () => PreBuiltItemHelper.CreateHandnote(Copy.Get("georgio_token_note_body"),
                        Copy.Get("georgio_token_note_title"), Copy.Get("georgio_token_note_author"), 1),
                    item => store.TryAddDirectSellingItemToTable(item, true, false, true, 0),
                    items => store.RemoveItemFromStoreInventory(items),
                    (token, note) => {
                        ModHelper.SetModDataBool(Core.Id, LegacyTokenGivenKey, token);
                        ModHelper.SetModDataBool(Core.Id, NoteGivenKey, note);
                    });
            }
            catch (Exception error)
            {
                ModLogger.Warning("Georgio gift handover pending: " + error.Message);
                return false;
            }
        }

        internal static bool Give<T>(bool tokenGiven, bool noteGiven, Func<T> createToken, Func<T> createNote,
            Func<T, bool> place, Action<System.Collections.Generic.List<T>> rollback,
            Action<bool, bool> setReceipt) where T : class
        {
            if (tokenGiven && noteGiven) return true;
            return MilestoneDelivery.Give(!tokenGiven && !noteGiven, createToken,
                noteGiven ? createToken : createNote, place, rollback,
                () => setReceipt(true, true), () => setReceipt(tokenGiven, noteGiven));
        }
    }
}
