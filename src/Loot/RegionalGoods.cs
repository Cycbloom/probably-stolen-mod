using System;
using System.Globalization;

namespace DumpingGroundMap
{
    internal enum GoodsKind { Other, Food, Household, Medicine, Electronics, Junk, Valuable, Generic }

    internal static class RegionalGoods
    {
        internal const int IntegratedCategory = -3;
        internal const string Fox = "snack_expansion";
        private const string Kentucky = "deep_space_pawn";
        private const string Food = "packedFoodTable", Household = "householdTable";

        // Only accept the source mod's own entries. Never infer ownership from a translated name.
        internal static bool IsIntegrated(string modId)
        {
            return modId == Fox || modId == Kentucky;
        }

        internal static GoodsKind Classify(string id, string source)
        {
            // Only integrated entries carry a source table in the snapshot.
            if (string.IsNullOrEmpty(source)) return GoodsKind.Generic;
            if (source == "dumpingGroundMedical") return GoodsKind.Medicine;
            if (source == Food) return GoodsKind.Food;
            if (source == "junkTable") return GoodsKind.Junk;
            int key;
            if (source != Household) return GoodsKind.Other;
            if (id.Length != 8 || !id.StartsWith("dsp_", StringComparison.Ordinal)
                || !int.TryParse(id.Substring(4), NumberStyles.None, CultureInfo.InvariantCulture, out key))
                return GoodsKind.Household;
            // Deep Space Pawn 1.01. Its household table includes several unrelated item families.
            if (key == 360) return GoodsKind.Food; // milk
            if (key >= 385 && key <= 391) return GoodsKind.Medicine;
            // Digital watch, cameras, alarm clock.
            if (key == 453 || (key >= 457 && key <= 459) || key == 483) return GoodsKind.Electronics;
            // Cash, trophies, precious stones, bullion and mechanical watches.
            if (key == 411 || key == 412 || (key >= 432 && key <= 454)) return GoodsKind.Valuable;
            return GoodsKind.Household;
        }

        internal static int Category(RegionLootTable theme, ForeignLootTable pool, int index)
        {
            if (pool == null) return ForeignLoot.Category;
            int category;
            switch (pool.Kinds[index])
            {
                case GoodsKind.Food: category = theme.CategoryIndex("category_food"); break;
                case GoodsKind.Household: category = theme.CategoryIndex("category_household"); break;
                case GoodsKind.Electronics: category = theme.CategoryIndex("category_electronics"); break;
                case GoodsKind.Medicine:
                    category = theme.CategoryIndex("category_medicine");
                    if (category < 0) category = theme.CategoryIndex("category_medical");
                    break;
                case GoodsKind.Junk: category = theme.CategoryIndex("category_junk"); break;
                case GoodsKind.Generic: return ForeignLoot.Category;
                default: return IntegratedCategory;
            }
            return category < 0 ? IntegratedCategory : category;
        }

        // Each matching regional slot shares a fraction of its probability with
        // imported peers. Fraction = specialty x imported peers' base probability.
        // Keep the reserved slots and regional floor intact.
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
