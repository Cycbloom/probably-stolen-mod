using System;
using System.Collections.Generic;

namespace DumpingGroundMap
{
    internal static class LootCalculator
    {
        internal static EffectiveTable Build(Region region, LootSettings settings, bool perk80, float junkScale = 1f, int reputation = 0,
            ForeignLootTable foreign = null, int machineTier = 0)
        {
            RegionLootTable theme = region.Loot;
            RegionLootTable vanilla = ScavLoot.Vanilla;
            float specialty = ProbabilityMath.Clamp(settings.SpecialtyPercent, 0f, 100f) / 100f;

            // 1) 两张表各自归一化：非垃圾权重和记成 1，垃圾单独记成
            //    「每 1 份非垃圾权重对应多少垃圾权重」。专精就是这两张表
            //    之间的线性插值，垃圾也一起插。
            float vanillaNonJunk = 0f;
            for (int i = 0; i < vanilla.Count; ++i)
                if (vanilla.Items[i] != "junk") vanillaNonJunk += vanilla.Weights[i];
            float themeNonJunk = 0f;
            for (int i = 0; i < theme.Count; ++i)
                if (theme.Items[i] != "junk") themeNonJunk += theme.Weights[i];
            if (vanillaNonJunk <= 0f) vanillaNonJunk = 1f;
            if (themeNonJunk <= 0f) themeNonJunk = 1f;

            // 两张表的并集：主题表在前，原版表独有、主题表没有的物品补在后面。
            List<string> idList = new List<string>(theme.Items);
            for (int i = 0; i < vanilla.Count; ++i)
                if (theme.IndexOf(vanilla.Items[i]) < 0) idList.Add(vanilla.Items[i]);

            int count = idList.Count;
            string[] ids = idList.ToArray();
            int junkIndex = Array.IndexOf(ids, "junk");
            float[] weights = new float[count];
            // vanillaFraction[i]：这一槽有多大比例来自「非专精」分支（原版表那份）。
            // 声望倾斜对单个物品是整体缩放，不改变这个比例。
            float[] vanillaFraction = new float[count];
            float otherTotal = 0f;
            for (int i = 0; i < count; ++i)
            {
                if (i == junkIndex) continue;
                int themeIndex = theme.IndexOf(ids[i]);
                int vanillaIndex = vanilla.IndexOf(ids[i]);
                float themeWeight = themeIndex >= 0 ? theme.Weights[themeIndex] / themeNonJunk : 0f;
                float vanillaWeight = vanillaIndex >= 0 ? vanilla.Weights[vanillaIndex] / vanillaNonJunk : 0f;
                float vanillaBranch = (1f - specialty) * vanillaWeight;
                float weight = vanillaBranch + specialty * themeWeight;
                weights[i] = weight;
                vanillaFraction[i] = weight > 0f ? vanillaBranch / weight : 0f;
                otherTotal += weight;
            }

            // 2) 垃圾概率 = 插值后的垃圾占比 × 垃圾倍率。垃圾倍率是唯一能
            //    单独调垃圾多少的旋钮，专精插值不会把它清零。
            // Locked previews use the distribution available when that area opens.
            LootBalance.Apply(region, ids, weights, Math.Max(reputation, region.RequiredReputation), settings.RewardStep);
            float junkBase = LootBalance.JunkBase(region);
            float junkProb = ProbabilityMath.Clamp(junkBase * settings.JunkPercent / 100f, 0f, 0.995f);

            // 3) The 80-tier valuable share and 100-tier crate/keycard shares are
            //    carved out of the non-junk items only.
            float highChance = ProbabilityMath.Clamp((perk80 ? settings.HighPercent : 0f), 0f, 30f) / 100f;
            string crateId = LootCatalog.CrateFor(region.Id);
            string cardId = LootCatalog.CardFor(region.Id);
            SupplyEntry[] supplies = SupplyPool.For(region.Id);
            bool withCrate = crateId != null;
            bool withCard = cardId != null;
            bool supplyUnlocked = perk80 && reputation >= PerkCatalog.Perk100Threshold;
            float crateChance = withCrate && supplyUnlocked ? ProbabilityMath.Clamp(settings.CratePercent, 0f, 5f) / 100f : 0f;
            float cardChance = withCard && supplyUnlocked ? ProbabilityMath.Clamp(settings.KeycardPercent, 0f, 5f) / 100f : 0f;
            int[] machineWeights = highChance > 0f && machineTier > 0 ? RuinedMachineLoot.WeightsFor(region.Id) : null;
            int machineCount = machineWeights == null ? 0 : Math.Min(machineTier, machineWeights.Length);
            int machineWeight = 0;
            float reserved = highChance + crateChance + cardChance;
            if (reserved > 0.995f - junkProb)
            {
                float scale = reserved > 0f ? Math.Max(0f, 0.995f - junkProb) / reserved : 0f;
                highChance *= scale;
                crateChance *= scale;
                cardChance *= scale;
                reserved = highChance + crateChance + cardChance;
            }
            if (machineCount > 0)
            {
                // Keep the valuable premium over the ordinary item the roll replaces.
                float ordinaryValue = 0f;
                for (int i = 0; i < count; ++i)
                    ordinaryValue += weights[i] * LootCatalog.ExpectedValueOf(ids[i], region.Id);
                if (otherTotal > 0f) ordinaryValue /= otherTotal;

                float rareValue = 0f;
                float rareWeight = 0f;
                foreach (ValuableDefinition entry in LootCatalog.Valuables)
                {
                    float weight = entry.WeightFor(region.Id);
                    rareValue += weight * LootCatalog.ExpectedValueOf(entry.Id, region.Id);
                    rareWeight += weight;
                }
                float machineValue = 0f;
                for (int i = 0; i < machineCount; ++i)
                {
                    machineWeight += machineWeights[i];
                    machineValue += machineWeights[i] * LootCatalog.ValueOf(RuinedMachineLoot.ItemIds[i]);
                }
                float machinePremium = machineValue / machineWeight - ordinaryValue;
                float rarePremium = rareWeight > 0f ? rareValue / rareWeight - ordinaryValue : 0f;
                if (machinePremium > 0f && rarePremium > 0f)
                {
                    float available = Math.Max(0f, 0.995f - junkProb - crateChance - cardChance);
                    highChance = Math.Min(available, highChance * rarePremium / machinePremium);
                    reserved = highChance + crateChance + cardChance;
                }
                else machineCount = 0;
            }
            // Ordinary imports use the shared slice. Junk and valuables replace
            // part of their own pools, never taking a second ordinary slot.
            float cap = ProbabilityMath.Clamp(settings.ForeignPercent, 0f, Tuning.ForeignPercentMax) / 100f;
            float room = Math.Max(0f, 0.995f - reserved);
            int foreignCount = foreign != null && (cap > 0f || foreign.HasIntegrated)
                && foreign.NaturalShare > 0f ? foreign.Count : 0;
            ImportedShares shares = foreignCount > 0 ? new ImportedShares(foreign, cap, room, junkProb, junkBase,
                machineCount == 0 ? highChance : 0f) : null;
            float foreignChance = shares == null ? 0f : shares.Ordinary;

            // 普通槽扣掉外来份额之前的总量；外来份额在 3c 里按「非专精优先」
            // 从垃圾与普通槽里扣，扣完总量仍然是 1。
            if (otherTotal <= 0f) junkProb = Math.Max(0f, 1f - reserved);
            float normalProb = Math.Max(0f, 1f - junkProb - reserved);

            int highCount = LootCatalog.Valuables.Length;
            int specialCount = supplies.Length * 2;
            int foreignStart = count + highCount;

            string[] items = new string[count + highCount + foreignCount + specialCount];
            float[] probs = new float[count + highCount + foreignCount + specialCount];
            bool[] isHigh = new bool[count + highCount + foreignCount + specialCount];
            bool[] isJunk = new bool[count + highCount + foreignCount + specialCount];

            for (int i = 0; i < count; ++i)
            {
                items[i] = ids[i];
                if (i == junkIndex) probs[i] = junkProb;
                else probs[i] = otherTotal > 0f ? normalProb * (weights[i] / otherTotal) : 0f;
                isJunk[i] = i == junkIndex;
            }

            // 3c) 外来份额优先从「非专精」部分出：垃圾，加上普通物品里由原版表
            //     插值来的那一份；两者按各自占比等比压缩，专精物品最后才动。
            //     非专精不够时（例如专精 100% 且垃圾关闭）才从专精部分按比例扣。
            if (foreignCount > 0 && foreignChance > 0f)
            {
                float[] vanillaPart = new float[count];
                float[] specialtyPart = new float[count];
                float nonSpecialty = junkIndex >= 0 ? junkProb : 0f;
                float specialtyTotal = 0f;
                for (int i = 0; i < count; ++i)
                {
                    if (i == junkIndex) continue;
                    vanillaPart[i] = probs[i] * vanillaFraction[i];
                    specialtyPart[i] = probs[i] - vanillaPart[i];
                    nonSpecialty += vanillaPart[i];
                    specialtyTotal += specialtyPart[i];
                }
                float taken = Math.Min(foreignChance, nonSpecialty);
                if (taken > 0f && nonSpecialty > 0f)
                {
                    float scale = taken / nonSpecialty;
                    if (junkIndex >= 0) junkProb -= junkProb * scale;
                    for (int i = 0; i < count; ++i)
                    {
                        if (i == junkIndex) continue;
                        probs[i] -= vanillaPart[i] * scale;
                    }
                }
                float rest = foreignChance - taken;
                if (rest > 0f && specialtyTotal > 0f)
                {
                    float scale = Math.Min(1f, rest / specialtyTotal);
                    for (int i = 0; i < count; ++i)
                    {
                        if (i == junkIndex) continue;
                        probs[i] -= specialtyPart[i] * scale;
                    }
                }
                if (junkIndex >= 0) probs[junkIndex] = junkProb;
            }

            {
                float nativeHigh = highChance - (shares == null ? 0f : shares.Valuable);
                float highTotal = 0f;
                if (machineCount == 0)
                    for (int j = 0; j < highCount; ++j) highTotal += LootCatalog.Valuables[j].WeightFor(region.Id);
                if (highTotal <= 0f) highTotal = 1f;
                for (int j = 0; j < highCount; ++j)
                {
                    int slot = count + j;
                    items[slot] = j < machineCount ? RuinedMachineLoot.ItemIds[j] : LootCatalog.Valuables[j].Id;
                    probs[slot] = machineCount == 0 ? nativeHigh * LootCatalog.Valuables[j].WeightFor(region.Id) / highTotal
                        : j < machineCount ? highChance * machineWeights[j] / machineWeight : 0f;
                    isHigh[slot] = true;
                }
            }

            if (foreignCount > 0)
            {
                // The ordinary slice may already have consumed some generic junk.
                shares.LimitJunk(junkIndex >= 0 ? probs[junkIndex] : 0f);
                if (junkIndex >= 0) probs[junkIndex] -= shares.Junk;
                for (int j = 0; j < foreignCount; ++j)
                {
                    int slot = foreignStart + j;
                    items[slot] = foreign.Ids[j];
                    isHigh[slot] = foreign.Kinds[j] == GoodsKind.Valuable;
                    isJunk[slot] = foreign.Kinds[j] == GoodsKind.Junk;
                    probs[slot] = shares.Probability(foreign.Kinds[j], foreign.Weights[j]);
                }
                RegionalGoods.Boost(theme, foreign, items, probs, count, foreignStart, specialty, room - shares.Total);
            }

            int slotNext = foreignStart + foreignCount;
            int supplyTotal = 0;
            foreach (SupplyEntry entry in supplies) supplyTotal += entry.Weight;
            foreach (SupplyEntry entry in supplies)
            {
                float share = entry.Weight / (float)supplyTotal;
                items[slotNext] = entry.CrateId;
                probs[slotNext] = crateChance * share;
                ++slotNext;
                items[slotNext] = entry.CardId;
                probs[slotNext] = cardChance * share;
                ++slotNext;
            }

            // 4) Match the native event roll: scale only junk's weight, then
            // normalize the entire table, including valuables and crate/card slots.
            junkScale = ProbabilityMath.NormalizeJunkScale(junkScale);
            if (junkScale != 1f)
            {
                double total = 0d;
                for (int i = 0; i < probs.Length; ++i)
                {
                    if (isJunk[i]) probs[i] *= junkScale;
                    total += probs[i];
                }
                // Reducing junk can otherwise push generic drops above the configured ceiling.
                if (shares != null && shares.Generic > cap * total && cap < 1f)
                {
                    double adjusted = Math.Max(0d, total - shares.Generic) * cap / (1d - cap);
                    for (int i = 0; i < foreignCount; ++i)
                        if (foreign.Kinds[i] == GoodsKind.Generic)
                            probs[foreignStart + i] *= (float)(adjusted / shares.Generic);
                    total += adjusted - shares.Generic;
                }
                if (total > 0f)
                    for (int i = 0; i < probs.Length; ++i) probs[i] = (float)(probs[i] / total);
                highChance = total > 0f ? (float)(highChance / total) : 0f;
            }

            // 5) Expected value of one event-adjusted roll.
            float nativeValue = 0f;
            double importValue = 0d;
            for (int i = 0; i < items.Length; ++i)
            {
                float price = i >= foreignStart && i < foreignStart + foreignCount ? foreign.Prices[i - foreignStart] : 0f;
                if (price > 0f) importValue += (double)probs[i] * price;
                else nativeValue += probs[i] * LootCatalog.ExpectedValueOf(items[i], region.Id);
            }

            float finalJunk = 0f;
            for (int i = 0; i < probs.Length; ++i)
                if (isJunk[i]) finalJunk += probs[i];
            return new EffectiveTable(items, probs, isHigh, highChance, finalJunk, (float)(nativeValue + importValue),
                count, highCount, region, junkScale, null, null, null, foreignStart, foreignCount, false, foreign);
        }

    }
}
