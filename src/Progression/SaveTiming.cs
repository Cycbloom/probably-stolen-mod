namespace DumpingGroundMap
{
    internal static class SaveTiming
    {
        // Native save files omit the active client queue and current customer.
        // Saving OPEN would reload an open shop with no remaining customers.
        internal static bool Allows(PlayerStore.StoreState state)
        {
            return state == PlayerStore.StoreState.MORNING || state == PlayerStore.StoreState.CLOSED;
        }
    }
}
