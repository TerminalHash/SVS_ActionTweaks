#nullable enable
using System;
using HarmonyLib;
using SVS_ICSDetour;
using SV;

namespace SVS_BlackmailTweaks
{
    /// <summary>
    /// Registers the boost on the shared selection pipeline. The library owns
    /// the native detour; this plugin only supplies the handler.
    ///
    /// The target-stage fix is a normal Harmony prefix on the target condition
    /// builder, not a detour, so it lives here rather than in the library.
    /// </summary>
    internal static class Hooks
    {
        private static Harmony? _harmony;
        private static IDisposable? _selection;

        internal static void PatchAll()
        {
            if (_selection != null) return;

            SelectionPipeline.Warn = msg => Plugin.Log.LogWarning(msg);
            // Before HInviteTweaks (priority 0) so its explicit 96 force wins.
            _selection = SelectionPipeline.Subscribe(OnSelection, priority: -10);
            Plugin.Log.LogInfo("[Blackmail] Selection handler registered.");

            _harmony = new Harmony(Plugin.GUID + ".blackmail");
            _harmony.PatchAll(typeof(Hooks));
            Plugin.Log.LogInfo("[Blackmail] Target-stage prefix applied.");
        }

        internal static void Unpatch()
        {
            try { _selection?.Dispose(); } catch { }
            _selection = null;
            BoostState.Clear();
            try { _harmony?.UnpatchSelf(); } catch { }
            _harmony = null;
        }

        private static (int id, float weight)? OnSelection(
            ThinkingManager manager, SaveData.Actor actor, int id, float weight)
        {
            return BoostLogic.Apply(manager, actor, id, weight);
        }

        // Advanced debug: dump the target candidate list and weights for
        // 79/80/81, then replace the vanilla target when the selection stage
        // marked this decision as boosted. Same shape as HInviteTweaks' target
        // postfix.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(ThinkingManager), nameof(ThinkingManager.InterpersonalCommandSelectionTarget))]
        private static void TargetPostfix(
            ThinkingManager __instance, SaveData.Actor _actor, int _commandID, ref int __result)
        {
            if (!BoostLogic.IsBlackmailCommand(_commandID)) return;

            if (Plugin.AggressiveVerbose)
                TargetListDebug.Log(__instance, _actor, _commandID, __result);

            try
            {
                int actorIndex = _actor?.charasGameParam?.Index ?? -1;
                if (!BoostState.IsPending(actorIndex, _commandID)) return;
                BoostState.Consume(actorIndex, _commandID);
                if (!Plugin.ReplaceTargetEnabled || _actor == null) return;

                string who = TargetListDebug.Label(_actor);
                int rolled = __result;

                SaveData.Actor? chosen = CandidateSelector.Pick(
                    __instance, _actor, _commandID, out string reason);
                int chosenIndex = chosen?.charasGameParam?.Index ?? -1;
                bool allowed = chosen != null && chosenIndex >= 0;
                bool contextOk = true;

                if (allowed)
                {
                    // Rebuild the target-side context for the chosen target so
                    // later stages see the same target the judgement used.
                    try
                    {
                        __instance.InitInterpersonalCommandSelectionTargetConditions(_actor);
                        __instance.InterpersonalCommandSelectionTargetConditions(chosen!, _commandID, -1);
                    }
                    catch (Exception ex)
                    {
                        contextOk = false;
                        Plugin.Log.LogWarning($"[Blackmail] Target context failed: {ex.Message}");
                    }
                }

                if (!allowed)
                {
                    // Empty pool keeps the vanilla target.
                    __result = rolled;
                    reason += $"; vanilla target {rolled} kept";
                }
                else if (!contextOk)
                {
                    __result = rolled;
                    reason += $"; context rebuild failed -> vanilla target {rolled}";
                }
                else
                {
                    __result = chosenIndex;
                }

                if (Plugin.Verbose)
                    Plugin.Log.LogInfo(
                        $"[Blackmail] Target {who} cmd={_commandID}: rolled={rolled} -> {__result} [{reason}]");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[Blackmail] Target hook failed: {ex.Message}");
            }
        }

        // One condition array is shared by every target candidate: the normal
        // path clears it once before the loop, and several slots are only
        // written when their lookup succeeds (command history, pair table,
        // logs). A hard zero set for one candidate then carries over to the
        // next and silently removes targets that are valid on their own. The
        // reaction variant already clears per candidate; this restores the
        // same semantics for 79/80/81 only.
        // Positional alias (__1 = second argument, the command id) so the
        // patch does not depend on the interop parameter name.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(ThinkingManager),
            nameof(ThinkingManager.InterpersonalCommandSelectionTargetConditions))]
        private static void ClearTargetConditionsPrefix(ThinkingManager __instance, int __1)
        {
            if (!BoostLogic.IsBlackmailCommand(__1)) return;
            if (Plugin.ResetTargetConditions?.Value != true) return;

            try
            {
                var conditions = __instance?.calcConditions;
                if (conditions == null) return;

                int count = conditions.Length;
                for (int i = 0; i < count; i++)
                    conditions[i] = false;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[Blackmail] target-condition reset failed: {ex.Message}");
            }
        }
    }
}
