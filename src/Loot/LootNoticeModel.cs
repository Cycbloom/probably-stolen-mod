using System.Collections.Generic;

namespace DumpingGroundMap
{
    internal sealed class LootNoticeGroup
    {
        internal readonly int Category;
        internal readonly bool Valuable;
        internal readonly GoodsKind? SummaryKind;

        internal string SummaryKey
        {
            get
            {
                switch (SummaryKind)
                {
                    case GoodsKind.Food: return "category_food";
                    case GoodsKind.Household: return "category_household";
                    case GoodsKind.Medicine: return "category_medicine";
                    case GoodsKind.Electronics: return "category_electronics";
                    case GoodsKind.Junk: return "category_junk";
                    case GoodsKind.Valuable: return "lootnoticeview_integrated_valuables";
                    default: return "category_misc";
                }
            }
        }

        internal void Totals(EffectiveTable table, string regionId, out float chance, out float contribution)
        {
            double sum = 0d, value = 0d;
            foreach (int index in Slots)
            {
                sum += table.Probs[index];
                value += (double)table.Probs[index] * table.ExpectedValueAt(index, regionId);
            }
            chance = (float)sum;
            contribution = (float)value;
        }

        /// <summary>没有匹配区域分类的外来物品单列。</summary>
        internal readonly bool Foreign;

        internal readonly List<int> Slots = new List<int>();

        internal LootNoticeGroup(int category, bool valuable, bool foreign = false, GoodsKind? summaryKind = null)
        {
            SummaryKind = summaryKind;
            Category = category;
            Valuable = valuable;
            Foreign = foreign;
        }
    }

    /// <summary>Projects actual slots for display. Crates and cards have separate bonus rows.</summary>
    internal static class LootNoticeModel
    {
        internal static List<LootNoticeGroup> Groups(EffectiveTable table)
        {
            List<LootNoticeGroup> result = new List<LootNoticeGroup>();
            for (int i = 0; i < table.Count; ++i)
            {
                LootSlot slot = table.Slots[i];
                if (slot.Kind == LootKind.SupplyCrate || slot.Kind == LootKind.Keycard) continue;
                bool valuable = slot.Kind == LootKind.Valuable;
                bool foreign = slot.Kind == LootKind.Foreign && slot.Category == ForeignLoot.Category;
                GoodsKind? summary = null;
                if (table.IsImported(i) && table.ForeignPool != null)
                {
                    GoodsKind kind = table.ForeignPool.Kinds[i - table.ForeignStart];
                    if (kind != GoodsKind.Generic) summary = kind;
                }
                LootNoticeGroup group = result.Find(g => g.SummaryKind == summary
                    && g.Category == slot.Category && g.Valuable == valuable && g.Foreign == foreign);
                if (group == null)
                {
                    group = new LootNoticeGroup(slot.Category, valuable, foreign, summary);
                    result.Add(group);
                }
                group.Slots.Add(i);
            }
            return result;
        }
    }
}
