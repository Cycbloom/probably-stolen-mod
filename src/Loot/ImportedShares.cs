using System;

namespace DumpingGroundMap
{
    // Native weight is already a probability across all source tables. Split it
    // once and apply the user cap only to generic entries, without reallocating locked items to peers.
    internal sealed class ImportedShares
    {
        private readonly double genericWeight, ordinaryWeight, junkWeight, valuableWeight;
        internal readonly float Ordinary, Valuable, Generic;
        private readonly float integratedOrdinary;
        internal float Junk { get; private set; }
        internal float Total { get { return Ordinary + Junk + Valuable; } }

        internal ImportedShares(ForeignLootTable pool, float cap, float room, float junkChance, float junkBase, float highChance)
        {
            for (int i = 0; i < pool.Count; ++i)
            {
                switch (pool.Kinds[i])
                {
                    case GoodsKind.Generic: genericWeight += pool.Weights[i]; break;
                    case GoodsKind.Junk: junkWeight += pool.Weights[i]; break;
                    case GoodsKind.Valuable: valuableWeight += pool.Weights[i]; break;
                    default: ordinaryWeight += pool.Weights[i]; break;
                }
            }
            double weight = genericWeight + ordinaryWeight + junkWeight + valuableWeight;
            if (weight <= 0f) return;
            double unit = pool.NaturalShare / weight;
            // Preserve the source share at the default garbage and valuable rates.
            double junk = junkChance * Math.Min(1f, junkWeight * unit / junkBase);
            double high = highChance * Math.Min(1f, valuableWeight * unit / (Tuning.DefaultHighPercent / 100f));
            double ordinary = ordinaryWeight * unit;
            double generic = Math.Min(cap, genericWeight * unit);
            double requested = ordinary + junk + high + generic;
            if (requested <= 0f) return;
            double scale = Math.Min(1d, room / requested);
            integratedOrdinary = (float)(ordinary * scale);
            Generic = (float)(generic * scale);
            Ordinary = integratedOrdinary + Generic;
            Junk = (float)(junk * scale);
            Valuable = (float)(high * scale);
        }

        internal void LimitJunk(float available) { Junk = Math.Min(Junk, Math.Max(0f, available)); }

        internal float Probability(GoodsKind kind, float weight)
        {
            if (weight <= 0f) return 0f;
            if (kind == GoodsKind.Generic) return (float)(Generic * weight / genericWeight);
            if (kind == GoodsKind.Junk) return (float)(Junk * weight / junkWeight);
            if (kind == GoodsKind.Valuable) return (float)(Valuable * weight / valuableWeight);
            return (float)(integratedOrdinary * weight / ordinaryWeight);
        }
    }
}
