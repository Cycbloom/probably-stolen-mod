using System;
using System.Globalization;

namespace DumpingGroundMap
{
    /// <summary>One receipt per guide tier; separate from native paid assistance.</summary>
    internal sealed class GuideBooking
    {
        internal const float JunkMultiplier = 0.7f;
        internal const float WoundMultiplier = 0.5f;
        internal readonly string RegionId;
        internal readonly int Status, Day, Tier; // 0 unclaimed, 1 reserved, 2 started, 3 completed

        internal GuideBooking(string regionId = "", int status = 0, int day = -1, int tier = 20)
        { RegionId = regionId; Status = status; Day = day; Tier = tier; }

        internal static bool CanChoose(int tier, string id)
        {
            return tier == 20 ? id == "scrap" || id == "water"
                : tier == 40 ? id == "vehicles" || id == "med"
                : tier == 60 && (id == "electronics" || id == "weapons");
        }
        internal static bool ValidRegion(string id)
        { return CanChoose(20, id) || CanChoose(40, id) || CanChoose(60, id); }
        internal bool Applies(string regionId, int today)
        {
            return today >= 0 && CanChoose(Tier, regionId) && RegionId == regionId
                && (Status == 1 || (Status == 2 && Day == today));
        }
        internal GuideBooking Begin(int today)
        { return Status == 1 && today >= 0 ? new GuideBooking(RegionId, 2, today, Tier) : this; }
        internal GuideBooking Finish()
        { return Status == 2 ? new GuideBooking(RegionId, 3, Day, Tier) : this; }
        internal static int Attempts(int original, bool applies)
        { return applies && original > 0 && original < int.MaxValue ? original + 1 : original; }
        internal static float WoundChance(float original, bool applies)
        { return applies ? original * WoundMultiplier : original; }

        internal string Encode()
        { return RegionId + ":" + Status + ":" + Day.ToString(CultureInfo.InvariantCulture); }
        internal static GuideBooking Parse(string raw, int tier = 20)
        {
            if (string.IsNullOrEmpty(raw)) return new GuideBooking(tier: tier);
            string[] parts = raw.Split(':');
            int status, day;
            if (parts.Length == 3 && CanChoose(tier, parts[0])
                && int.TryParse(parts[1], out status) && status >= 1 && status <= 3
                && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out day)
                && (status != 2 || day >= 0)) return new GuideBooking(parts[0], status, day, tier);
            // An unknown future/corrupt receipt must never award another trip.
            return new GuideBooking("", 3, tier: tier);
        }
    }
}
