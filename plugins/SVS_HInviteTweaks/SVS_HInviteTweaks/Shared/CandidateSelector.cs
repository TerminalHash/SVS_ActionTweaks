#nullable enable
using System;
using System.Collections.Generic;
using SV;

namespace SVS_HInviteTweaks
{
    /// <summary>
    /// Candidate discovery for a boosted command 96. Returns the actor the
    /// plugin wants as the target, or null with a reason.
    /// </summary>
    internal static class CandidateSelector
    {
        internal static SaveData.Actor? Pick(
            ThinkingManager tm,
            SaveData.Actor actor,
            int actorIndex,
            out string reason)
        {
            var eligible = new List<(SaveData.Actor Actor, string Reason)>();
            var seen = new HashSet<int>();

            void Consider(SaveData.Actor? cand)
            {
                if (cand == null)
                {
                    Plugin.DebugInfo("[HInvite DEBUG] consider null -> skip");
                    return;
                }
                int ci = cand.charasGameParam?.Index ?? -1;
                if (ci < 0)
                {
                    Plugin.DebugInfo($"[HInvite DEBUG] consider {CharaUtil.ActorLabel(cand)} -> skip invalid index");
                    return;
                }
                if (ci == actorIndex)
                {
                    Plugin.DebugInfo($"[HInvite DEBUG] consider {CharaUtil.ActorLabel(cand)} -> skip self");
                    return;
                }
                if (!seen.Add(ci))
                {
                    Plugin.DebugInfo($"[HInvite DEBUG] consider {CharaUtil.ActorLabel(cand)} -> skip duplicate");
                    return;
                }
                bool ok = TargetJudgement.IsAllowed(actor, cand, out string candReason);
                Plugin.DebugInfo($"[HInvite DEBUG] consider {CharaUtil.ActorLabel(cand)} -> {candReason}");
                if (ok)
                    eligible.Add((cand, candReason));
            }

            // Same candidate set as the vanilla reaction target picker.
            // Fixed: check all characters, not only those on the initiator's map.
            var targetType = Plugin.GetTargetType();
            if (targetType == Plugin.TargetingType.Fixed)
            {
                var sim = Manager.SimulationManager.Instance;
                Plugin.DebugInfo($"[HInvite DEBUG] source sim={(sim != null)} actorCharaBase={(actor.charaBase != null)}");

                if (sim != null && actor.charaBase != null)
                {
                    var candidates = tm.interpersonalActionInfo?.actorIsNotCharacters;
                    if (candidates != null)
                    {
                        for (int i = 0; i < candidates.Count; i++)
                        {
                            var ai = GameChara.FindCharaAI(candidates[i]);
                            if (ai == null)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] null -> skip");
                                continue;
                            }
                            var aiCtrl = ai.BehaviourCtrl;
                            if (aiCtrl == null)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} ctrl=null -> skip");
                                continue;
                            }
                            var tree = aiCtrl.behaviorTreeCtrl;
                            if (tree == null)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} tree=null -> skip");
                                continue;
                            }
                            int candMode = (int)tree.actionMode;
                            Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} map={aiCtrl.nowMapID} mode={candMode}");
                            if (!Plugin.IgnoreTargetBusy && candMode == 2)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} -> skip actionMode=2");
                                continue;
                            }
                            bool dontTouch = GameChara.IsDontTouch(ai.charaData);
                            Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} dontTouch={dontTouch}");
                            if (!Plugin.IgnoreTargetBusy && dontTouch)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} -> skip dontTouch");
                                continue;
                            }
                            Consider(ai.charaData);
                        }
                    }
                }
            }
            // Vanilla: check only characters on the map with the action initiator.
            else if (targetType == Plugin.TargetingType.Vanilla)
            {
                var sim = Manager.SimulationManager.Instance;
                Plugin.DebugInfo($"[HInvite DEBUG] source sim={(sim != null)} actorCharaBase={(actor.charaBase != null)}");

                if (sim != null && actor.charaBase != null)
                {
                    var candidates = sim.GetWithMapCharactor(actor.charaBase);
                    if (candidates != null)
                    {
                        for (int i = 0; i < candidates.Count; i++)
                        {
                            var ai = candidates[i];
                            if (ai == null)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] null -> skip");
                                continue;
                            }
                            var aiCtrl = ai.BehaviourCtrl;
                            if (aiCtrl == null)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} ctrl=null -> skip");
                                continue;
                            }
                            var tree = aiCtrl.behaviorTreeCtrl;
                            if (tree == null)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} tree=null -> skip");
                                continue;
                            }
                            int candMode = (int)tree.actionMode;
                            Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} map={aiCtrl.nowMapID} mode={candMode}");
                            if (!Plugin.IgnoreTargetBusy && candMode == 2)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} -> skip actionMode=2");
                                continue;
                            }
                            bool dontTouch = GameChara.IsDontTouch(ai.charaData);
                            Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} dontTouch={dontTouch}");
                            if (!Plugin.IgnoreTargetBusy && dontTouch)
                            {
                                Plugin.DebugInfo($"[HInvite DEBUG] raw[{i}] {CharaUtil.ActorLabel(ai.charaData)} -> skip dontTouch");
                                continue;
                            }
                            Consider(ai.charaData);
                        }
                    }
                }
            }

            if (eligible.Count == 0)
            {
                reason = "no eligible target";
                return null;
            }

            int pick = Random.Shared.Next(eligible.Count);
            var chosen = eligible[pick].Actor;
            reason = $"{CharaUtil.ActorLabel(chosen)}: {eligible[pick].Reason}; pool={eligible.Count}";
            return chosen;
        }
    }
}
