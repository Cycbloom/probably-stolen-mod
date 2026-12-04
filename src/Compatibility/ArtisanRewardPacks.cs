using System;
using System.Collections.Generic;

namespace DumpingGroundMap
{
    internal static class ArtisanRewardPacks
    {
        private const string ModId = "artisan_workshop";

        // Container recipes in Artisan Workshop 0.1.29. Consumable-input outputs
        // (such as the large water filter and alcohol bottle) need different handling.
        private static readonly Dictionary<string, PackRecipe> Recipes =
            new Dictionary<string, PackRecipe>(StringComparer.Ordinal)
        {
            { "scrap_metal", new PackRecipe("scrap_metal_pack", 8) },
            { "printer_plastic", new PackRecipe("printer_plastic_pack", 6) },
            { "nuts_metal", new PackRecipe("nuts_metal_pack", 6) },
            { "wire", new PackRecipe("wire_pack", 6) },
            { "gun_part", new PackRecipe("gun_part_pack", 8) },
            { "common_electronic", new PackRecipe("common_electronic_pack", 8) },
            { "metal_ingot", new PackRecipe("metal_ingot_pack", 8) },
            { "processed_meat", new PackRecipe("processed_meat_pack", 6) },
            { "cup_noodle", new PackRecipe("cup_noodle_pack", 6) },
            { "galaxy_blend", new PackRecipe("galaxy_blend_pack", 6) },
            { "energy_drink", new PackRecipe("energy_drink_pack", 9) },
            { "beis_icecream", new PackRecipe("beis_icecream_pack", 4) },
            { "toilet_paper", new PackRecipe("toilet_paper_pack_v2", 6) },
            { "paper_towel", new PackRecipe("paper_towel_pack", 6) },
            { "li_eat_snackbar", new PackRecipe("li_eat_snackbar_pack", 6) },
            { "toothpaste", new PackRecipe("toothpaste_pack", 9) },
            { "shampoo", new PackRecipe("shampoo_pack", 6) },
            { "caffeine_pill", new PackRecipe("caffeine_pack_v2", 8) },
            { "bandage_item", new PackRecipe("bandage_item_pack", 9) },
            { "hemostatic_bandage_item", new PackRecipe("hemostatic_bandage_item_pack", 9) },
            { "topical_bandage_item", new PackRecipe("topical_bandage_item_pack", 9) },
            { "blood_bag", new PackRecipe("blood_bag_pack", 5) },
            { "phagimycin_pill", new PackRecipe("phagimycin_pill_pack", 8) },
            { "smelling_salt", new PackRecipe("smelling_salt_pack", 8) },
            { "salve", new PackRecipe("salve_pack", 6) }
        };

        internal static bool IsAvailable()
        {
            try { return ModHelper.IsModRunning(ModId); }
            catch (Exception ex)
            {
                ModLogger.Warning("stash: Artisan Workshop availability check failed: " + ex.Message);
                return false;
            }
        }

        internal static bool CanPack(string itemId)
        {
            return Recipes.ContainsKey(itemId);
        }

        // Return the number of original reward items represented by the published packs.
        internal static int AddPacks<T>(List<T> rewards, string itemId, int count,
            Func<string, string, int, T> createPack) where T : class
        {
            PackRecipe recipe;
            if (!Recipes.TryGetValue(itemId, out recipe)) return 0;
            int minimum = (recipe.Capacity + 1) / 2;
            int packed = 0;
            while (count - packed >= minimum)
            {
                int size = Math.Min(recipe.Capacity, count - packed);
                T pack = createPack(recipe.OutputId, itemId, size);
                if (pack == null) break;
                rewards.Add(pack);
                packed += size;
            }
            return packed;
        }

        internal static GameItem CreateFilledPack(string outputId, string itemId, int count)
        {
            GameItem pack = null;
            var contents = new List<GameItem>(count);
            bool filled = false;
            try
            {
                if (!DirectoryMaster.Has<GameItem>(outputId)) return null;
                pack = DirectoryMaster.Item(outputId, true);
                if (pack == null || pack.contentWindow == null) return null;

                for (int i = 0; i < count; ++i)
                {
                    GameItem item = LootFactory.Create(itemId);
                    if (item == null) return null;
                    contents.Add(item);
                    int units = item.unitCount;
                    SlotMarker slot = pack.TryFindOneValidInventorySlot(item);
                    if (units <= 0 || slot == null || slot.numTransfer < units
                        || item.MaxNumRemove() < units || slot.TryAcceptOnce(units) != units)
                        return null;
                }

                filled = true;
                return pack;
            }
            catch (Exception ex)
            {
                ModLogger.Warning("stash: pack failed " + outputId + ": " + ex.Message);
                return null;
            }
            finally
            {
                // The reward list stays untouched until the full batch fits.
                if (!filled)
                {
                    foreach (GameItem item in contents) Discard(item, outputId);
                    if (pack != null) Discard(pack, outputId);
                }
            }
        }

        private static void Discard(GameItem item, string outputId)
        {
            try { item.Destroy(); }
            catch (Exception ex) { ModLogger.Warning("stash: pack cleanup failed " + outputId + ": " + ex.Message); }
        }

        private struct PackRecipe
        {
            internal readonly string OutputId;
            internal readonly int Capacity;

            internal PackRecipe(string outputSuffix, int capacity)
            {
                OutputId = ModId + "_" + outputSuffix;
                Capacity = capacity;
            }
        }
    }
}
