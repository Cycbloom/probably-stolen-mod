using System;
using System.Collections.Generic;

namespace DumpingGroundMap
{
    internal static class RegionalGoods
    {
        internal const string Fox = "snack_expansion";
        private const string Kentucky = "deep_space_pawn";
        private const string Food = "packedFoodTable", Household = "householdTable";

        // Kentucky also puts unrelated art and valuables in householdTable.
        private static readonly HashSet<string> containers = new HashSet<string>(StringComparer.Ordinal)
        {
            "dsp_0473", "dsp_0505", "dsp_0506", "dsp_0507",
            "dsp_0508", "dsp_0509", "dsp_0510", "dsp_0511"
        };

        internal static bool Matches(LootEntry item, string table)
        {
            if (table == Food) return item.sourceModId == Fox || item.sourceModId == Kentucky;
            return table == Household && item.sourceModId == Kentucky && containers.Contains(item.id);
        }

        internal static int Category(RegionLootTable theme, ForeignLootTable pool, int index)
        {
            string source = pool == null ? null : pool.Sources[index];
            int category = source == Food ? theme.CategoryIndex("category_food")
                : source == Household ? theme.CategoryIndex("category_household") : -1;
            return category < 0 ? ForeignLoot.Category : category;
        }

        // Each matching regional slot shares a fraction of its probability with
        // imported peers. Fraction = specialty x imported peers' base probability.
        // Scale both categories together if the user's remaining cap is smaller.
        internal static void Boost(RegionLootTable theme, ForeignLootTable pool, string[] items,
            float[] probs, int ordinaryCount, int start, float specialty, float room)
        {
            if (specialty <= 0f || room <= 0f || theme.CategoryCount == 0) return;
            float[] imported = new float[theme.CategoryCount];
            float[] local = new float[theme.CategoryCount];
            for (int i = 0; i < pool.Count; ++i)
            {
                int c = Category(theme, pool, i);
                if (c >= 0) imported[c] += probs[start + i];
            }
            for (int i = 0; i < ordinaryCount; ++i)
            {
                int c = theme.CategoryOf(items[i]);
                if (c >= 0 && items[i] != "junk") local[c] += probs[i];
            }
            float demand = 0f;
            for (int c = 0; c < local.Length; ++c) demand += local[c] * imported[c];
            if (demand <= 0f) return;
            float factor = Math.Min(specialty, room / demand);
            for (int i = 0; i < ordinaryCount; ++i)
            {
                int c = theme.CategoryOf(items[i]);
                if (c >= 0 && items[i] != "junk") probs[i] *= 1f - factor * imported[c];
            }
            for (int i = 0; i < pool.Count; ++i)
            {
                int c = Category(theme, pool, i);
                if (c >= 0) probs[start + i] *= 1f + factor * local[c];
            }
        }
    }
}
