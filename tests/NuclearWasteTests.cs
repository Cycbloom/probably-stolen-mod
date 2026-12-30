using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DumpingGroundMap;
using HarmonyLib;

internal static class NuclearWasteTests
{
    private const string Owner = "test.dumping-ground.nuclear-waste";
    private static int checks, notices, notes, audio;
    private static bool bypass;
    private static bool BypassEnabled(ref bool __result) { __result = bypass; return false; }
    private static bool hasStore = true, failWrite, reputationCurve;
    private static int valuePerPoint = 100;
    private static string run = "a";
    private static DifficultyRules rules;
    private static readonly Dictionary<string, int> data = new Dictionary<string, int>();
    private static readonly Dictionary<string, bool> flags = new Dictionary<string, bool>();
    private static readonly Dictionary<string, long> totals = new Dictionary<string, long>();

    internal static int Run()
    {
        var harmony = new Harmony(Owner);
        var backup = new Dictionary<FieldInfo, object>();
        foreach (FieldInfo field in typeof(Reputation).GetFields(BindingFlags.Static | BindingFlags.NonPublic))
            if (!field.IsInitOnly && !field.IsLiteral) backup[field] = field.GetValue(null);
        bool enabled = Core.Enabled;
        try
        {
            Prefix(harmony, typeof(Reputation), "StoreKey", "StoreKey");
            Prefix(harmony, typeof(Reputation), "StoredValue", "ReadTotal");
            Prefix(harmony, typeof(Reputation), "StoredRegionPeak", "ReadPeak");
            Prefix(harmony, typeof(Reputation), "ApplyPendingDebugPoints", "Ignore");
            Prefix(harmony, typeof(Reputation), "ReadGainMultiplier", "GainMultiplier");
            Prefix(harmony, typeof(Reputation), "get_HasStore", "HasStore");
            Prefix(harmony, typeof(Tuning), "get_ReputationValuePerPoint", "ReputationCost");
            Prefix(harmony, typeof(Tuning), "get_IgnoreReputationRequirements", "BypassEnabled");
            Prefix(harmony, typeof(Tuning), "get_ReputationCurveEnabled", "ReputationCurveEnabled");
            Prefix(harmony, typeof(PlayerStore), "get_HasInstance", "HasStore");
            Body(harmony, typeof(ModHelper), "SetModDataInt", "WriteInt");
            Body(harmony, typeof(ModHelper), "SetModDataBool", "WriteBool");
            Body(harmony, typeof(Difficulty), "get_Rules", "GetRules");
            Body(harmony, typeof(Difficulty), "get_Current", "GetDifficulty");
            Prefix(harmony, typeof(ModLog), "Log", "Ignore");
            Prefix(harmony, typeof(ModLog), "Warning", "Ignore");
            Prefix(harmony, typeof(NuclearWaste), "Notify", "Notice");
            Prefix(harmony, typeof(NuclearWaste), "DeliverNote", "Note");
            Prefix(harmony, typeof(SoundFeedback), "ReputationGained", "Audio");

            Core.Enabled = true;
            string first = "barrel-a", second = "barrel-b", ordinary = "box";
            var items = new[] { first, null, first, ordinary, second, second };
            var collected = NuclearWaste.Collect(items, x => x != ordinary, x => x == first ? 1 : 3);
            Check(collected.Count == 2 && collected[first] == 1 && collected[second] == 3,
                "nested traversal duplicates do not multiply barrels or count ordinary containers");
            Check(NuclearWaste.Removed(collected, collected) == 0, "moving inside the same disposal tree costs nothing");
            var remaining = new Dictionary<string, int> { { second, 1 } };
            Check(NuclearWaste.Removed(collected, remaining) == 3, "partial stacks and removed barrels count actual units");
            Check(NuclearWaste.Removed(null, remaining) == 0 && NuclearWaste.Removed(collected, null) == 0,
                "missing snapshots cannot authorize a penalty");
            Check(NuclearWaste.Removed(remaining, collected) == 0, "added waste cannot become a negative removal");

            foreach (float multiplier in new[] { .5f, 1f, 1.25f, 2f })
            {
                Load("difficulty-" + multiplier, 5000);
                rules = new DifficultyRules(); rules.reputationLossMultiplier = multiplier;
                rules.reputationGainMultiplier = 9f;
                Check(Reputation.Remove(500) == (long)(500 * multiplier), "loss uses native loss multiplier once, independent of gain multiplier");
                Check(Reputation.TotalValue == 5000 - (long)(500 * multiplier), "scaled loss reaches saved and cached reputation");
            }
            Load("highest", 6000); rules.reputationLossMultiplier = 2;
            Check(Reputation.Remove(500) == 1000 && Reputation.Points == 50, "five barrels lose ten points on the highest difficulty");
            Check(Region.All[4].Unlocked && Reputation.RegionPoints == 60,
                "previously unlocked weapon region remains available below its threshold");
            Check(data[run + ":" + Reputation.RegionPeakKey] == 60, "area protection is saved in the current run");
            Reputation.ResetSession(); Reputation.Reload();
            Check(Reputation.Points == 50 && Reputation.RegionPoints == 60 && Region.All[4].Unlocked,
                "reloading restores both reduced reputation and protected areas");
            Load("bypass", 2500);
            bypass = true;
            Check(Region.All[4].Unlocked && Reputation.Remove(500) == 1000 && Reputation.Points == 15
                && Reputation.PerkPoints == 100, "loss during bypass affects only real reputation");
            Check(data[run + ":" + Reputation.RegionPeakKey] == 25, "only the earned peak is saved");
            bypass = false;
            Reputation.ResetSession(); Reputation.Reload();
            Check(Reputation.Points == 15 && Reputation.RegionPoints == 25 && !Region.All[4].Unlocked
                && Region.All[1].Unlocked, "reload retains earned areas without temporary unlocks");
            Load("fresh", 1900);
            Check(!Region.All[1].Unlocked && Reputation.RegionPoints == 19, "protected regions never leak to another save");
            Check(Reputation.Remove(500) == 1000 && Reputation.Points == 9 && !Region.All[1].Unlocked,
                "penalties cannot unlock an unreached region");
            Reputation.ResetSession();
            Check(Reputation.RegionPoints == 0, "disable/reset clears protected-area memory");

            Load("floor", 75); rules.reputationLossMultiplier = 2;
            Check(Reputation.Remove(500) == 75 && Reputation.TotalValue == 0, "loss clamps to available fractional reputation");
            Check(Reputation.Remove(100) == 0 && Reputation.Remove(0) == 0 && Reputation.Remove(-1) == 0,
                "zero reputation and invalid losses cannot create debt");
            Load("zero-multiplier", 1000); rules.reputationLossMultiplier = 0;
            Check(Reputation.Remove(100) == 0 && Reputation.TotalValue == 1000, "custom difficulty may intentionally disable loss");
            foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity })
            {
                rules.reputationLossMultiplier = invalid;
                string id;
                Check(Reputation.ReadLossMultiplier(out id) == 1f, "invalid native multiplier falls back to one");
            }
            Load("failed-write", 1000); rules.reputationLossMultiplier = 1; failWrite = true;
            bool threw = false;
            try { Reputation.Remove(100); } catch (InvalidOperationException) { threw = true; }
            Check(threw && Reputation.TotalValue == 1000 && totals[run] == 1000,
                "failed native save-data write cannot report or cache a successful penalty");
            failWrite = false;

            Load("disposal", 5000); rules.reputationLossMultiplier = 2;
            var five = new Dictionary<string, int> { { first, 2 }, { second, 3 } };
            var empty = new Dictionary<string, int>();
            NuclearWaste.Disposed(five, five, "ground");
            Check(Reputation.Points == 50 && notices == 0, "retained Ground waste incurs no loss or notice");
            NuclearWaste.Disposed(five, empty, "trash");
            Check(Reputation.Points == 50 && notices == 0, "trashcan disposal of five boxed barrels costs no reputation and emits no penalty notice");
            NuclearWaste.Disposed(five, empty, "ground");
            Check(Reputation.Points == 40 && notices == 1, "Ground disposal settles one aggregate penalty and notice");
            NuclearWaste.Disposed(empty, empty, "ground");
            Check(Reputation.Points == 40 && notices == 1, "repeated clear of an empty inventory cannot charge twice");
            Check(audio == 0, "reputation loss never plays a region-unlock sound");

            NuclearWaste.Accepted(empty, empty);
            Check(notes == 0 && flags.Count == 0, "failed acceptance cannot issue a warning-note receipt");
            NuclearWaste.Accepted(empty, five);
            Check(notes == 1 && flags[run + ":" + NuclearWaste.PendingNoteKey],
                "actual new barrels request one persistent warning note, including a full-counter retry");
            Check(Reputation.Points == 40, "accepting waste does not itself deduct reputation");

            Core.Enabled = false;
            Dictionary<GameItem, int> disabledState;
            NuclearWasteGroundPatch.Prefix(null, true, out disabledState);
            Check(disabledState == null, "disabled Ground callback returns before reading native inventory");
            NuclearWasteAcceptedPatch.Prefix(out disabledState);
            Check(disabledState == null, "disabled acceptance callback returns before accessing Unity");
            NuclearWaste.Disposed(five, empty, "ground");
            NuclearWaste.Accepted(empty, five);
            Check(Reputation.Points == 40 && notes == 1, "disabled callbacks do not read game objects, charge or issue notes");
            Core.Enabled = true; hasStore = false;
            Check(Reputation.Remove(100) == 0, "no loaded save cannot initialize a PlayerStore for a penalty");
            ReputationLimitRules();
            ReputationRateRules();
            Console.WriteLine("PASS: " + checks + " nuclear-waste and reputation checks (difficulty, disposal, cap and configurable gain)");
            return checks;
        }
        finally
        {
            harmony.UnpatchAll(Owner); Core.Enabled = enabled;
            foreach (var pair in backup) pair.Key.SetValue(null, pair.Value);
        }
    }

    private static void ReputationRateRules()
    {
        Load("fixed-reputation-rate", 8000);
        rules.reputationGainMultiplier = 1f;
        Check(Reputation.Add(100) == 100 && Reputation.TotalValue == 8100,
            "default fixed rate costs 100 credits even after reaching 80 reputation");
        valuePerPoint = 250;
        Check(Reputation.Add(250) == 100 && Reputation.TotalValue == 8200,
            "with the curve off, a custom cost is used directly at every tier");
        valuePerPoint = 100;
        reputationCurve = true;
        Load("custom-reputation-rate", 1000);
        rules.reputationGainMultiplier = 1f;
        Check(Reputation.Add(80) == 100 && Reputation.TotalValue == 1100,
            "the first tier costs 80 credits per point on normal difficulty");
        valuePerPoint = 250;
        Check(Reputation.Add(200) == 100 && Reputation.TotalValue == 1200,
            "changing the cost affects future gain without recomputing existing points");
        rules.reputationGainMultiplier = 0.5f;
        Check(Reputation.Add(200) == 50 && Reputation.TotalValue == 1250,
            "the configured cost preserves the game's difficulty multiplier");
        valuePerPoint = 50;
        Check(Reputation.Add(200) == 250 && Reputation.TotalValue == 1500,
            "reducing the cost makes future reputation gain faster");
        Check(Reputation.Remove(100) == 200 && Reputation.TotalValue == 1300,
            "the required value for earnings does not change waste penalties");
        valuePerPoint = 100;
        rules.reputationGainMultiplier = 1f;
        Load("curve-boundary", 1950);
        Check(Reputation.Add(130) == 150 && Reputation.TotalValue == 2100,
            "a single search pays 40 credits for the last half point of the first tier and 90 for the next point");
        Load("curve-late-boundaries", 7900);
        Check(Reputation.Add(3520) == 2200 && Reputation.TotalValue == 10100,
            "a large search pays each successive tier from 79 through 101");
        Load("curve-fresh", 0);
        Check(Reputation.Add(30998) == 19999 && Reputation.Add(2) == 1 && Reputation.Points == 200,
            "all six tiers cost 31000 credits in total at the default rate");
        Load("curve-toggled-off", 10000);
        Check(Reputation.Add(100) == 50 && Reputation.TotalValue == 10050,
            "enabling the curve changes only the newly earned reputation");
        reputationCurve = false;
        Check(Reputation.Add(100) == 100 && Reputation.TotalValue == 10150,
            "disabling the curve immediately applies fixed pricing to future gain");
    }

    private static void ReputationLimitRules()
    {
        hasStore = true;
        rules = new DifficultyRules { reputationGainMultiplier = 1.5f, reputationLossMultiplier = 2f };
        Load("legacy-over-cap", 60001);
        Check(Reputation.Points == 200 && Reputation.ExactPoints == 200f && totals[run] == 20000,
            "loading reputation above 200 normalizes the stored value for native saving");
        int beforeAudio = audio;
        Check(Reputation.Add(1000) == 0 && totals[run] == 20000 && audio == beforeAudio,
            "searches at the cap cannot add reputation or announce a gain");
        Check(Reputation.Remove(100) == 200 && Reputation.Points == 198 && Region.All[4].Unlocked,
            "nuclear-waste loss takes effect immediately and preserves the open region");
        long gained = Reputation.Add(125);
        Check(gained == 188 && totals[run] == 19988,
            "earnings below the cap preserve difficulty scaling and fractional points: gain="
                + gained + ", total=" + totals[run]);
        Check(Reputation.Add(long.MaxValue) == 12 && totals[run] == 20000,
            "a large gain reports exactly the amount that fits");
        Reputation.ResetSession(); Reputation.Reload();
        Check(Reputation.Points == 200 && Region.All[4].Unlocked, "the cap and open areas survive a reload");
        Check(Reputation.SetPoints(250f) == 20000 && Reputation.TotalValue == 20000,
            "direct point setters honor the same cap");

        run = "legacy-lazy-switch";
        totals[run] = 60000;
        Check(Reputation.Remove(100) == 200 && totals[run] == 19800,
            "a first deduction after a save switch uses the capped total");
    }

    private static void Load(string id, long total)
    {
        run = id; totals[id] = total; Reputation.ResetSession(); Reputation.Reload();
    }
    private static void Prefix(Harmony h, Type type, string target, string replacement)
    { h.Patch(AccessTools.Method(type, target), prefix: new HarmonyMethod(typeof(NuclearWasteTests), replacement)); }
    private static string bodyMethod;
    private static void Body(Harmony h, Type type, string target, string replacement)
    {
        bodyMethod = replacement;
        h.Patch(AccessTools.Method(type, target), transpiler: new HarmonyMethod(typeof(NuclearWasteTests), "ReplaceBody"));
    }
    private static IEnumerable<CodeInstruction> ReplaceBody(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        for (int i = 0; i < original.GetParameters().Length; ++i) yield return new CodeInstruction(OpCodes.Ldarg, i);
        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(NuclearWasteTests), bodyMethod));
        yield return new CodeInstruction(OpCodes.Ret);
    }
    private static bool Ignore() { return false; }
    private static bool HasStore(ref bool __result) { __result = hasStore; return false; }
    private static bool StoreKey(ref string __result) { __result = hasStore ? run : null; return false; }
    private static bool ReadTotal(ref long __result) { __result = totals[run]; return false; }
    private static bool ReadPeak(ref int __result) { data.TryGetValue(run + ":" + Reputation.RegionPeakKey, out __result); return false; }
    private static bool GainMultiplier(ref string difficultyId, ref float __result)
    {
        difficultyId = "test";
        __result = rules.reputationGainMultiplier;
        return false;
    }
    private static bool ReputationCost(ref int __result) { __result = valuePerPoint; return false; }
    private static bool ReputationCurveEnabled(ref bool __result) { __result = reputationCurve; return false; }
    private static void WriteInt(string mod, string key, int value)
    {
        if (failWrite) throw new InvalidOperationException("test save-data failure");
        data[run + ":" + key] = value;
        if (key == Reputation.DataKey) totals[run] = value;
    }
    private static void WriteBool(string mod, string key, bool value) { flags[run + ":" + key] = value; }
    private static DifficultyRules GetRules() { return rules; }
    private static Difficulty GetDifficulty() { return null; }
    private static bool Notice() { ++notices; return false; }
    private static bool Note() { ++notes; return false; }
    private static bool Audio() { ++audio; return false; }
    private static void Check(bool condition, string message) { ++checks; if (!condition) throw new Exception(message); }
}
