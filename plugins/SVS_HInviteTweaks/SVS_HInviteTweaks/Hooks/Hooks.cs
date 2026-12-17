#nullable enable
using System;
using HarmonyLib;
using SV;
using SVS_ICSDetour;

namespace SVS_HInviteTweaks
{
    /// <summary>
    /// Harmony entry point. Hook methods contain only the game-object probing
    /// needed to call the logic in <c>Shared/</c>; command selection, target
    /// judgement and the H-branch decision live outside this file.
    /// </summary>
    internal static class Hooks
    {
        private static Harmony? _harmony;
        private static IDisposable? _selection;

        internal static void PatchAll()
        {
            if (_harmony != null) return;

            try
            {
                SelectionPipeline.Warn = msg => Plugin.Log.LogWarning(msg);
                _selection = SelectionPipeline.Subscribe(OnSelection, priority: 0);
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"[HInvite] Selection detour setup failed: {ex.Message}"); }

            _harmony = new Harmony(Plugin.GUID + ".hinvite");
            _harmony.PatchAll(typeof(Hooks));
            Plugin.Log.LogInfo("[HInvite] Hooks applied.");
        }

        internal static void Unpatch()
        {
            try { _selection?.Dispose(); } catch { }
            _selection = null;
            BoostState.Clear();
            try { _harmony?.UnpatchSelf(); } catch { }
            _harmony = null;
        }

        // Command 96 selection boost. Runs inside the shared SVS_ICSDetour
        // pipeline after the vanilla roll; returning null keeps the vanilla
        // winner, a tuple replaces it.
        private static (int id, float weight)? OnSelection(
            ThinkingManager manager, SaveData.Actor actor, int id, float weight)
        {
            int actorIndex = -1;
            try
            {
                actorIndex = actor?.charasGameParam?.Index ?? -1;
                string who = CharaUtil.ActorLabel(actor);
                int dir = CharaUtil.CurrentDirection();

                if (actor?.charasGameParam?.isPC == true)
                {
                    BoostState.Clear(actorIndex);
                    Plugin.DebugInfo($"[HInvite] Selection {who} dir={dir}: actor is PC, not boosted.");
                    return null;
                }

                if (manager == null)
                {
                    BoostState.Clear(actorIndex);
                    return null;
                }

                int chance = Plugin.SelectionChance.Value;

                // Selection is the only boosted stage; 0 = fully vanilla.
                if (chance <= 0)
                {
                    BoostState.Clear(actorIndex);
                    Plugin.DebugInfo("[HInvite] Selection detour: disabled (chance=0%).");
                    return null;
                }

                if (id == CommandVars.CommandID)
                {
                    // The invite is already being selected; still let the target
                    // hook supply a target, because the vanilla table is empty.
                    BoostState.Mark(actorIndex);
                    Plugin.Info($"[HInvite] Selection {who} dir={dir}: vanilla already picked 96 " +
                                $"(weight={weight:0.##}); target judgement applies.");
                    return null;
                }

                if (manager.calcTable == null || !manager.calcTable.TryGetValue(CommandVars.CommandID, out float own) || own <= 0f)
                {
                    BoostState.Clear(actorIndex);
                    Plugin.DebugInfo($"[HInvite] Selection {who} dir={dir}: 96 not eligible (not in command table or weight=0).");
                    return null;
                }

                int roll = Random.Shared.Next(100);
                if (roll >= chance)
                {
                    BoostState.Clear(actorIndex);
                    Plugin.Info($"[HInvite] Selection {who} dir={dir}: vanilla id={id} weight={weight:0.##}; " +
                                $"96 weight={own:0.##}; roll={roll} chance={chance}% -> no force.");
                    return null;
                }

                BoostState.Mark(actorIndex);
                Plugin.Info($"[HInvite] Selection {who} dir={dir}: vanilla id={id} weight={weight:0.##}; " +
                            $"96 weight={own:0.##}; roll={roll} chance={chance}% -> forced 96.");
                return (CommandVars.CommandID, own);
            }
            catch (Exception ex)
            {
                BoostState.Clear(actorIndex);
                Plugin.Log.LogWarning($"[HInvite] Selection detour failed: {ex.Message}");
                return (-1, 0f);
            }
        }

        // Command 96 only. HFlagON and RoomMidst both read the target map's
        // atmosphere; the prefix delegates the write to HBranchLogic.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(ADV.Commands.Game.Apartment.HFlagON),
            nameof(ADV.Commands.Game.Apartment.HFlagON.Do))]
        private static void HBranchPrefix(ADV.Commands.Game.Apartment.HFlagON __instance)
        {
            try
            {
                var scenario = __instance?._scenario;
                if (scenario == null) return;

                var cc = scenario.CommandController;
                if (cc == null) return;

                var p1 = cc.GetChara(1)?.Heroine?.charasGameParam;
                if (p1 == null || p1.commandNo != CommandVars.CommandID) return;

                // Vanilla only sets IsHScene for a non-PC initiator.
                if (p1.isPC) return;

                int mapID = -1;
                try
                {
                    mapID = cc.GetChara(3)?.Heroine
                        ?.charaBase?._behaviourCtrl?.nowMapID ?? -1;
                }
                catch { }
                if (mapID < 0)
                {
                    Plugin.Info("[HInvite] HFlagON cmd=96 map=<none> -> vanilla.");
                    return;
                }

                string? line = HBranchLogic.Evaluate(mapID, p1);
                if (line != null) Plugin.Info(line);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[HInvite] HFlagON hook failed: {ex.Message}");
            }
        }

        // Boosted command 96 target: delegate candidate discovery and the
        // relationship judgement, then rebuild the target context.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(ThinkingManager), nameof(ThinkingManager.InterpersonalCommandSelectionTarget))]
        private static void TargetPostfix(ThinkingManager __instance, SaveData.Actor _actor, int _commandID, ref int __result)
        {
            try
            {
                if (_commandID != CommandVars.CommandID) return;

                int actorIndex = _actor?.charasGameParam?.Index ?? -1;
                if (!BoostState.IsPending(actorIndex)) return;
                BoostState.Consume(actorIndex);

                string who = CharaUtil.ActorLabel(_actor);
                int rolled = __result;

                if (Plugin.AggressiveVerbose)
                {
                    int actorMap = -1;
                    try { actorMap = _actor?.charaBase?._behaviourCtrl?.nowMapID ?? -1; } catch { }
                    Plugin.DebugInfo($"[HInvite DEBUG] start actor={who} index={actorIndex} map={actorMap} rolled={rolled}");
                }

                SaveData.Actor? chosen = CandidateSelector.Pick(__instance, _actor!, actorIndex, out string reason);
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
                        __instance.InterpersonalCommandSelectionTargetConditions(chosen, CommandVars.CommandID, -1);
                    }
                    catch (Exception ex)
                    {
                        contextOk = false;
                        Plugin.Log.LogWarning($"[HInvite] Target context failed: {ex.Message}");
                    }
                }

                if (!allowed)
                {
                    __result = -1;
                }
                else if (!contextOk)
                {
                    // The chosen target's conditions were not applied. Fall back
                    // to the vanilla target so acceptance cannot run against a
                    // context that describes a different target.
                    __result = rolled;
                    reason += $"; context rebuild failed -> vanilla target {rolled}";
                }
                else
                {
                    __result = chosenIndex;
                }

                string table = Plugin.Verbose && __instance.calcTable != null
                    && __instance.calcTable.Count != 0
                    ? $"; targetTable={CharaUtil.TableText(__instance.calcTable)}"
                    : "";
                Plugin.Info($"[HInvite] Target {who}: rolled={rolled} -> {__result} " +
                            $"[{reason}]{table}");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[HInvite] Target hook failed: {ex.Message}");
            }
        }
    }
}
