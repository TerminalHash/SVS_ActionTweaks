#nullable enable
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace SVS_BlackmailTweaks
{
    [BepInProcess("SamabakeScramble")]
    [BepInPlugin(GUID, PLUGIN_NAME, VERSION)]
    public class Plugin : BasePlugin
    {
        public const string PLUGIN_NAME = "SVS_BlackmailTweaks";
        public const string COPYRIGHT = "Copyright © TerminalHash 2026";
        public const string COMPANY = "SVS_BlackmailTweaks";

        public const string GUID = "th.SVS.BlackmailTweaks";
        public const string VERSION = "1.0.0";

        internal static new ManualLogSource Log = null!;

        // Behavior: global factor, then per-command factor on top of it.
        public static ConfigEntry<float> Multiplier = null!;
        public static ConfigEntry<float> Multiplier79 = null!;
        public static ConfigEntry<float> Multiplier80 = null!;
        public static ConfigEntry<float> Multiplier81 = null!;
        public static ConfigEntry<int> ForceChance = null!;

        // Bonuses.
        public static ConfigEntry<float> SchemerBonus = null!;
        public static ConfigEntry<float> EvilBonus = null!;
        public static ConfigEntry<float> HornyBonus = null!;

        // Target stage.
        public static ConfigEntry<bool> ResetTargetConditions = null!;
        public static ConfigEntry<bool> ReplaceTarget = null!;
        public static ConfigEntry<bool> IgnoreTargetBusyState = null!;
        public static ConfigEntry<bool> AllowHeteroFemaleFemales = null!;
        public static ConfigEntry<bool> AllowGayMaleFemales = null!;

        // Advanced scoring penalties.
        public static ConfigEntry<float> OrientationPenalty = null!;
        public static ConfigEntry<float> DistantPenalty = null!;
        public static ConfigEntry<float> CorrelationPenalty = null!;
        public static ConfigEntry<float> EstrangedPenalty = null!;
        public static ConfigEntry<float> AvoidedPenalty = null!;
        public static ConfigEntry<bool> AllowGayMaleBlackmailing = null!;

        // Logging
        public static ConfigEntry<bool> VerboseLog = null!;
        public static ConfigEntry<bool> AggressiveVerboseLog = null!;

        public override void Load()
        {
            Log = base.Log;

            // Behavior options.
            Multiplier = Config.Bind("Behavior", "Blackmail actions boost", 2f,
                new ConfigDescription(
                    "Global boost for the blackmail usage commands 79/80/81.",
                    new AcceptableValueRange<float>(1f, 50f)));

            Multiplier79 = Config.Bind("Behavior", "KeepHimAway (79) multiplier", 1f,
                new ConfigDescription(
                    "Extra multiplier for command 79, multiplied with the global multiplier. 0 disables the boost for 79.",
                    new AcceptableValueRange<float>(0f, 50f)));

            Multiplier80 = Config.Bind("Behavior", "LetMeSeeThat (80) multiplier", 1f,
                new ConfigDescription(
                    "Extra multiplier for command 80, multiplied with the global multiplier. 0 disables the boost for 80.",
                    new AcceptableValueRange<float>(0f, 50f)));

            Multiplier81 = Config.Bind("Behavior", "LetMeHold (81) multiplier", 1f,
                new ConfigDescription(
                    "Extra multiplier for command 81, multiplied with the global multiplier. 0 disables the boost for 81.",
                    new AcceptableValueRange<float>(0f, 50f)));

            SchemerBonus = Config.Bind("Bonuses", "Schemer Bonus", 1f,
                new ConfigDescription(
                    "Additional multiplier when blackmailer has the Schemer trait. 1 = no bonus.",
                    new AcceptableValueRange<float>(1f, 10f)));

            EvilBonus = Config.Bind("Bonuses", "Evil Bonus", 1f,
                new ConfigDescription(
                    "Additional multiplier when blackmailer has the Evil trait. 1 = no bonus. " +
                    "Stacks with the Schemer bonus if both traits are active.",
                    new AcceptableValueRange<float>(1f, 10f)));

            HornyBonus = Config.Bind("Bonuses", "Horny Bonus", 5f,
                new ConfigDescription(
                    "Additional multiplier for commands 80/81 when blackmailer is horny. 1 = no bonus.",
                    new AcceptableValueRange<float>(1f, 10f)));

            ForceChance = Config.Bind("Behavior", "Force blackmail action chance", 0,
                new ConfigDescription(
                    "Chance to force one of the blackmail usage commands 79/80/81 when at least one is eligible. " +
                    "On success one eligible command is picked by the boosted weights; on failure the normal boost result is kept. " +
                    "0 = off.",
                    new AcceptableValueRange<int>(0, 100)));

            // Target options.
            IgnoreTargetBusyState = Config.Bind("Target", "Ignore busy state of target", false,
                "When enabled, target picking does not skip characters who are in contact " +
                "(actionMode 2) or marked DontTouch (like, when they work, eating, etc.).");

            AllowHeteroFemaleFemales = Config.Bind("Target", "Allow hetero females to rape/check other females", false,
                "Toggle that option to allow hetero females to rape/check other females.");

            AllowGayMaleFemales = Config.Bind("Target", "Allow gay male to rape/check females", false,
                "Toggle that option to allow gay males rape/check females.");

            // System options, for advanced users.
            ResetTargetConditions = Config.Bind("System", "Clear conditions per candidate", true,
                new ConfigDescription(
                    "Fixes issue with candidate list not being cleared for target picking function. Disable for vanilla behaviour (candidate list stops to being updated)",
                    null, new ConfigurationManagerAttributes { IsAdvanced = true }));

            ReplaceTarget = Config.Bind("System", "Replace boosted target", true,
                new ConfigDescription(
                    "When a boosted 79/80/81 decision reached the target stage, pick the target " +
                    "from the actor's victims instead of the vanilla target roll.",
                    null, new ConfigurationManagerAttributes { IsAdvanced = true }));

            OrientationPenalty = Config.Bind("System", "Orientation penalty", 0.2f,
                new ConfigDescription("Score multiplier when the actor's sexual target matrix " +
                    "marks the pair incompatible.", new AcceptableValueRange<float>(0.01f, 1f),
                    new ConfigurationManagerAttributes { IsAdvanced = true }));

            DistantPenalty = Config.Bind("System", "Distant rank penalty (80/81)", 0.2f,
                new ConfigDescription("Score multiplier for commands 80/81 when DISTANT rank > 0.",
                    new AcceptableValueRange<float>(0.01f, 1f),
                    new ConfigurationManagerAttributes { IsAdvanced = true }));

            CorrelationPenalty = Config.Bind("System", "Correlation penalty", 0.2f,
                new ConfigDescription("Score multiplier when correlation == 2.",
                    new AcceptableValueRange<float>(0.01f, 1f),
                    new ConfigurationManagerAttributes { IsAdvanced = true }));

            EstrangedPenalty = Config.Bind("System", "Estranged log penalty", 0.2f,
                new ConfigDescription("Score multiplier when an estranged log exists.",
                    new AcceptableValueRange<float>(0.01f, 1f),
                    new ConfigurationManagerAttributes { IsAdvanced = true }));

            AvoidedPenalty = Config.Bind("System", "Avoided log penalty", 0.2f,
                new ConfigDescription("Score multiplier when an avoided log exists.",
                    new AcceptableValueRange<float>(0.01f, 1f),
                    new ConfigurationManagerAttributes { IsAdvanced = true }));

            AllowGayMaleBlackmailing = Config.Bind("System", "Allow gay male blackmailing", false,
                new ConfigDescription(
                    "Toggle that option for allowing hetero/gay males to rape/check assets of other males (only if gay mod is installed).",
                    null, new ConfigurationManagerAttributes { IsAdvanced = true }));

            // Logging options.
            VerboseLog = Config.Bind("Logging", "Debug log", false,
                "Toggle additional lines for debug purpose.");

            AggressiveVerboseLog = Config.Bind("Logging", "Aggressive debug logging", false,
                new ConfigDescription("More debug lines, developer-only", null,
                    new ConfigurationManagerAttributes { IsAdvanced = true }));

            try { Hooks.PatchAll(); }
            catch (Exception ex) { Log.LogWarning($"[Blackmail] Hook setup failed: {ex}"); }

            Log.LogInfo($"{PLUGIN_NAME} v{VERSION} loaded.");
        }

        public override bool Unload()
        {
            Hooks.Unpatch();
            return true;
        }

        internal static void DebugInfo(string msg)
        {
            try { if (AggressiveVerboseLog.Value) Log.LogInfo(msg); } catch { }
        }

        internal static bool Verbose
        {
            get { try { return VerboseLog != null && VerboseLog.Value; } catch { return false; } }
        }

        internal static bool AggressiveVerbose
        {
            get { try { return AggressiveVerboseLog != null && AggressiveVerboseLog.Value; } catch { return false; } }
        }

        internal static bool ReplaceTargetEnabled
        {
            get { try { return ReplaceTarget != null && ReplaceTarget.Value; } catch { return false; } }
        }

        internal static bool IgnoreTargetBusy
        {
            get { try { return IgnoreTargetBusyState != null && IgnoreTargetBusyState.Value; } catch { return false; } }
        }

        internal static bool AllowGayMaleBlackmailingEnabled
        {
            get { try { return AllowGayMaleBlackmailing != null && AllowGayMaleBlackmailing.Value; } catch { return false; } }
        }

        internal static bool AllowHeteroFemaleFemalesEnabled
        {
            get { try { return AllowHeteroFemaleFemales != null && AllowHeteroFemaleFemales.Value; } catch { return false; } }
        }

        internal static bool AllowGayMaleFemalesEnabled
        {
            get { try { return AllowGayMaleFemales != null && AllowGayMaleFemales.Value; } catch { return false; } }
        }
    }
}
