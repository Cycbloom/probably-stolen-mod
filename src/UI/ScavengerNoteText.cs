using System;
using HarmonyLib;

namespace DumpingGroundMap
{
    internal static class ScavengerNoteText
    {
        // Titles are serialized into existing notes; recognize every shipped language.
        private static readonly string[] Titles = {
            "A Note for One of Us",
            "Eine Notiz für einen von uns",
            "Kartka dla kogoś z naszych",
            "Um bilhete para um dos nossos",
            "Un biglietto per uno dei nostri",
            "Un mot pour quelqu'un des nôtres",
            "Una nota para uno de los nuestros",
            "Записка для своего",
            "仲間への書き置き",
            "给自己人的便条",
            "우리 식구에게 남기는 쪽지"
        };

        internal static string Body(string title, string body, string author)
        {
            if (string.IsNullOrEmpty(body) || string.IsNullOrEmpty(author)
                || Array.IndexOf(Titles, title) < 0) return body;
            int lastLine = body.LastIndexOf('\n');
            if (lastLine < 0) return body;
            string signature = body.Substring(lastLine + 1).Trim().TrimStart('—', '–', '-', ' ', '\t');
            return string.Equals(signature, author.Trim(), StringComparison.OrdinalIgnoreCase)
                ? body.Substring(0, lastLine).TrimEnd() : body;
        }
    }

    [HarmonyPatch(typeof(HandnoteUIManager), "OpenPanel")]
    internal static class ScavengerNoteOpenPatch
    {
        private static void Postfix(HandnoteUIManager __instance, GameItem __0)
        {
            if (!Core.Enabled || __instance == null || __instance.body == null || __0 == null) return;
            try
            {
                string body = __0.GetTagReadonly("HANDNOTE_BODY").GetString();
                string clean = ScavengerNoteText.Body(__0.GetTagReadonly("HANDNOTE_TITLE").GetString(), body,
                    __0.GetTagReadonly("HANDNOTE_SIGN").GetString());
                if (clean != body) __instance.body.SetText(clean);
            }
            catch (Exception error) { ModLogger.Warning("scavenger note display: " + error.Message); }
        }
    }
}
