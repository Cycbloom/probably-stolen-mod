using System;
using System.Collections.Generic;
using System.Reflection;

namespace DumpingGroundMap
{
    // Read the active price mode and ask Fox which item actually survives its
    // day/availability checks. Never spawn an item or fire a loot callback here.
    internal static class FoxPrices
    {
        private const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        private const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        private static readonly Dictionary<string, float> prices = new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly Dictionary<string, float> resolved = new Dictionary<string, float>(StringComparer.Ordinal);
        private static PropertyInfo noPackages, market;
        private static Func<string, int, string> resolve;
        private static bool initialized, realPrices, warned;
        private static int cachedDay = -1;

        internal static void Invalidate()
        {
            initialized = false;
            resolve = null;
            noPackages = market = null;
            cachedDay = -1;
            prices.Clear();
            resolved.Clear();
        }

        internal static void Refresh()
        {
            try
            {
                int day = StoreStation.GetDayCounter();
                Refresh(day);
            }
            catch (Exception ex) { Fail(ex); }
        }

        internal static void Refresh(int day)
        {
            try
            {
                if (!initialized)
                {
                    initialized = true;
                    foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (assembly.GetName().Name != "SnackExpansion") continue;
                        market = assembly.GetType("SnackExpansion.ProductPricing", true).GetProperty("UseRealMarketPrices", Static);
                        noPackages = assembly.GetType("SnackExpansion.ModEntry", true).GetProperty("ConfiguredNoDumpingGroundPackages", Static);
                        MethodInfo method = assembly.GetType("SnackExpansion.PackageAvailability", true).GetMethod("Resolve", Static);
                        resolve = (Func<string, int, string>)Delegate.CreateDelegate(typeof(Func<string, int, string>), method);
                        break;
                    }
                }
                if (resolve == null) return;
                bool useMarket = (bool)market.GetValue(null, null);
                if (prices.Count == 0 || useMarket != realPrices)
                {
                    prices.Clear();
                    resolved.Clear();
                    realPrices = useMarket;
                    if (useMarket) LoadMarket(market.DeclaringType.Assembly);
                    else LoadLegacy(market.DeclaringType.Assembly);
                }
                if ((bool)noPackages.GetValue(null, null)) day = 0;
                if (cachedDay != day) resolved.Clear();
                cachedDay = day;
            }
            catch (Exception ex) { Fail(ex); }
        }

        private static void LoadMarket(Assembly assembly)
        {
            Type catalog = assembly.GetType("SnackExpansion.MarketPriceCatalog", true);
            var quotes = (Dictionary<string, ValueTuple<decimal, long>>)catalog.GetField("Prices", Static).GetValue(null);
            foreach (var pair in quotes)
                prices[pair.Key] = (float)Math.Max(1m, Math.Round(pair.Value.Item1, 0, MidpointRounding.AwayFromZero));
        }

        private static void LoadLegacy(Assembly assembly)
        {
            Type snack = assembly.GetType("SnackExpansion.Snack", true);
            FieldInfo id = snack.GetField("Id", Instance), price = snack.GetField("Price", Instance);
            Type entry = assembly.GetType("SnackExpansion.ModEntry", true);
            foreach (object item in (Array)entry.GetField("Snacks", Static).GetValue(null))
                prices[(string)id.GetValue(item)] = (int)price.GetValue(item);

            Type package = assembly.GetType("SnackExpansion.PackageSpec", true);
            FieldInfo packId = package.GetField("Id", Instance), single = package.GetField("ItemId", Instance);
            FieldInfo count = package.GetField("Count", Instance);
            Type packs = assembly.GetType("SnackExpansion.PackageCatalog", true);
            foreach (object pack in (Array)packs.GetField("All", Static).GetValue(null))
            {
                float unit;
                if (prices.TryGetValue((string)single.GetValue(pack), out unit))
                    prices[(string)packId.GetValue(pack)] = unit * (int)count.GetValue(pack);
            }
            Type meal = assembly.GetType("SnackExpansion.MealSpec", true);
            FieldInfo mealId = meal.GetField("Id", Instance);
            MethodInfo value = meal.GetMethod("UnitValue", Instance);
            Type meals = assembly.GetType("SnackExpansion.MealCatalog", true);
            foreach (object combo in (Array)meals.GetField("All", Static).GetValue(null))
                prices[(string)mealId.GetValue(combo)] = (long)value.Invoke(combo, null);
        }

        internal static float Price(string id)
        {
            if (resolve == null) return 0f;
            float value;
            if (resolved.TryGetValue(id, out value)) return value;
            try
            {
                string effective = resolve(id, cachedDay);
                if (effective != null && prices.TryGetValue(effective, out value)) return resolved[id] = value;
            }
            catch (Exception ex) { Fail(ex); }
            return 0f;
        }

        private static void Fail(Exception ex)
        {
            Invalidate();
            if (warned) return;
            warned = true;
            ModLogger.Warning("Fox prices unavailable: " + ex.Message);
        }
    }
}
