#nullable enable
using System;
using System.Collections.Generic;
using SV;

namespace SVS_BlackmailTweaks
{
    /// <summary>
    /// Simple weighted score for one eligible candidate of a boosted
    /// 79/80/81 target pick. Each factor is one plain if block so a new rule
    /// can be added by hand. Reachability filters live in
    /// <see cref="TargetJudgement"/>.
    /// </summary>
    internal static class TargetScore
    {
        internal static (float weight, string factors) Calculate(
            ThinkingManager tm, SaveData.Actor actor, SaveData.Actor target, int commandID)
        {
            float score = 1f;
            var log = new List<string>();

            void Add(string name, float factor)
            {
                score *= factor;
                log.Add($"{name}x{factor:0.##}");
            }

            try
            {
                int actorIndex = actor.charasGameParam?.Index ?? -1;
                int targetIndex = target.charasGameParam?.Index ?? -1;

                var info = actor.charasGameParam?.sensitivity?.GetInfoFromID(targetIndex);
                var ranks = info?.ranks;
                if (ranks != null)
                {
                    if (ranks.Length > 0 && (int)ranks[0] == 2) Add("loveHigh", 200f);
                    if (ranks.Length > 0 && (int)ranks[0] == 1) Add("loveMiddle", 100f);
                    if (ranks.Length > 1 && (int)ranks[1] == 2) Add("friendHigh", 60f);
                    if (ranks.Length > 1 && (int)ranks[1] == 1) Add("friendMiddle", 60f);
                    if (ranks.Length > 3 && (int)ranks[3] > 0) Add("hate", 100f);
                    if (ranks.Length > 2 && (int)ranks[2] > 0)
                    {
                        if (commandID == 79) Add("distant79", 10f);
                        else Add("distant", Plugin.DistantPenalty.Value);
                    }

                    bool anyRank = false;
                    for (int i = 0; i < ranks.Length; i++)
                    {
                        if ((int)ranks[i] >= 1) { anyRank = true; break; }
                    }
                    if (!anyRank) Add("noRank", 60f);
                }

                bool mismatch = IsOrientationMismatch(actor, target);
                if (mismatch) Add("orientation", Plugin.OrientationPenalty.Value);

                if ((commandID == 80 || commandID == 81) &&
                    IsLeansHetero(actor) && IsFemale(actor) && IsFemale(target))
                    Add("leansHeteroFemale", 0.5f);

                if ((commandID == 80 || commandID == 81) && IsLeansHomo(actor) && IsMale(actor) && IsFemale(target))
                    Add("leansHomoMaleFemale", 0.5f);

                if ((commandID == 80 || commandID == 81) && IsLeansHomo(actor) && IsFemale(actor) &&
                    IsFemale(target) && IsHeteroOrLeansHetero(target))
                    Add("leansHomoFemaleFemale", 0.5f);

                if ((commandID == 80 || commandID == 81) && IsBisexual(actor) && IsFemale(actor) && IsFemale(target))
                    Add("bisexualFemaleFemale", 0.2f);

                if (CorrelationIsBlocked(actor, targetIndex))
                    Add("correlation", Plugin.CorrelationPenalty.Value);

                if (HasEstrangedLog(actor, actorIndex, targetIndex))
                    Add("estranged", Plugin.EstrangedPenalty.Value);

                if (HasAvoidedLog(actor, targetIndex))
                    Add("avoided", Plugin.AvoidedPenalty.Value);

                if (info?.mostRanks != null &&
                    (info.mostRanks.Contains(3) || info.mostRanks.Contains(2)))
                    Add("dislikeMost", 0.5f);

                if (IsMasochist(target)) Add("masochist", 10f);

                // Row positive slots.
                if (!mismatch)
                {
                    float rate123 = RowRate(tm, commandID, 0x123);
                    if (rate123 != 1f) Add("row123", rate123);
                }
                if (WasBlackmailedBefore(actor, targetIndex))
                {
                    float rate124 = RowRate(tm, commandID, 0x124);
                    if (rate124 != 1f) Add("row124", rate124);
                }

                // 0x11C / 0x122: when the history condition is true, the row
                // multiplier is applied as-is. A zero was already filtered out
                // by TargetJudgement so another plugin's positive rate still
                // weights the candidate here.
                var history = actor.charasGameParam?.memory?.activeCommand?.OneTimeTable;
                if (history != null && history.TryGetValue(targetIndex, out var cc) && cc != null)
                {
                    var entry = cc.Get(commandID);
                    if (entry != null)
                    {
                        if (entry.No > 1)
                        {
                            float rate = RowRate(tm, commandID, 0x11C);
                            if (rate > 0f && rate != 1f) Add("refused", rate);
                        }
                        if (entry.Count > 1)
                        {
                            float rate = RowRate(tm, commandID, 0x122);
                            if (rate > 0f && rate != 1f) Add("asked", rate);
                        }
                    }
                }

                if (score < 1f) score = 1f;
                if (score > 500000f) score = 500000f;
            }
            catch (Exception ex)
            {
                log.Add($"scoreError={ex.Message}");
            }

            return (score, log.Count == 0 ? "none" : string.Join(" ", log));
        }

        internal static float RowRate(ThinkingManager tm, int commandID, int slot)
        {
            try
            {
                var table = tm?.interpersonalCommandTargetTable;
                if (table == null || !table.TryGetValue(commandID, out var data)) return 1f;
                var lists = data?.lists;
                if (lists == null || lists.Count == 0) return 1f;
                var rates = lists[0]?.rates;
                if (rates == null || slot < 0 || slot >= rates.Count) return 1f;
                return rates[slot];
            }
            catch { return 1f; }
        }

        private static bool IsMasochist(SaveData.Actor target)
        {
            try
            {
                return target.charFile?.GameParameter?.individuality?.IsActive(35) == true;
            }
            catch { return false; }
        }

        private static bool IsFemale(SaveData.Actor actor)
        {
            try { return (actor.charFile?.Parameter?.sex ?? -1) > 0; }
            catch { return false; }
        }

        private static bool IsLeansHetero(SaveData.Actor actor)
        {
            try { return (actor.charFile?.GameParameter?.sexualTarget ?? -1) == 1; }
            catch { return false; }
        }

        private static bool IsLeansHomo(SaveData.Actor actor)
        {
            try { return (actor.charFile?.GameParameter?.sexualTarget ?? -1) == 3; }
            catch { return false; }
        }

        private static bool IsBisexual(SaveData.Actor actor)
        {
            try { return (actor.charFile?.GameParameter?.sexualTarget ?? -1) == 2; }
            catch { return false; }
        }

        private static bool IsHeteroOrLeansHetero(SaveData.Actor actor)
        {
            try
            {
                int orientation = actor.charFile?.GameParameter?.sexualTarget ?? -1;
                return orientation == 0 || orientation == 1;
            }
            catch { return false; }
        }

        private static bool IsMale(SaveData.Actor actor)
        {
            try { return (actor.charFile?.Parameter?.sex ?? -1) == 0; }
            catch { return false; }
        }

        private static bool IsOrientationMismatch(SaveData.Actor actor, SaveData.Actor target)
        {
            try
            {
                int orientation = actor.charFile?.GameParameter?.sexualTarget ?? -1;
                int actorSex = actor.charFile?.Parameter?.sex ?? -1;
                int targetSex = target.charFile?.Parameter?.sex ?? -1;
                if (orientation < 0 || actorSex < 0 || targetSex < 0) return false;

                var table = SimulationDefine.SextualTargets;
                if (table == null || orientation >= table.Count) return false;
                var row = table[orientation];
                int sameSex = actorSex == targetSex ? 1 : 0;
                return row != null && sameSex < row.Count && row[sameSex] == -1;
            }
            catch { return false; }
        }

        private static bool CorrelationIsBlocked(SaveData.Actor actor, int targetIndex)
        {
            try
            {
                var table = actor.charasGameParam?.correlationTable;
                return table != null && table.TryGetValue(targetIndex, out int value) && value == 2;
            }
            catch { return false; }
        }

        private static bool HasEstrangedLog(SaveData.Actor actor, int actorIndex, int targetIndex)
        {
            try
            {
                var mem = actor.charasGameParam?.memory;
                return mem != null && mem.Check_ValA(
                    (SaveData.LogInfo.LogType)0x36,
                    (SaveData.LogInfo.LogCheckTime)2,
                    0, -1, actorIndex, targetIndex);
            }
            catch { return false; }
        }

        private static bool HasAvoidedLog(SaveData.Actor actor, int targetIndex)
        {
            try
            {
                var mem = actor.charasGameParam?.memory;
                return mem != null && mem.Check_Charas(
                    (SaveData.LogInfo.LogType)0x44,
                    (SaveData.LogInfo.LogCheckTime)1,
                    targetIndex);
            }
            catch { return false; }
        }

        private static bool WasBlackmailedBefore(SaveData.Actor actor, int targetIndex)
        {
            try
            {
                var dead = actor.charasGameParam?.memory?.activeCommand?.DeadTable;
                if (dead == null || !dead.TryGetValue(targetIndex, out var cc) || cc == null) return false;
                return cc.GetCommandCount(79, 0) > 0
                    || cc.GetCommandCount(80, 0) > 0
                    || cc.GetCommandCount(81, 0) > 0;
            }
            catch { return false; }
        }
    }
}
