#nullable enable
using System;

namespace SVS_HInviteTweaks
{
    /// <summary>
    /// Plugin-side target judgement for a boosted command 96. Relationship,
    /// clothing, sex and orientation gates only; candidate discovery lives in
    /// <see cref="CandidateSelector"/>.
    /// </summary>
    internal static class TargetJudgement
    {
        internal static bool IsAllowed(SaveData.Actor actor, SaveData.Actor target, out string reason)
        {
            reason = "";
            try
            {
                int actorIndex = actor.charasGameParam.Index;
                int targetIndex = target.charasGameParam.Index;

                bool lover = actor.charasGameParam.memory.IsLoversContainsID(targetIndex)
                          || target.charasGameParam.memory.IsLoversContainsID(actorIndex);

                var fav = actor.charasGameParam.sensitivity.GetInfoFromID(targetIndex);
                var counts = fav?.longSensitivityCounts;
                int love = counts != null && counts.Length > 0 ? counts[0] : -1;
                int friend = counts != null && counts.Length > 1 ? counts[1] : -1;
                int virtue = target.charFile?.GameParameter?.lvChastity ?? -1;

                bool relationshipOk;
                string rule;

                // High; Very High
                if (virtue >= 3)
                {
                    relationshipOk = lover && love >= 21;
                    rule = "virtue>=3: lover & love>=21";
                }
                // Normal
                else if (virtue == 2)
                {
                    relationshipOk = lover || love >= 20 || friend >= 20;
                    rule = "virtue=2: lover or love>=20 or friend >=20";
                }
                // Low
                else if (virtue == 1)
                {
                    relationshipOk = love >= 10 || friend >= 15;
                    rule = "virtue=1: love>=10 | friend>=15";
                }
                // Lowest
                else if (virtue == 0)
                {
                    relationshipOk = love > 5 || friend > 10;
                    rule = "virtue=0: love>5 | friend>10";
                }
                else
                {
                    relationshipOk = false;
                    rule = "virtue unknown";
                }

                bool undressed = target.chaCtrl?.data?.Status?.coordinateType == 2;
                int actorSex = actor.charFile?.Parameter?.sex ?? -1;
                int targetSex = target.charFile?.Parameter?.sex ?? -1;
                bool sexOk = actorSex != 0 || targetSex != 0;

                int actorOrientation = actor.charFile?.GameParameter?.sexualTarget ?? -1;
                int targetOrientation = target.charFile?.GameParameter?.sexualTarget ?? -1;
                bool orientationCheckDisabled = Plugin.GetOrientationCheckBypass;
                bool orientationMatching;

                if (!orientationCheckDisabled)
                {
                    orientationMatching =
                        IsOrientationMatches(actorOrientation, actorSex, targetSex) &&
                        IsOrientationMatches(targetOrientation, targetSex, actorSex);
                }
                else
                {
                    orientationMatching = true;
                }

                bool allowed = relationshipOk && !undressed && sexOk && orientationMatching;
                reason = $"virtue={virtue} love={love} friend={friend} lover={lover} [{rule}] " +
                         $"undressed={undressed} sex={actorSex}/{targetSex} sexOk={sexOk} " +
                         $"orientation={actorOrientation}/{targetOrientation} orientationMatching={orientationMatching} " +
                         $"-> {(allowed ? "allowed" : "blocked")}";
                return allowed;
            }
            catch (Exception ex)
            {
                reason = $"check failed: {ex.Message}";
                return false;
            }
        }

        private static bool IsOrientationMatches(int orientation, int actorSex, int targetSex)
        {
            bool sameSex = actorSex == targetSex;

            switch (orientation)
            {
                case 0: // hetero
                    return !sameSex;
                case 1: // leans hetero
                    return !sameSex || Random.Shared.Next(100) < Plugin.GetOrientationRandomChance;
                case 2: // bisexual
                    return true;
                case 3: // leans homo
                    return sameSex || Random.Shared.Next(100) < Plugin.GetOrientationRandomChance;
                case 4: // homo
                    return sameSex;
                default: // unknown -> reject
                    return false;
            }
        }
    }
}
