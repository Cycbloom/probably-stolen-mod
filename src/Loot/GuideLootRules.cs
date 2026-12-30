using System;

namespace DumpingGroundMap
{
    internal static class GuideLootRules
    {
        internal static EffectiveTable Apply(Region region, EffectiveTable original, bool active)
        {
            if (!active || original.GuideBonus || !GuideBooking.ValidRegion(region.Id)) return original;
            float mass = 0f, junk = 0f;
            for (int i = 0; i < original.Count; ++i)
            {
                if (original.Slots[i].Kind != LootKind.Ordinary) continue;
                mass += original.Probs[i];
                if (original.Items[i] == "junk") junk += original.Probs[i];
            }
            float denominator = mass - junk + junk * GuideBooking.JunkMultiplier;
            float[] probs = (float[])original.Probs.Clone();
            float[] values = new float[original.Count];
            float ev = 0f, junkChance = 0f;
            for (int i = 0; i < original.Count; ++i)
            {
                if (original.Slots[i].Kind == LootKind.Ordinary && denominator > 0f)
                    probs[i] *= mass / denominator * (original.Items[i] == "junk" ? GuideBooking.JunkMultiplier : 1f);
                if (original.Items[i] == "junk" && original.Slots[i].Kind == LootKind.Ordinary) junkChance += probs[i];
                values[i] = original.ExpectedValueAt(i, region.Id);
                ev += probs[i] * values[i];
            }
            // Keep weekly-event attribution independent from the guided-trip benefit.
            EffectiveTable baseline = original.WithoutRegionalEvent == null ? null
                : Apply(region, original.WithoutRegionalEvent, true);
            return new EffectiveTable(original.Items, probs, original.IsHigh, original.HighChance,
                junkChance, ev, original.HighStart, original.HighCount, region, original.JunkScale,
                baseline, original.RegionalEvent, values, original.ForeignStart, original.ForeignCount, true, original.ForeignPool);
        }
    }
}
