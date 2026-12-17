#nullable enable
using System;

namespace SVS_HInviteTweaks
{
    /// <summary>
    /// Command-96 H-branch decision. Both vanilla consumers — <c>HFlagON</c>
    /// and <c>RoomMidst</c> — read the target map's atmosphere, so forcing that
    /// one value keeps the scenario branch and the room sub-ADV consistent.
    /// </summary>
    internal static class HBranchLogic
    {
        /// <summary>
        /// Returns the log line to emit, or null when the atmosphere manager is
        /// unavailable (the hook stays silent in that case).
        /// </summary>
        internal static string? Evaluate(int mapID, SaveData.CharactersGameParameter p1)
        {
            var atmo = SV.AtmosphereAndBGMManager.Instance;
            if (atmo == null) return null;

            int before = atmo.GetMapAtmospher(mapID);
            bool addH = false;
            try { addH = Manager.GameSystem.IsAddH; } catch { }
            bool registered = false;
            try
            {
                registered = atmo.atmospherTable?.ContainsKey(mapID) == true
                          && atmo.atmosphereTimer?.ContainsKey(mapID) == true;
            }
            catch { }

            bool horny = false;
            try
            {
                horny = p1.state?.State == SaveData.StateParameter.StateKind.RUT;
            }
            catch { }

            int chance = Plugin.GetHBranchChance;
            int hornyChance = Plugin.GetHBranchHornyChance;
            int roll = chance > 0 ? Random.Shared.Next(100) : -1;
            int hornyRoll = horny && hornyChance > 0 ? Random.Shared.Next(100) : -1;
            bool already = before == 0;
            bool mainHit = chance > 0 && roll < chance;
            bool hornyHit = horny && hornyChance > 0 && hornyRoll < hornyChance;
            bool force = !already && addH && registered && (mainHit || hornyHit);

            if (force)
            {
                atmo.ChangeBgm(mapID, SV.AtmosphereAndBGMManager.Atmosphere.H, true, true);
                string how = mainHit ? "main roll" : "horny bonus";
                return $"[HInvite] HFlagON cmd=96 map={mapID} atmo={before}->" +
                       $"{atmo.GetMapAtmospher(mapID)} isAddH={addH} horny={horny} " +
                       $"roll={roll}/{chance} hornyRoll={hornyRoll}/{hornyChance} " +
                       $"-> forced H ({how}).";
            }

            string why = !addH ? "IsAddH=false"
                : already ? "already H"
                : !registered ? "map not registered"
                : (chance <= 0 && (!horny || hornyChance <= 0)) ? "chances disabled"
                : "rolls failed";
            return $"[HInvite] HFlagON cmd=96 map={mapID} atmo={before} " +
                   $"isAddH={addH} horny={horny} " +
                   $"roll={roll}/{chance} hornyRoll={hornyRoll}/{hornyChance} " +
                   $"-> vanilla ({why}).";
        }
    }
}
