#nullable enable
using System;
using SV;

namespace SVS_BlackmailTweaks
{
    /// <summary>
    /// Plugin-side target judgement for a boosted blackmail command 79/80/81.
    /// Each rule is one plain if block, so a new case can be added by hand
    /// here. Candidate discovery (self, busy, DontTouch) lives in
    /// <see cref="CandidateSelector"/>.
    /// </summary>
    internal static class TargetJudgement
    {
        internal static bool IsAllowed(
            ThinkingManager tm,
            SaveData.Actor actor,
            SaveData.Actor target,
            int commandID,
            out string reason)
        {
            reason = "";
            try
            {
                int actorIndex = actor.charasGameParam?.Index ?? -1;
                int targetIndex = target.charasGameParam?.Index ?? -1;

                // Never target the actor itself.
                if (targetIndex == actorIndex)
                {
                    reason = "self";
                    return false;
                }

                // Story / fixed characters are not valid targets.
                if (target.fixCharaID != 0)
                {
                    reason = $"fixCharaID={target.fixCharaID}";
                    return false;
                }

                // Target currently in a rape H scene.
                if (target.charasGameParam?.isHActiveRape == true ||
                    target.charasGameParam?.isHPassiveRape == true)
                {
                    reason = "in rape H";
                    return false;
                }

                var mem = actor.charasGameParam?.memory;
                if (mem == null)
                {
                    reason = "actor memory=null";
                    return false;
                }

                // The command only exists while the actor blackmails somebody (0x129).
                var active = mem.activeWeaks;
                if (active == null || !active.Contains(targetIndex))
                {
                    reason = "not in activeWeaks";
                    return false;
                }

                // Do not pick someone who blackmails the actor back (0x12C).
                var passive = mem.passiveWeaks;
                if (passive != null && passive.Contains(targetIndex))
                {
                    reason = "in passiveWeaks";
                    return false;
                }

                // Target sex/orientation restrictions for 80/81:
                // - male -> male is forbidden unless the gay-male option is on;
                // - a Hetero female actor cannot target a female unless the
                //   hetero-female option is on;
                // - a Homo male actor cannot target a female unless the gay-male
                //   females option is on.
                if (commandID == 80 || commandID == 81)
                {
                    int actorSex = actor.charFile?.Parameter?.sex ?? -1;
                    int targetSex = target.charFile?.Parameter?.sex ?? -1;
                    int orientation = actor.charFile?.GameParameter?.sexualTarget ?? -1;
                    if (actorSex == 0 && targetSex == 0 && !Plugin.AllowGayMaleBlackmailingEnabled)
                    {
                        reason = "male-male forbidden for 80/81";
                        return false;
                    }
                    if (actorSex > 0 && targetSex > 0 && orientation == 0 &&
                        !Plugin.AllowHeteroFemaleFemalesEnabled)
                    {
                        reason = "hetero female -> female forbidden for 80/81";
                        return false;
                    }
                    if (actorSex == 0 && targetSex > 0 && orientation == 4 &&
                        !Plugin.AllowGayMaleFemalesEnabled)
                    {
                        reason = "homo male -> female forbidden for 80/81";
                        return false;
                    }
                }

                // 0x11C / 0x122: target refused more than once / was asked
                // more than once for this command. The multiplier is read from
                // the vanilla row so another plugin's global tweak of those
                // slots is inherited; a zero removes the candidate.
                if (ExcludedByHistory(tm, mem, targetIndex, commandID, out string history))
                {
                    reason = history;
                    return false;
                }

                reason = "ok";
                return true;
            }
            catch (Exception ex)
            {
                reason = $"check failed: {ex.Message}";
                return false;
            }
        }

        private static bool ExcludedByHistory(
            ThinkingManager tm,
            SaveData.MemoryParameter mem,
            int targetIndex,
            int commandID,
            out string reason)
        {
            reason = "";
            var table = mem.activeCommand?.OneTimeTable;
            if (table == null || !table.TryGetValue(targetIndex, out var cc) || cc == null) return false;

            var entry = cc.Get(commandID);
            if (entry == null) return false;

            if (entry.No > 1 && TargetScore.RowRate(tm, commandID, 0x11C) <= 0f)
            {
                reason = "refused>1 (0x11C=0)";
                return true;
            }
            if (entry.Count > 1 && TargetScore.RowRate(tm, commandID, 0x122) <= 0f)
            {
                reason = "asked>1 (0x122=0)";
                return true;
            }
            return false;
        }
    }
}
