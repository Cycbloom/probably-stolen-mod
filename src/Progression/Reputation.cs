using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DumpingGroundMap
{
    /// <summary>
    /// 声望。按拾荒所得价值计算新增点数，可选分档折算，上限 200。
    /// 难度会乘在本次所得价值上，倍率直接读游戏的
    /// Difficulty.Rules.reputationGainMultiplier（原生 Difficulty.Vanilla 里
    /// cozy 1.5 / normal 1 / hard 0.75 / challenge 0.5）。
    /// 按存档隔离：只写 PlayerStore.modData（ModHelper.Get/SetModDataInt），
    /// 随存档本体保存。rep_total_value 沿用百分之一点声望的存档单位。
    ///
    /// 调试项的特殊路径（0.3.35）：
    /// - 改设置时没有存档（主菜单只有这里能打开模组设置）：不能碰
    ///   PlayerStore.Instance——getter 会新建 PlayerStore，构造函数里的
    ///   GameGridInventory/TreeNodeRender 需要 Emporium 场景，在主菜单必抛
    ///   NullReferenceException。改为写进本模组自己的 ModData 目录（PendingDebugPoints），
    ///   等下一次读档/新档应用一次。
    /// - 有存档时立即调用原生 PlayerStore.SaveGame() 落盘，不等日终。
    /// 两条路径都不直接碰文件系统：一条走原生保存，一条走 ModHelper 的 ModDataFile 辅助方法。
    /// </summary>
    internal static class Reputation
    {
        internal const long ValuePerPoint = 100L;
        internal const int MaxPoints = 200;
        private const long MaxValue = MaxPoints * ValuePerPoint;
        internal const string DataKey = "rep_total_value";
        internal const string RegionPeakKey = "rep_region_peak";
        // Each pair gives the upper reputation boundary and the default cost per point.
        private static readonly int[,] GainTiers =
        {
            { 20, 80 }, { 40, 90 }, { 60, 100 }, { 80, 120 }, { 100, 160 }, { MaxPoints, 200 }
        };
        internal static string CostPreview(int baseCost)
        {
            var rows = new List<string>();
            int lower = 0;
            for (int tier = 0; tier < GainTiers.GetLength(0); tier++)
            {
                int upper = GainTiers[tier, 0];
                decimal cost = (decimal)baseCost * GainTiers[tier, 1] / 100m;
                rows.Add(lower + "–" + (upper - 1) + "     " + cost.ToString("0.##"));
                lower = upper;
            }
            return string.Join("\n", rows.ToArray());
        }

        private static int protectedRegionPoints;
        internal static int RegionPoints { get { return Math.Max(PerkPoints, protectedRegionPoints); } }

        /// <summary>客人卡上的来访原因（原生字段只能填类型/物品名，这里在 UI 侧改写）。</summary>
        internal static string Perk20Reason
        {
            get
            {
                return Copy.Get("reputation_drawn_by_a_0_s_reputation", Copy.Get(PerkCatalog.Perk20NameKey));
            }
        }

        private static long totalValue;
        private static string loadedStore;
        private static bool multiplierWarned;

        // 仅用于解锁与福利。存档、历史最高开放区域和灯牌倍率始终读取真实声望。
        internal static int PerkPoints
        {
            get { return Tuning.IgnoreReputationRequirements ? Math.Max(Points, PerkCatalog.Perk100Threshold) : Points; }
        }

        internal static int Points { get { return (int)(totalValue / ValuePerPoint); } }

        internal static void ResetSession()
        {
            loadedStore = null;
            totalValue = 0L;
            protectedRegionPoints = 0;
            ScavengerPerkPatch.ResetCache();
        }

        /// <summary>新开一局：新的 PlayerStore.modData 是空字典，读到 0，自然归零。</summary>
        internal static void NewGame(string saveName)
        {
            loadedStore = StoreKey();
            totalValue = 0L;
            protectedRegionPoints = 0;
            ScavengerPerkPatch.ResetCache();
            ModLogger.Info("reputation reset for new game");
        }

        /// <summary>
        /// 存档加载完成后无条件重读一次。
        ///
        /// 不能用「runID 没变就跳过」：同一局里读回关店前的自动存档时 runID 不变，
        /// 但 modData 里是旧值，跳过就会让内存里的静态值保留读档后的较新数值
        /// （Shutter Autosave 这类快照存档会踩到）。每次都用存档里的值覆盖。
        /// </summary>
        internal static void Reload()
        {
            string store = StoreKey();
            if (store == null)
            {
                ModLogger.Warning("reputation load skipped: no PlayerStore");
                return;
            }
            long previous = totalValue;
            loadedStore = store;
            totalValue = LoadTotal();
            protectedRegionPoints = StoredRegionPeak();
            ScavengerPerkPatch.ResetCache();
            ModLogger.Info("reputation load: id=" + Core.Id + " key=" + DataKey
                + " store=" + store + " value=" + totalValue + " points=" + Points
                + " previous=" + previous);
            // 主菜单改的调试值在这里补上，并立即存档，避免下次重启又丢。
            ApplyPendingDebugPoints(true);
        }

        /// <summary>累计声望的存档值，单位为百分之一点。</summary>
        internal static long TotalValue { get { return totalValue; } }

        /// <summary>未取整的声望点数，用于两位小数显示。</summary>
        internal static float ExactPoints { get { return totalValue / (float)ValuePerPoint; } }

        /// <summary>
        /// 难度倍率：直接读游戏自己的 Difficulty.Rules.reputationGainMultiplier。
        /// 原生 Difficulty.Vanilla() 定义 cozy 1.5 / normal 1 / hard 0.75 / challenge 0.5，
        /// 原生 StoreReputation.ModReputation 也是用它乘正声望增量；这里复用同一条来源，
        /// 游戏以后调数值会自动跟着走。取不到（无存档 / mod 难度没配 rules / 非正数）时
        /// 退化成 1，行为与不装本 mod 一致。
        /// </summary>
        internal static float ReadGainMultiplier(out string difficultyId)
        {
            difficultyId = "?";
            try
            {
                // Difficulty.Rules → Difficulty.Current → PlayerStore.Instance；
                // 无存档时 get_Instance 会新建 PlayerStore 并在主菜单抛异常，先挡住。
                if (!PlayerStore.HasInstance) return 1f;
                Difficulty current = Difficulty.Current;
                if (current != null) difficultyId = current.id;
                DifficultyRules rules = Difficulty.Rules;
                if (rules == null) return 1f;
                float multiplier = rules.reputationGainMultiplier;
                return multiplier > 0f ? multiplier : 1f;
            }
            catch (Exception ex)
            {
                if (!multiplierWarned)
                {
                    multiplierWarned = true;
                    ModLogger.Warning("difficulty multiplier unavailable: "
                        + Describe(ex));
                }
                return 1f;
            }
        }

        /// <summary>把本次所得折算为既有存档单位（百分之一点声望），再四舍五入。</summary>
        private static long ScaleByTier(long value, float multiplier, int baseCost, long current)
        {
            double budget = value * (double)multiplier * ValuePerPoint
                * Tuning.DefaultReputationValuePerPoint / baseCost;
            long start = current;
            for (int tier = 0; tier < GainTiers.GetLength(0); tier++)
            {
                long boundary = GainTiers[tier, 0] * ValuePerPoint;
                if (current >= boundary) continue;

                int cost = GainTiers[tier, 1];
                long remaining = boundary - current;
                double costToBoundary = remaining * cost;
                if (budget < costToBoundary)
                    return current - start + (long)Math.Round(budget / cost, MidpointRounding.AwayFromZero);

                budget -= costToBoundary;
                current = boundary;
            }
            return current - start;
        }

        /// <summary>
        /// 按固定成本或声望档位结算拾荒所得。设置和难度只影响新增声望。
        /// 返回实际入账的百分之一点数，供飘字与日志使用。
        /// </summary>
        internal static long Add(long value)
        {
            if (value <= 0L) return 0L;
            string store = StoreKey();
            if (store == null)
            {
                ModLogger.Warning("scavenge: reputation add skipped, no PlayerStore (value="
                    + value + ")");
                return 0L;
            }
            if (store != loadedStore)
            {
                loadedStore = store;
                totalValue = LoadTotal();
                protectedRegionPoints = StoredRegionPeak();
            }
            if (totalValue >= MaxValue) return 0L;

            string difficultyId;
            float multiplier = ReadGainMultiplier(out difficultyId);
            int baseCost = Tuning.ReputationValuePerPoint;
            long scaled;
            if (Tuning.ReputationCurveEnabled)
            {
                scaled = ScaleByTier(value, multiplier, baseCost, totalValue);
            }
            else
            {
                double adjusted = value * (double)multiplier * (ValuePerPoint / (double)baseCost);
                scaled = (long)Math.Round(Math.Min(adjusted, MaxValue - totalValue), MidpointRounding.AwayFromZero);
            }
            if (scaled <= 0L) return 0L;
            int before = RegionPoints;
            long previous = totalValue;
            totalValue = WriteStored(totalValue + scaled);
            long gained = totalValue - previous;
            SoundFeedback.ReputationGained(before, RegionPoints);
            if (multiplier != 1f || baseCost != Tuning.DefaultReputationValuePerPoint)
            {
                ModLogger.Info("reputation: difficulty=" + difficultyId
                    + " multiplier=" + multiplier.ToString("0.###", CultureInfo.InvariantCulture)
                    + " base_cost=" + baseCost
                    + " value=" + value + " -> " + gained);
            }
            return gained;
        }

        /// <summary>
        /// 调试用：把声望直接设成给定点数。只写同一个 rep_total_value 键，
        /// 内存态立即同步，返回实际写入的累计价值。
        /// 没有存档时什么都不做（绝不碰 PlayerStore.Instance），由调用方排队。
        /// </summary>
        internal static long SetPoints(float points)
        {
            if (points < 0f) points = 0f;
            long value = ToStored(points);
            if (!HasStore)
            {
                ModLogger.Warning("debug: set points skipped, no save loaded");
                return 0L;
            }
            loadedStore = StoreKey();
            protectedRegionPoints = StoredRegionPeak();
            totalValue = WriteStored(value);
            return totalValue;
        }

        /// <summary>是否有已加载的存档。PlayerStore.Instance 在无存档时会新建并抛异常。</summary>
        internal static bool HasStore { get { return PlayerStore.HasInstance; } }

        /// <summary>
        /// 设置窗口改动的统一入口。
        ///
        /// 只有「有存档 + Emporium 场景已加载」时才直接写内存并立即调原生 SaveGame；
        /// 其它情况（主菜单 EmporiumMenu、读档过程中）一律排队，等下次读档/新档应用。
        ///
        /// 0.3.43 的 bug：只判断了 PlayerStore.HasInstance。回到主菜单后 PlayerStore
        /// 对象仍在内存里（HasInstance 为 true），但 EmporiumEntry 已销毁，
        /// PlayerStore.SaveGame() 第一步就解引用 EmporiumEntry.Instance 而失败；
        /// 值只留在内存，紧接着读档又被存档里的旧值覆盖，看起来就是「没生效」。
        /// </summary>
        internal static void ApplyDebugPoints(float points)
        {
            if (points < 0f) points = 0f;
            if (!HasStore || EmporiumEntry.Instance == null)
            {
                string why = HasStore ? "Emporium not loaded" : "no save loaded";
                ModLogger.Info("debug: " + why + ", applying on next load");
                QueueDebugPoints(points, why);
                return;
            }
            long stored = SetPoints(points);
            ModLogger.Info("debug: reputation set to "
                + points.ToString("0.##", CultureInfo.InvariantCulture)
                + " points (value=" + stored + ")");
            // 不等日终：用原生保存入口落盘（延后一帧，避开场景初始化），否则强退就丢。
            DeferredSave.Run("debug");
        }

        /// <summary>
        /// 主菜单/无法立即存档时改调试点数：先写进本模组的 ModData 交接文件，
        /// 下次读档/新档时应用一次。why 只用于日志。
        /// </summary>
        internal static bool QueueDebugPoints(float points, string why, bool bindToCurrentRun = false)
        {
            PendingDebugPoints.Record record = PendingDebugPoints.Empty();
            record.Pending = true;
            record.Points = points;
            try
            {
                PlayerStore owner = bindToCurrentRun && PlayerStore.HasInstance ? PlayerStore.Instance : null;
                record.Run = owner == null ? "" : owner.runID ?? "";
                record.Slot = owner == null ? -1 : owner.saveSlotId;
            }
            catch (Exception ex)
            {
                ModLogger.Warning("debug: could not read current run: " + ex.Message);
            }
            if (!PendingDebugPoints.Write(record)) return false;
            ModLogger.Info("debug: queued "
                + points.ToString("0.##", CultureInfo.InvariantCulture)
                + " points for next load (" + why + ")");
            return true;
        }

        internal static void ClearPendingDebugPoints()
        {
            PendingDebugPoints.Clear();
        }

        /// <summary>
        /// 把排队的调试点数应用一次。读档时 saveNow=true（立刻落盘），
        /// 新档时 false——新档的 InitialSave 由原生 EmporiumEntry.Start 负责，
        /// 那里 PlayerStore 还没初始化完，我们自己调 SaveGame 不安全。
        /// </summary>
        internal static void ApplyPendingDebugPoints(bool saveNow)
        {
            PendingDebugPoints.Record record;
            if (!PendingDebugPoints.TryRead(out record) || !record.Pending) return;
            if (!HasStore)
            {
                ModLogger.Warning("debug: pending points kept, no PlayerStore yet");
                return;
            }
            PlayerStore current = PlayerStore.Instance;
            if (record.Slot >= 0 && ((current.runID ?? "") != record.Run || current.saveSlotId != record.Slot))
                return;
            ClearPendingDebugPoints();
            loadedStore = StoreKey();
            totalValue = WriteStored(ToStored(record.Points));
            ModLogger.Info("debug: applied queued "
                + record.Points.ToString("0.##", CultureInfo.InvariantCulture)
                + " points (value=" + totalValue + " saveNow=" + (saveNow ? "yes" : "no") + ")");
            if (saveNow) DeferredSave.Run("queued");
        }

        /// <summary>
        /// 只在开店前或关店后调用原生保存；营业中留待正常保存，避免丢失未序列化的来客队列。
        /// </summary>
        internal static bool SaveNow(string reason)
        {
            try
            {
                PlayerStore store = PlayerStore.HasInstance ? PlayerStore.Instance : null;
                // Recheck here as a deferred request may cross the shutter-opening frame.
                if (store != null && !SaveTiming.Allows(store.storeState))
                {
                    ModLogger.Info("save deferred (" + reason + "): shop is open; waiting for native save");
                    return false;
                }
                if (!Core.Enabled || EmporiumEntry.Instance == null || store == null)
                {
                    ModLogger.Warning("save now (" + reason + "): no PlayerStore");
                    return false;
                }
                store.SaveGame();
                ModLogger.Info("save now (" + reason + "): slot="
                    + store.saveSlotId + " day=" + StoreStation.GetDayCounter()
                    + " value=" + totalValue + " points=" + Points);
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warning("save now (" + reason + ") failed: " + Describe(ex));
                // 落盘失败时不能把值留在内存里等下次读档被覆盖：排队，读档时再应用。
                // 只有调试项会走到这里（"debug" 直接改、"queued" 应用排队值时补存），
                // 两条都该保住这个值。
                float points = ExactPoints;
                QueueDebugPoints(points, "save failed: " + reason, true);
                ModLogger.Warning("debug: save failed, "
                    + points.ToString("0.##", CultureInfo.InvariantCulture)
                    + " points queued for next load");
                return false;
            }
        }

        /// <summary>异常类型 + 消息。消息为空时至少能看出是哪一类异常。</summary>
        private static string Describe(Exception ex)
        {
            if (ex == null) return "(null)";
            string text = ex.GetType().Name;
            if (!string.IsNullOrEmpty(ex.Message)) text += ": " + ex.Message;
            return text;
        }

        private static long ToStored(float points)
        {
            if (!(points > 0f)) return 0L;
            return (long)Math.Round(Math.Min(points, MaxPoints) * (double)ValuePerPoint);
        }

        private static string StoreKey()
        {
            // 必须先看 HasInstance：get_Instance 在无存档时会新建 PlayerStore，
            // 构造函数依赖 Emporium 场景，在主菜单调用会抛 NullReferenceException。
            if (!PlayerStore.HasInstance) return null;
            PlayerStore store = PlayerStore.Instance;
            if (store == null) return null;
            if (!string.IsNullOrEmpty(store.runID)) return store.runID;
            // 理论上不会走到这里；真拿不到 runID 时退化成按槽位区分，仅用于日志。
            return "slot_" + store.saveSlotId.ToString(CultureInfo.InvariantCulture);
        }

        private static long StoredValue()
        {
            try
            {
                int stored = ModHelper.GetModDataInt(Core.Id, DataKey, 0);
                return stored < 0 ? 0L : stored;
            }
            catch (Exception ex)
            {
                ModLogger.Warning("could not read reputation mod data: " + ex.Message);
                return 0L;
            }
        }

        private static long LoadTotal()
        {
            long stored = StoredValue();
            // Normalize modData so the next native save persists the cap.
            return stored > MaxValue ? WriteStored(MaxValue) : stored;
        }

        private static int StoredRegionPeak()
        {
            try { return Math.Max(0, ModHelper.GetModDataInt(Core.Id, RegionPeakKey, 0)); }
            catch (Exception ex)
            {
                ModLogger.Warning("could not read protected area unlocks: " + ex.Message);
                return 0;
            }
        }

        internal static float ReadLossMultiplier(out string difficultyId)
        {
            difficultyId = "?";
            if (!PlayerStore.HasInstance) return 1f;
            try
            {
                Difficulty current = Difficulty.Current;
                if (current != null) difficultyId = current.id;
                DifficultyRules rules = Difficulty.Rules;
                float multiplier = rules == null ? 1f : rules.reputationLossMultiplier;
                return multiplier >= 0f && !float.IsInfinity(multiplier) && !float.IsNaN(multiplier) ? multiplier : 1f;
            }
            catch (Exception ex)
            {
                ModLogger.Warning("[nuclear-waste] difficulty loss multiplier unavailable: " + ex.Message);
                return 1f;
            }
        }

        /// <summary>Loss uses the native loss multiplier once; completed area unlocks survive the penalty.</summary>
        internal static long Remove(long value)
        {
            if (!Core.Enabled || value <= 0L) return 0L;
            string store = StoreKey();
            if (store == null) return 0L;
            if (store != loadedStore)
            {
                loadedStore = store;
                totalValue = LoadTotal();
                protectedRegionPoints = StoredRegionPeak();
            }
            string difficulty;
            float multiplier = ReadLossMultiplier(out difficulty);
            long loss = (long)Math.Min(totalValue, Math.Round(value * (double)multiplier, MidpointRounding.AwayFromZero));
            if (loss <= 0L) return 0L;
            int peak = Math.Max(protectedRegionPoints, Points);
            ModHelper.SetModDataInt(Core.Id, RegionPeakKey, peak);
            protectedRegionPoints = peak;
            long before = totalValue;
            // Do not change the cached total or report success if the native save-data write fails.
            ModHelper.SetModDataInt(Core.Id, DataKey, (int)(totalValue - loss));
            totalValue -= loss;
            ModLogger.Info("[nuclear-waste] reputation loss difficulty=" + difficulty
                + " multiplier=" + multiplier.ToString("0.##", CultureInfo.InvariantCulture)
                + " baseValue=" + value + " removedValue=" + (before - totalValue));
            return before - totalValue;
        }

        /// <summary>按声望范围写入 PlayerStore.modData，返回用于缓存的存档值。</summary>
        private static long WriteStored(long value)
        {
            value = Math.Max(0L, Math.Min(value, MaxValue));
            try
            {
                ModHelper.SetModDataInt(Core.Id, DataKey, (int)value);
            }
            catch (Exception ex)
            {
                ModLogger.Warning("could not write reputation mod data: " + ex.Message);
            }
            return value;
        }
    }
}
