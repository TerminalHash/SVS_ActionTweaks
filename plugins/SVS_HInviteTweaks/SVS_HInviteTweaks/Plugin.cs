#nullable enable
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace SVS_HInviteTweaks
{
    [BepInProcess("SamabakeScramble")]
    [BepInPlugin(GUID, PLUGIN_NAME, VERSION)]
    public class Plugin : BasePlugin
    {
        public const string PLUGIN_NAME = "SVS_HInviteTweaks";
        public const string COPYRIGHT = "Copyright © TerminalHash 2026";
        public const string COMPANY = "SVS_HInviteTweaks";

        public const string GUID = "th.SVS.HInviteTweaks";
        public const string VERSION = "1.2.0";

        internal static new ManualLogSource Log = null!;

        // logging
        public static ConfigEntry<bool> VerboseLog = null!;
        public static ConfigEntry<bool> AggressiveVerboseLog = null!;
        // behaviour
        public static ConfigEntry<int> SelectionChance = null!;
        public static ConfigEntry<int> HBranchChance = null!;
        public static ConfigEntry<int> HBranchHornyChance = null!;
        public static ConfigEntry<TargetingType> TargetingTypeVar = null!;
        public static ConfigEntry<bool> IgnoreTargetBusyState = null!;
        public static ConfigEntry<bool> OrientationCheckBypass = null!;
        public static ConfigEntry<int> OrientationRandomChance = null!;

        public override void Load()
        {
            Log = base.Log;

            // Behavior category
            SelectionChance = Config.Bind("Behavior", "NPC home H-invite chance", 50,
                new ConfigDescription(
                    "Boosts a chances for picking H-invite to home action (ComeToMyRoomWithYouHVer, id 96)." +
                    "On success the returned command is replaced with 96; on failure the vanilla result is kept. " +
                    "Set to 0% to disable that boost.",
                    new AcceptableValueRange<int>(0, 100), new ConfigurationManagerAttributes { Order = 4 }));

            HBranchChance = Config.Bind("Behavior", "H-Branch chance", 50,
                new ConfigDescription(
                    "Force H-Branch for action by changing map mood to horny (it's what H-Branch is requires) " +
                    "before it runs a certain ADV command. Set to 0% for disable that boost.",
                    new AcceptableValueRange<int>(0, 100), new ConfigurationManagerAttributes { Order = 3 }));

            HBranchHornyChance = Config.Bind("Behavior", "H-Branch chance when NPC is horny", 25,
                new ConfigDescription(
                    "If NPC is horny, it has a chance to force H-Branch for action. " +
                    "Set to 0% for disable that bonus.",
                    new AcceptableValueRange<int>(0, 100), new ConfigurationManagerAttributes { Order = 2 }));

            OrientationRandomChance = Config.Bind("Behavior", "Leans orientation inviting chance", 50,
                new ConfigDescription(
                    "Chance, what that character with a leans hetero or leans homo orientation accepts " +
                    "the non-preferred sex (50% is default). Set to 0% to disable that feature.",
                    new AcceptableValueRange<int>(0, 100), new ConfigurationManagerAttributes { Order = 1 }));

            // Conditions category
            TargetingTypeVar = Config.Bind("Conditions", "Character Targeting Type", TargetingType.Fixed,
                new ConfigDescription("Vanilla: Check for characters, who on map with action initiator | Fixed: Check all characters", null, new ConfigurationManagerAttributes { Order = 1 }));

            IgnoreTargetBusyState = Config.Bind("Conditions", "Ignore busy state of target", false, new ConfigDescription(
                "When enabled, target picking does not skip characters who are in contact " +
                "(actionMode 2) or marked DontTouch (like, when they work, eating, etc.).", null, new ConfigurationManagerAttributes { Order = 3 }));

            OrientationCheckBypass = Config.Bind("Conditions", "Bypass orientation check", false, new ConfigDescription(
                "Enables more chaotic behaviour of that action, allowing to ignore actual orientation of target character", null, new ConfigurationManagerAttributes { Order = 2 }));

            // Logging category
            VerboseLog = Config.Bind("Logging", "Debug log", false,
                "Toggle additional lines for debug purpose.");

            AggressiveVerboseLog = Config.Bind("Logging", "Aggressive debug logging", false, new ConfigDescription("More debug lines, developer-only", null, new ConfigurationManagerAttributes { IsAdvanced = true}));

            try { Hooks.PatchAll(); }
            catch (Exception ex) { Log.LogWarning($"[HInvite] Hook setup failed: {ex}"); }

            Log.LogInfo($"{PLUGIN_NAME} v{VERSION} loaded.");
        }

        public override bool Unload()
        {
            Hooks.Unpatch();
            return true;
        }

        internal static void Info(string msg)
        {
            try { if (VerboseLog.Value) Log.LogInfo(msg); } catch { }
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
        
        internal static bool GetOrientationCheckBypass
        {
            get { try { return OrientationCheckBypass != null && OrientationCheckBypass.Value; } catch { return false; } }
        }

        internal static bool IgnoreTargetBusy
        {
            get { try { return IgnoreTargetBusyState != null && IgnoreTargetBusyState.Value; } catch { return false; } }
        }

        internal static int GetHBranchChance
        {
            get { try { return HBranchChance != null ? HBranchChance.Value : 50; } catch { return 50; } }
        }

        internal static int GetHBranchHornyChance
        {
            get { try { return HBranchHornyChance != null ? HBranchHornyChance.Value : 25; } catch { return 25; } }
        }

        internal static int GetOrientationRandomChance
        {
            get { try { return OrientationRandomChance != null ? OrientationRandomChance.Value : 50; } catch { return 50; } }
        }

        //////////////////////////////
        // utility
        public enum TargetingType
        {
            Vanilla = 0,
            Fixed = 1,
        }

        public static TargetingType GetTargetType()
        {
            return TargetingTypeVar.Value;
        }
        //////////////////////////////
        //////////////////////////////
    }
}
