using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace DumpingGroundMap
{
    /// <summary>The shared handnote window normally uses handwriting; the corporate notice uses body type.</summary>
    internal static class NuclearWasteNoteFont
    {
        private sealed class SavedFont
        {
            internal TextMeshProUGUI Text;
            internal TMP_FontAsset Font;
            internal Material Material;
        }

        private static readonly List<SavedFont> saved = new List<SavedFont>();

        internal static void Apply(HandnoteUIManager window, GameItem item)
        {
            if (!Core.Enabled || window == null || item == null) return;
            string title = item.GetTagReadonly("HANDNOTE_TITLE").GetString();
            // Notes serialize their titles. Recognize all supported saved languages after a locale switch.
            if (title != Copy.Get("nuclear_waste_note_title")
                && title != "核废料清运须知" && title != "Nuclear Waste Disposal Notice"
                && title != "Aviso de retirada de residuos nucleares") return;
            FontLoader loader = FontLoader.Instance;
            if (loader == null) return;
            bool chinese = false;
            foreach (char letter in title)
                if (letter >= '\u3400' && letter <= '\u9fff') { chinese = true; break; }
            TMP_FontAsset font = chinese ? loader.simplifiedChineseFont : loader.notoSans_Normal;
            if (font == null) return;
            Swap(window.title, font);
            Swap(window.body, font);
            Swap(window.sign, font);
            ModLogger.Info("[nuclear-waste] note body font applied: " + font.name);
        }

        private static void Swap(TextMeshProUGUI label, TMP_FontAsset font)
        {
            if (label == null) return;
            saved.Add(new SavedFont { Text = label, Font = label.font, Material = label.fontSharedMaterial });
            label.font = font;
        }

        internal static void Restore()
        {
            foreach (SavedFont original in saved)
            {
                try
                {
                    if (original.Text == null) continue;
                    original.Text.font = original.Font;
                    if (original.Material != null) original.Text.fontSharedMaterial = original.Material;
                }
                catch (Exception ex) { ModLogger.Warning("[nuclear-waste] note font restore unavailable: " + ex.Message); }
            }
            saved.Clear();
        }
    }

    [HarmonyPatch(typeof(HandnoteUIManager), "OpenPanel")]
    internal static class NuclearWasteNoteOpenPatch
    {
        private static void Prefix() { NuclearWasteNoteFont.Restore(); }
        private static void Postfix(HandnoteUIManager __instance, GameItem __0)
        {
            try { NuclearWasteNoteFont.Apply(__instance, __0); }
            catch (Exception ex)
            {
                NuclearWasteNoteFont.Restore();
                ModLogger.Warning("[nuclear-waste] note body font unavailable: " + ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(HandnoteUIManager), "ClosePanel")]
    internal static class NuclearWasteNoteClosePatch
    {
        private static void Postfix() { NuclearWasteNoteFont.Restore(); }
    }
}
