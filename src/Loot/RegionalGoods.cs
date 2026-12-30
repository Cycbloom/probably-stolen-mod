using System;
using System.Globalization;

namespace DumpingGroundMap
{
    internal enum GoodsKind { Other, Food, Household, Medicine, Electronics, Junk, Valuable, Generic }

    internal static class RegionalGoods
    {
        internal const int IntegratedCategory = -3;
        internal const string Fox = "snack_expansion";
        internal const string Kentucky = "deep_space_pawn";
        private const string Food = "packedFoodTable", Household = "householdTable";

        // Only accept the source mod's own entries. Never infer ownership from a translated name.
        internal static bool IsIntegrated(string modId)
        {
            return modId == Fox || modId == Kentucky;
        }

        internal static GoodsKind ClassifyKentucky(string id, string source, string[] tags)
        {
            // Keep the mod's dedicated rare roll independent of ordinary categories.
            if (source == "dsp_rareScav") return GoodsKind.Other;
            if (tags == null || tags.Length == 0) return Classify(id, source);
            if (Has(tags, "垃圾")) return GoodsKind.Junk;
            if (Has(tags, "文档")) return GoodsKind.Other;
            if (Has(tags, "储藏")) return GoodsKind.Household;
            if (Has(tags, "医疗品") || Has(tags, "麻醉品")) return GoodsKind.Medicine;
            if (Has(tags, "食物") || Has(tags, "加工食品") || Has(tags, "零食") || Has(tags, "饮料"))
                return GoodsKind.Food;
            if (Has(tags, "烟酒类") || Has(tags, "酒精")) return GoodsKind.Household;
            if (Has(tags, "电子产品") || Has(tags, "电子设备") || Has(tags, "电子件")) return GoodsKind.Electronics;
            if (Has(tags, "贵重品")) return GoodsKind.Valuable;

            bool art = Has(tags, "艺术品"), household = Has(tags, "日用品"), luxury = Has(tags, "奢侈品");
            // 1.01 has no electronics or currency tags. Restrict exceptions to
            // items whose original ambiguous tags still apply.
            if (art && luxury && id == "dsp_0453") return GoodsKind.Electronics;
            if (household && (id == "dsp_0457" || id == "dsp_0458" || id == "dsp_0459" || id == "dsp_0483"))
                return GoodsKind.Electronics;
            if (art && household && (id == "dsp_0411" || id == "dsp_0412")) return GoodsKind.Valuable;
            if (luxury && (art || !household)) return GoodsKind.Valuable;
            if (art || household) return GoodsKind.Household;
            return Classify(id, source);
        }

        private static bool Has(string[] tags, string tag) { return Array.IndexOf(tags, tag) >= 0; }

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
            // Compatibility fallback if Deep Space Pawn 1.01 definitions become unavailable.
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
