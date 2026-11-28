using System;
using System.Globalization;

namespace DumpingGroundMap
{
    /// <summary>One saved receipt, separate from milestone letters and native paid assistance.</summary>
    internal sealed class GuideBooking
    {
        internal const float JunkMultiplier = 0.7f;
        internal const float WoundMultiplier = 0.5f;
        internal readonly string RegionId;
        internal readonly int Status, Day; // 0 unclaimed, 1 reserved, 2 started, 3 completed

        internal GuideBooking(string regionId = "", int status = 0, int day = -1)
        { RegionId = regionId; Status = status; Day = day; }

        internal static bool ValidRegion(string id) { return id == "scrap" || id == "water"; }
        internal bool Applies(string regionId, int today)
        {
            return today >= 0 && ValidRegion(regionId) && RegionId == regionId
                && (Status == 1 || (Status == 2 && Day == today));
        }
        internal GuideBooking Begin(int today)
        { return Status == 1 && today >= 0 ? new GuideBooking(RegionId, 2, today) : this; }
        internal GuideBooking Finish()
        { return Status == 2 ? new GuideBooking(RegionId, 3, Day) : this; }
        internal static int Attempts(int original, bool applies)
        { return applies && original > 0 && original < int.MaxValue ? original + 1 : original; }
        internal static float WoundChance(float original, bool applies)
        { return applies ? original * WoundMultiplier : original; }

        internal string Encode()
        { return RegionId + ":" + Status + ":" + Day.ToString(CultureInfo.InvariantCulture); }
        internal static GuideBooking Parse(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return new GuideBooking();
            string[] parts = raw.Split(':');
            int status, day;
            if (parts.Length == 3 && ValidRegion(parts[0])
                && int.TryParse(parts[1], out status) && status >= 1 && status <= 3
                && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out day)
                && (status != 2 || day >= 0)) return new GuideBooking(parts[0], status, day);
            // An unknown future/corrupt receipt must never award another trip.
            return new GuideBooking("", 3);
        }
    }
}
