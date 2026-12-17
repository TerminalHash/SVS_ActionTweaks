#nullable enable
using System;
using System.Collections.Generic;
using SV;

namespace SVS_BlackmailTweaks
{
    /// <summary>
    /// Candidate discovery for a boosted command 79/80/81. Same shape as
    /// HInviteTweaks: walk the live-AI candidate list, drop self and busy /
    /// DontTouch candidates, delegate the rest to
    /// <see cref="TargetJudgement"/>, score with <see cref="TargetScore"/>,
    /// then pick by weighted random.
    /// </summary>
    internal static class CandidateSelector
    {
        internal static SaveData.Actor? Pick(
            ThinkingManager tm,
            SaveData.Actor actor,
            int commandID,
            out string reason)
        {
            reason = "";
            if (tm == null || actor == null)
            {
                reason = "no manager/actor";
                return null;
            }

            int actorIndex = actor.charasGameParam?.Index ?? -1;
            var eligible = new List<(SaveData.Actor Actor, float Weight, string Factors)>();
            var seen = new HashSet<int>();

            var candidates = tm.interpersonalActionInfo?.actorIsNotCharacters;
            if (candidates != null)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    var cand = candidates[i];
                    if (cand == null) continue;

                    int ci = cand.charasGameParam?.Index ?? -1;
                    if (ci < 0) continue;
                    if (ci == actorIndex) continue;
                    if (!seen.Add(ci)) continue;

                    var ai = GameChara.FindCharaAI(cand);
                    if (ai == null)
                    {
                        Plugin.DebugInfo($"[Blackmail DEBUG] consider #{ci} -> skip: no AI");
                        continue;
                    }

                    var aiCtrl = ai.BehaviourCtrl;
                    if (aiCtrl == null)
                    {
                        Plugin.DebugInfo($"[Blackmail DEBUG] consider #{ci} -> skip: no BehaviourCtrl");
                        continue;
                    }

                    var tree = aiCtrl.behaviorTreeCtrl;
                    if (tree == null)
                    {
                        Plugin.DebugInfo($"[Blackmail DEBUG] consider #{ci} -> skip: no behavior tree");
                        continue;
                    }

                    var target = ai.charaData;
                    if (target == null)
                    {
                        Plugin.DebugInfo($"[Blackmail DEBUG] consider #{ci} -> skip: no charaData");
                        continue;
                    }

                    if (!Plugin.IgnoreTargetBusy)
                    {
                        if ((int)tree.actionMode == 2)
                        {
                            Plugin.DebugInfo($"[Blackmail DEBUG] consider #{ci} -> skip: actionMode=2");
                            continue;
                        }
                        if (GameChara.IsDontTouch(target))
                        {
                            Plugin.DebugInfo($"[Blackmail DEBUG] consider #{ci} -> skip: DontTouch");
                            continue;
                        }
                    }

                    bool ok = TargetJudgement.IsAllowed(tm, actor, target, commandID, out string candReason);
                    if (!ok)
                    {
                        Plugin.DebugInfo(
                            $"[Blackmail DEBUG] consider {TargetListDebug.Label(target)} -> skip: {candReason}");
                        continue;
                    }

                    var (weight, factors) = TargetScore.Calculate(tm, actor, target, commandID);
                    Plugin.DebugInfo(
                        $"[Blackmail DEBUG] consider {TargetListDebug.Label(target)} " +
                        $"-> weight={weight:0.##} [{factors}]");
                    if (weight > 0f) eligible.Add((target, weight, factors));
                }
            }

            if (eligible.Count == 0)
            {
                reason = "no eligible target";
                return null;
            }

            double total = 0;
            for (int i = 0; i < eligible.Count; i++) total += eligible[i].Weight;

            double roll = Random.Shared.NextDouble() * total;
            int pick = eligible.Count - 1;
            for (int i = 0; i < eligible.Count; i++)
            {
                double w = eligible[i].Weight;
                if (roll < w) { pick = i; break; }
                roll -= w;
            }

            var chosen = eligible[pick].Actor;
            reason = $"{TargetListDebug.Label(chosen)}: weight={eligible[pick].Weight:0.##} " +
                     $"[{eligible[pick].Factors}]; pool={eligible.Count}";
            return chosen;
        }
    }
}
