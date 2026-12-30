using System;
using System.Collections.Generic;
using System.Reflection;

namespace DumpingGroundMap
{
    // Optional integration: read only the definitions already loaded by the game.
    // Calling the item factories here would create inventories and consume RNG.
    internal static class KentuckyTags
    {
        private static Dictionary<string, string[]> catalog;
        private static bool warned;

        internal static void Invalidate() { catalog = null; }

        internal static string[] Lookup(string id)
        {
            if (catalog == null)
            {
                catalog = new Dictionary<string, string[]>(StringComparer.Ordinal);
                try
                {
                    foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (assembly.GetName().Name != "DeepSpacePawn") continue;
                        Type data = assembly.GetType("DeepSpacePawn.ItemData", false);
                        FieldInfo all = data == null ? null : data.GetField("All", BindingFlags.Public | BindingFlags.Static);
                        Array definitions = all == null ? null : all.GetValue(null) as Array;
                        Type type = assembly.GetType("DeepSpacePawn.ItemDef", false);
                        if (definitions != null && type != null)
                        {
                            FieldInfo key = type.GetField("FileKey", BindingFlags.Instance | BindingFlags.Public);
                            FieldInfo tags = type.GetField("Tags", BindingFlags.Instance | BindingFlags.Public);
                            if (key != null && tags != null) catalog = Index(definitions, key, tags);
                        }
                        break;
                    }
                    if (catalog.Count == 0) Warn("no readable item definitions");
                }
                catch (Exception error) { Warn(error.Message); }
            }
            string[] result;
            return catalog.TryGetValue(id, out result) ? result : null;
        }

        private static Dictionary<string, string[]> Index(Array definitions, FieldInfo key, FieldInfo tags)
        {
            var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (object definition in definitions)
            {
                if (definition == null) continue;
                string fileKey = key.GetValue(definition) as string;
                string[] values = tags.GetValue(definition) as string[];
                if (!string.IsNullOrEmpty(fileKey) && values != null && values.Length > 0)
                    result["dsp_" + fileKey] = values;
            }
            return result;
        }

        private static void Warn(string reason)
        {
            if (warned) return;
            warned = true;
            ModLogger.Warning("Kentucky tags unavailable, using loot table fallback: " + reason);
        }
    }
}
