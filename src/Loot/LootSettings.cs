using System;

namespace DumpingGroundMap
{
    /// <summary>Inputs to probability calculation, independent of config and UI state.</summary>
    internal struct LootSettings : IEquatable<LootSettings>
    {
        internal readonly int RewardStep;
        internal readonly float JunkPercent, HighPercent, SpecialtyPercent, CratePercent, KeycardPercent,
            ForeignPercent;

        internal LootSettings(float junk, float high, float specialty, float crate, float card, float foreign = 0f, int? rewardStep = null)
        {
            RewardStep = rewardStep ?? Tuning.RewardStep;
            JunkPercent = junk;
            HighPercent = high;
            SpecialtyPercent = specialty;
            CratePercent = crate;
            KeycardPercent = card;
            ForeignPercent = foreign;
        }

        public bool Equals(LootSettings other)
        {
            return RewardStep == other.RewardStep && JunkPercent == other.JunkPercent && HighPercent == other.HighPercent
                && SpecialtyPercent == other.SpecialtyPercent && CratePercent == other.CratePercent
                && KeycardPercent == other.KeycardPercent && ForeignPercent == other.ForeignPercent;
        }
    }

    internal static class ProbabilityMath
    {
        internal static float NormalizeJunkScale(float scale)
        {
            return float.IsNaN(scale) || float.IsInfinity(scale) ? 1f : Math.Max(0f, scale);
        }

        internal static float JunkScaleFromModifier(float percent)
        {
            return NormalizeJunkScale(1f + percent / 100f);
        }

        internal static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value)) return min;
            return Math.Min(max, Math.Max(min, value));
        }
    }
}
