using System;

namespace DumpingGroundMap
{
    internal static class GuideLootRules
    {
        internal static EffectiveTable Apply(Region region, EffectiveTable original, bool active)
        {
            if (!active || original.GuideBonus || !GuideBooking.ValidRegion(region.Id)) return original;
            double mass = 0f, junk = 0f;
            for (int i = 0; i < original.Count; ++i)
            {
                if (!original.ParticipatesInRegion(i)) continue;
                mass += original.Probs[i];
                if (original.IsJunk(i)) junk += original.Probs[i];
            }
            double denominator = mass - junk + junk * GuideBooking.JunkMultiplier;
            float[] probs = (float[])original.Probs.Clone();
            float[] values = new float[original.Count];
            float ev = 0f, junkChance = 0f;
            for (int i = 0; i < original.Count; ++i)
            {
                if (original.ParticipatesInRegion(i) && denominator > 0f)
                    probs[i] *= (float)(mass / denominator) * (original.IsJunk(i) ? GuideBooking.JunkMultiplier : 1f);
                if (original.IsJunk(i) && original.ParticipatesInRegion(i)) junkChance += probs[i];
                values[i] = original.ExpectedValueAt(i, region.Id);
            }
            original.LimitRegionalImports(probs);
            for (int i = 0; i < probs.Length; ++i) ev += probs[i] * values[i];
            // Keep weekly-event attribution independent from the guided-trip benefit.
            EffectiveTable baseline = original.WithoutRegionalEvent == null ? null
                : Apply(region, original.WithoutRegionalEvent, true);
            return new EffectiveTable(original.Items, probs, original.IsHigh, original.HighChance,
                junkChance, ev, original.HighStart, original.HighCount, region, original.JunkScale,
                baseline, original.RegionalEvent, values, original.ForeignStart, original.ForeignCount, true, original.ForeignPool, original.ImportCap);
        }
    }
}
