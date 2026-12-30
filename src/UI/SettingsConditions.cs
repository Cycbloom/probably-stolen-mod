using System;
using System.Collections.Generic;
using UnityEngine;

namespace DumpingGroundMap
{
    internal static partial class NativeSettings
    {
        private static CustomUIElement jackpotToggle, costInput, bypassToggle, curveToggle, costTable;
        private static CustomUIElement groundToggle, foreignToggle, vanillaToggle, debugToggle, popToggle;
        private static GameObject debugRow;
        private static readonly List<CustomUIElement> groundButtons = new List<CustomUIElement>();

        private static bool IsConditionalKey(string key)
        {
            return key == Tuning.StashWindowKey || key == Tuning.ReputationValuePerPointKey
                || key == Tuning.IgnoreReputationKey || key == Tuning.ReputationCurveKey || key == Tuning.GroundEnabledKey
                || key == Tuning.ForeignEnabledKey || key == Tuning.ForeignVanillaKey
                || key == Tuning.ReputationPopKey;
        }

        private static void BindConditionalEntry(CustomUIBuilder b, string key)
        {
            if (key == Tuning.DebugEnabledKey) debugToggle = window.Get(key);
            if (key == Tuning.DebugPointsKey)
            {
                // Only hide the native row if the label and slider share a row parent.
                var label = window.Get("label_" + key);
                var slider = window.Get(key);
                if (label != null && slider != null && label.root != null && slider.root != null)
                {
                    var parent = slider.root.transform.parent;
                    if (parent != null && parent == label.root.transform.parent
                        && parent.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>() != null)
                        debugRow = parent.gameObject;
                }
            }
            if (!IsConditionalKey(key)) return;
            var element = window.Get(key);
            if (element == null) return;
            switch (key)
            {
                case Tuning.StashWindowKey: jackpotToggle = element; break;
                case Tuning.ReputationValuePerPointKey: costInput = element; break;
                case Tuning.IgnoreReputationKey: bypassToggle = element; break;
                case Tuning.ReputationCurveKey:
                    curveToggle = element;
                    b.AddLabel("", "dgm_curve_preview");
                    costTable = b.Last;
                    Picker.Size(costTable, -1, 184);
                    if (costTable.text != null)
                    {
                        costTable.text.color = Picker.Ink;
                        costTable.text.fontSize = 18;
                        costTable.text.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
                    }
                    break;
                case Tuning.GroundEnabledKey: groundToggle = element; break;
                case Tuning.ForeignEnabledKey: foreignToggle = element; break;
                case Tuning.ForeignVanillaKey: vanillaToggle = element; break;
                case Tuning.ReputationPopKey: popToggle = element; break;
            }
            if (element.input != null) element.OnInputChanged(delegate(string value) { RefreshConditions(); });
            if (element.toggle != null) element.OnToggle(delegate(bool value)
            {
                RefreshConditions();
                if (key == Tuning.IgnoreReputationKey || key == Tuning.ForeignEnabledKey || key == Tuning.ForeignVanillaKey) Refresh();
            });
        }

        private static bool ToggleValue(CustomUIElement element, bool fallback)
        {
            return element != null && element.toggle != null ? element.GetBool() : fallback;
        }

        private static int InputValue(CustomUIElement element, int fallback)
        {
            int value;
            return element != null && element.input != null && int.TryParse(element.GetString(), out value)
                ? value : fallback;
        }

        // Read pending widgets, including a native reset that has not yet been applied.
        private static void RefreshConditions()
        {
            if (costTable != null)
            {
                bool visible = ToggleValue(curveToggle, false);
                costTable.SetVisible(visible);
                if (visible)
                {
                    int cost = InputValue(costInput, Tuning.ReputationValuePerPoint);
                    costTable.SetText(Copy.Get("nativesettings_curve_costs") + "\n"
                        + Reputation.CostPreview(cost > 0 ? cost : Tuning.DefaultReputationValuePerPoint));
                }
            }
            CustomUIElement growth;
            if (optionSliders.TryGetValue(Tuning.GrowthKey, out growth))
                growth.SetInteractable(ToggleValue(jackpotToggle, true));
            bool ground = ToggleValue(groundToggle, false);
            if (groundAlignDropdown != null) groundAlignDropdown.SetInteractable(ground);
            if (groundWidthSlider != null) groundWidthSlider.SetInteractable(ground);
            if (groundHeightSlider != null) groundHeightSlider.SetInteractable(ground);
            foreach (var button in groundButtons) button.SetInteractable(ground);
            bool foreign = ToggleValue(foreignToggle, true);
            if (foreignSlider != null) foreignSlider.SetInteractable(foreign);
            if (vanillaToggle != null) vanillaToggle.SetInteractable(foreign);
            if (popToggle != null) popToggle.SetInteractable(ReputationPopBridge.Running);
            bool debug = ToggleValue(debugToggle, false);
            if (debugRow != null) debugRow.SetActive(debug);
            else if (debugSlider != null) debugSlider.SetInteractable(debug);
        }

        private static void ClearConditions()
        {
            jackpotToggle = costInput = bypassToggle = curveToggle = costTable = null;
            groundToggle = foreignToggle = vanillaToggle = debugToggle = popToggle = null;
            debugRow = null;
            groundButtons.Clear();
        }
    }
}
