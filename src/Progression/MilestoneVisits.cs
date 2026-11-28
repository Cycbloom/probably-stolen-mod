using System;

namespace DumpingGroundMap
{
    internal sealed class MilestoneVisit
    {
        internal readonly int Threshold;
        internal readonly string ClientId, ReceiptKey;
        internal readonly Func<StoreClient> Factory;
        internal MilestoneVisit(int threshold)
        {
            Threshold = threshold;
            ClientId = Core.Id + ".georgio_milestone_" + threshold;
            ReceiptKey = "georgio_visit_" + threshold + "_done";
            Factory = () => GeorgioMilestones.CreateClient(this);
        }
        internal string Text(int line, string name, bool tokenGiven)
        {
            string key = Threshold == 100 && line == 2 && tokenGiven ? "visit_100_token_kept"
                : "visit_" + Threshold + "_line_" + line;
            return Copy.Get(key, name);
        }
    }

    internal static class MilestoneVisits
    {
        internal static readonly MilestoneVisit[] All = {
            new MilestoneVisit(40), new MilestoneVisit(60), new MilestoneVisit(80), new MilestoneVisit(100)
        };
        internal static MilestoneVisit Next(int points, Func<MilestoneVisit, bool> completed)
        {
            foreach (MilestoneVisit visit in All)
                if (points >= visit.Threshold && !completed(visit)) return visit;
            return null;
        }
        internal static MilestoneVisit For(string clientId)
        { return Array.Find(All, visit => visit.ClientId == clientId); }
    }
}
