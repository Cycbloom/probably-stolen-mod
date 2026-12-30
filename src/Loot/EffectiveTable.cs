using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace DumpingGroundMap
{
    /// <summary>
    /// One area's runtime distribution: final probabilities plus the derived
    /// expected value. Rebuilt whenever settings, unlocks or junk events change.
    /// </summary>
    internal sealed class EffectiveTable
    {
        internal readonly string[] Items;
        internal readonly float[] Probs;
        internal readonly bool[] IsHigh;
        internal readonly float HighChance;
        internal readonly float JunkChance;
        internal readonly float Ev;
        internal readonly float JunkScale;
        internal readonly LootSlot[] Slots;
        internal readonly EffectiveTable WithoutRegionalEvent;
        internal readonly RegionalEvent RegionalEvent;
        internal readonly bool GuideBonus;
        private readonly float[] eventValues;
        internal float EventEv { get { return WithoutRegionalEvent == null ? 0f : Math.Max(0f, Ev - WithoutRegionalEvent.Ev); } }

        /// <summary>
        /// 本体贵重品块的起始下标与件数，外来贵重品另由 IsHigh 标识。贵重品槽位可能和普通表里的
        /// id 重名（0.3.65 起 100–200 的几件两边都有），告示板靠这两个值区分。
        /// </summary>
        internal readonly int HighStart;
        internal readonly int HighCount;

        /// <summary>
        /// 外来条目（其它模组注入原版组的物品）在数组里的起点与件数；没有时
        /// ForeignStart 为 -1。它们排在贵重品之后、补给箱/钥匙卡之前。
        /// </summary>
        internal readonly int ForeignStart;
        internal readonly int ForeignCount;
        internal readonly ForeignLootTable ForeignPool;
        internal readonly float ImportCap;

        private readonly int[] order;

        internal EffectiveTable(string[] items, float[] probs, bool[] isHigh,
            float highChance, float junkChance, float ev, int highStart, int highCount, Region region, float junkScale = 1f,
            EffectiveTable withoutRegionalEvent = null, RegionalEvent regionalEvent = null, float[] values = null,
            int foreignStart = -1, int foreignCount = 0, bool guideBonus = false, ForeignLootTable foreignPool = null, float importCap = 1f)
        {
            Items = items;
            Probs = probs;
            IsHigh = isHigh;
            HighChance = highChance;
            JunkChance = junkChance;
            Ev = ev;
            JunkScale = junkScale;
            HighStart = highStart;
            HighCount = highCount;
            ForeignStart = foreignCount > 0 ? foreignStart : -1;
            ForeignCount = foreignCount > 0 ? foreignCount : 0;
            WithoutRegionalEvent = withoutRegionalEvent;
            RegionalEvent = regionalEvent;
            GuideBonus = guideBonus;
            ForeignPool = foreignPool;
            ImportCap = importCap;
            eventValues = values;
            Slots = new LootSlot[items.Length];
            int valuableEnd = highStart + highCount;
            int foreignEnd = ForeignStart >= 0 ? ForeignStart + ForeignCount : valuableEnd;
            for (int i = 0; i < items.Length; ++i)
            {
                LootKind kind;
                if (i < highStart) kind = LootKind.Ordinary;
                else if (i < valuableEnd || isHigh[i]) kind = LootKind.Valuable;
                else if (ForeignStart >= 0 && i >= ForeignStart && i < foreignEnd) kind = LootKind.Foreign;
                else kind = items[i].StartsWith("loot_crate_", StringComparison.Ordinal) ? LootKind.SupplyCrate : LootKind.Keycard;
                Slots[i] = new LootSlot(items[i], kind,
                    kind == LootKind.Ordinary ? region.Loot.CategoryOf(items[i])
                    : kind == LootKind.Foreign ? RegionalGoods.Category(region.Loot, foreignPool, i - ForeignStart) : -1);
            }

            order = new int[items.Length];
            for (int i = 0; i < order.Length; ++i) order[i] = i;
            Array.Sort(order, delegate(int a, int b)
            {
                int compare = probs[b].CompareTo(probs[a]);
                return compare != 0 ? compare : string.CompareOrdinal(items[a], items[b]);
            });
        }

        internal bool IsImported(int index)
        {
            return ForeignStart >= 0 && index >= ForeignStart && index < ForeignStart + ForeignCount;
        }

        internal bool IsJunk(int index)
        {
            return Items[index] == "junk" || (IsImported(index) && ForeignPool != null
                && ForeignPool.Kinds[index - ForeignStart] == GoodsKind.Junk);
        }

        internal bool ParticipatesInRegion(int index)
        {
            return Slots[index].Kind == LootKind.Ordinary
                || (Slots[index].Kind == LootKind.Foreign && (Slots[index].Category >= 0 || IsJunk(index)));
        }

        // Weekly and guided rolls can promote regional imports. Leave protected
        // slots untouched and return any overage to the ordinary non-junk slots.
        internal void LimitRegionalImports(float[] probabilities)
        {
            if (ForeignCount == 0 || ImportCap >= 1f) return;
            double total = 0d, adjustable = 0d, local = 0d;
            for (int i = ForeignStart; i < ForeignStart + ForeignCount; ++i)
            {
                total += probabilities[i];
                if (ParticipatesInRegion(i) && !IsJunk(i)) adjustable += probabilities[i];
            }
            if (total <= ImportCap || adjustable <= 0d) return;
            for (int i = 0; i < HighStart; ++i)
                if (!IsJunk(i)) local += probabilities[i];
            if (local <= 0d) return;
            double excess = Math.Min(adjustable, total - ImportCap);
            for (int i = 0; i < HighStart; ++i)
                if (!IsJunk(i)) probabilities[i] *= (float)(1d + excess / local);
            for (int i = ForeignStart; i < ForeignStart + ForeignCount; ++i)
                if (ParticipatesInRegion(i) && !IsJunk(i)) probabilities[i] *= (float)(1d - excess / adjustable);
        }

        internal int Count { get { return Items.Length; } }

        /// <summary>补给箱/钥匙卡在数组里的起点：外来块之后。</summary>
        internal int SpecialStart
        {
            get { return ForeignStart >= 0 ? ForeignStart + ForeignCount : HighStart + HighCount; }
        }
        internal float ExpectedValueAt(int i, string regionId)
        {
            return eventValues == null ? LootCatalog.ExpectedValueOf(Items[i], regionId) : eventValues[i];
        }
        internal int IndexAt(int i) { return order[i]; }
        internal float ProbabilityAt(int i) { return Probs[order[i]]; }
        internal string ItemAt(int i) { return Items[order[i]]; }

        internal int PickIndex()
        {
            return PickIndex(UnityEngine.Random.value);
        }

        internal int PickIndex(float sample)
        {
            double sum = 0d;
            for (int i = 0; i < Items.Length; ++i)
            {
                if (Probs[i] <= 0f) continue;
                sum += Probs[i];
            }
            if (sum <= 0f) return -1;

            double roll = ProbabilityMath.Clamp(sample, 0f, 1f) * sum;
            int last = -1;
            for (int i = 0; i < Items.Length; ++i)
            {
                if (Probs[i] <= 0f) continue;
                last = i;
                roll -= Probs[i];
                if (roll < 0f) return i;
            }
            return last;
        }

        /// <summary>
        /// 技能额外抽取只出普通物品：排除贵重品、补给箱与钥匙卡，
        /// 其余（普通 + 外来条目）按原权重重新归一化。基础抽取仍走 PickIndex。
        /// </summary>
        internal int PickOrdinaryIndex()
        {
            return PickOrdinaryIndex(UnityEngine.Random.value);
        }

        internal int PickOrdinaryIndex(float sample)
        {
            double sum = 0d;
            for (int i = 0; i < Items.Length; ++i)
            {
                if (!CountsAsOrdinary(i)) continue;
                sum += Probs[i];
            }
            if (sum <= 0f) return -1;

            double roll = ProbabilityMath.Clamp(sample, 0f, 1f) * sum;
            int last = -1;
            for (int i = 0; i < Items.Length; ++i)
            {
                if (!CountsAsOrdinary(i)) continue;
                last = i;
                roll -= Probs[i];
                if (roll < 0f) return i;
            }
            return last;
        }

        private bool CountsAsOrdinary(int i)
        {
            if (Probs[i] <= 0f) return false;
            return Slots[i].Kind == LootKind.Ordinary || Slots[i].Kind == LootKind.Foreign;
        }

        /// <summary>外来条目生成失败时的兜底：概率最高的普通（非垃圾）槽。</summary>
        internal int FallbackOrdinaryIndex()
        {
            int best = -1;
            float bestProb = 0f;
            for (int i = 0; i < Items.Length; ++i)
            {
                if (Slots[i].Kind != LootKind.Ordinary || Items[i] == "junk" || Probs[i] <= 0f) continue;
                if (best < 0 || Probs[i] > bestProb)
                {
                    best = i;
                    bestProb = Probs[i];
                }
            }
            return best;
        }

        internal float ProbabilityOf(LootKind kind)
        {
            double result = 0d;
            for (int i = 0; i < Count; ++i)
                if (Slots[i].Kind == kind) result += Probs[i];
            return (float)result;
        }
    }
}
