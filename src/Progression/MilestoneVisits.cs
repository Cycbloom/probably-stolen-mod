using System;

namespace DumpingGroundMap
{
    internal sealed class MilestoneVisit
    {
        internal readonly int Threshold;
        internal readonly string ClientId, ReceiptKey;
        internal readonly Func<StoreClient> Factory;
        internal bool HasGuide { get { return Threshold == 40 || Threshold == 60; } }
        internal MilestoneVisit(int threshold)
        {
            Threshold = threshold;
            ClientId = Core.Id + ".georgio_milestone_" + threshold;
            ReceiptKey = "georgio_visit_" + threshold + "_done";
            Factory = () => GeorgioMilestones.CreateClient(this);
        }
        internal string Text(int line, string name, bool tokenGiven)
        {
            string key = Threshold == 100 && tokenGiven && line == 1 ? "visit_100_intro_kept"
                : Threshold == 100 && tokenGiven && line == 2 ? "visit_100_token_kept"
                : "visit_" + Threshold + "_line_" + line;
            return Copy.Get(key, name);
        }
        internal string Acknowledgement(bool tokenGiven)
        {
            return Copy.Get(Threshold == 100 && tokenGiven ? "visit_100_ack_kept"
                : HasGuide ? "visit_ack" : "visit_" + Threshold + "_ack");
        }
        internal string Goodbye(string name)
        { return Copy.Get(HasGuide ? "visit_goodbye" : "visit_" + Threshold + "_goodbye", name); }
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
