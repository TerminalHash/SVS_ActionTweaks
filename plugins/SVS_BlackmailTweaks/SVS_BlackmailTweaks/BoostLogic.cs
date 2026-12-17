#nullable enable
using System;
using System.Collections.Generic;
using SV;

namespace SVS_BlackmailTweaks
{
    /// <summary>
    /// Proportional boost for the blackmail usage commands 79/80/81.
    ///
    /// The selection pipeline hands us the already-built command lottery
    /// (<c>manager.calcTable</c>) and the vanilla winner. We scale only the
    /// weights of 79/80/81, then re-roll the same lottery. Everything else —
    /// story preemptions, kiss/hug entries, the other directions' commands —
    /// keeps its relative weight, which is what makes this a re-weight and not
    /// an override.
    ///
    /// No-op when none of the three is eligible (calcTable only contains
    /// commands whose activation gates already passed).
    /// </summary>
    internal static class BoostLogic
    {
        internal static readonly int[] Commands = { 79, 80, 81 };

        internal static bool IsBlackmailCommand(int commandID)
            => Array.IndexOf(Commands, commandID) >= 0;

        // Individuality indices used for the optional bonuses.
        internal static class Trait
        {
            internal const int Schemer = 31;
            internal const int Evil = 36;
        }

        // Same ceiling the game applies to a command weight (LimitCalc).
        private const float MaxWeight = 500000f;

        // Ceiling for the combined config factor (global × per-command × bonuses).
        private const float MaxFactor = 50f;

        internal static (int id, float weight)? Apply(
            ThinkingManager manager, SaveData.Actor actor, int id, float weight)
        {
            int actorIndex = actor?.charasGameParam?.Index ?? -1;
            var table = manager?.calcTable;
            if (table == null)
            {
                BoostState.Clear(actorIndex);
                return null;
            }

            // The player's own selection is not an NPC decision.
            if (actor == null || actor.charasGameParam?.isPC == true)
            {
                BoostState.Clear(actorIndex);
                return null;
            }

            // Command 96 belongs to SVS_HInviteTweaks; never re-roll over an
            // invite that the vanilla roll (or that plugin) already chose.
            if (id == 96)
            {
                BoostState.Clear(actorIndex);
                return null;
            }

            // Nothing to scale: none of the three is in this direction's pool.
            if (!AnyEligible(table))
            {
                BoostState.Clear(actorIndex);
                return null;
            }

            bool schemer = IsActive(actor, Trait.Schemer);
            bool evil = IsActive(actor, Trait.Evil);
            bool horny = IsHorny(actor);

            float global = Plugin.Multiplier.Value;
            float f79 = Factor(global, Plugin.Multiplier79.Value);
            float f80 = Factor(global, Plugin.Multiplier80.Value);
            float f81 = Factor(global, Plugin.Multiplier81.Value);

            if (schemer)
            {
                float bonus = Plugin.SchemerBonus.Value;
                f79 *= bonus; f80 *= bonus; f81 *= bonus;
            }
            if (evil)
            {
                float bonus = Plugin.EvilBonus.Value;
                f79 *= bonus; f80 *= bonus; f81 *= bonus;
            }
            if (horny)
            {
                float bonus = Plugin.HornyBonus.Value;
                f80 *= bonus; f81 *= bonus;
            }

            f79 = Math.Min(f79, MaxFactor);
            f80 = Math.Min(f80, MaxFactor);
            f81 = Math.Min(f81, MaxFactor);

            // Keys snapshot: we rewrite values in place, never the collection.
            var keys = new List<int>(table.Count);
            foreach (var kv in table) keys.Add(kv.Key);

            bool changed = false;
            changed |= Scale(table, 79, f79);
            changed |= Scale(table, 80, f80);
            changed |= Scale(table, 81, f81);

            // Optional forcing in the HInviteTweaks style: a chance roll per
            // eligible decision. On success the winner is forced from 79/80/81
            // using the boosted weights; on failure the normal boost path runs.
            int winner = -1;
            bool forced = false;
            int forceRoll = -1;
            int forceChance = Plugin.ForceChance.Value;
            if (forceChance > 0)
            {
                forceRoll = Random.Shared.Next(100);
                if (forceRoll < forceChance)
                {
                    winner = PickEligible(table);
                    forced = winner >= 0;
                }
            }

            if (!forced)
            {
                if (!changed)
                {
                    BoostState.Clear(actorIndex);
                    return null;
                }

                winner = ReRoll(table, keys);
            }

            if (winner < 0)
            {
                BoostState.Clear(actorIndex);
                return null;
            }

            // The target-stage picker only replaces the target when one of the
            // boosted blackmail commands actually won this decision.
            if (IsBlackmailCommand(winner))
                BoostState.Mark(actorIndex, winner);
            else
                BoostState.Clear(actorIndex);

            float newWeight = table[winner];

            if (Plugin.Verbose)
            {
                string forceText = forceChance > 0
                    ? $" force={forceChance}% roll={forceRoll} forced={forced}"
                    : "";
                Plugin.Log.LogInfo(
                    $"[Blackmail] actor={Label(actor)} schemer={schemer} evil={evil} horny={horny}{forceText} " +
                    $"vanilla={id}({weight:0.##}) -> {winner}({newWeight:0.##}) | {TableText(table, keys)}");
            }

            return (winner, newWeight);
        }

        private static int PickEligible(Il2CppSystem.Collections.Generic.Dictionary<int, float> table)
        {
            double total = 0;
            foreach (int command in Commands)
                if (table.ContainsKey(command) && table[command] > 0f) total += table[command];
            if (total <= 0) return -1;

            double roll = Random.Shared.NextDouble() * total;
            int last = -1;
            foreach (int command in Commands)
            {
                if (!table.ContainsKey(command)) continue;
                float w = table[command];
                if (w <= 0f) continue;
                last = command;
                if (roll < w) return command;
                roll -= w;
            }
            return last;
        }

        private static bool AnyEligible(Il2CppSystem.Collections.Generic.Dictionary<int, float> table)
        {
            foreach (int command in Commands)
                if (table.ContainsKey(command) && table[command] > 0f) return true;
            return false;
        }

        private static bool Scale(Il2CppSystem.Collections.Generic.Dictionary<int, float> table, int command, float factor)
        {
            if (factor <= 1f) return false;
            if (!table.ContainsKey(command)) return false;

            float current = table[command];
            if (current <= 0f) return false;

            float scaled = Math.Min(current * factor, MaxWeight);
            if (scaled <= current) return false;

            table[command] = scaled;
            return true;
        }

        private static float Factor(float global, float perCommand)
            => global * perCommand;

        private static int ReRoll(Il2CppSystem.Collections.Generic.Dictionary<int, float> table, List<int> keys)
        {
            double total = 0;
            foreach (int key in keys) total += table[key];

            if (total <= 0) return -1;

            double roll = Random.Shared.NextDouble() * total;
            foreach (int key in keys)
            {
                roll -= table[key];
                if (roll <= 0) return key;
            }
            return keys[keys.Count - 1];
        }

        private static bool IsActive(SaveData.Actor actor, int trait)
        {
            try { return actor.charFile?.GameParameter?.individuality?.IsActive(trait) == true; }
            catch { return false; }
        }

        private static bool IsHorny(SaveData.Actor actor)
        {
            try
            {
                return actor.charasGameParam?.state?.State == SaveData.StateParameter.StateKind.RUT;
            }
            catch { return false; }
        }

        private static string Label(SaveData.Actor actor)
        {
            try
            {
                int index = actor.charasGameParam?.Index ?? -1;
                string name = actor.Name ?? "";
                return string.IsNullOrEmpty(name) ? $"#{index}" : $"{name}#{index}";
            }
            catch { return "?"; }
        }

        private static string TableText(Il2CppSystem.Collections.Generic.Dictionary<int, float> table, List<int> keys)
        {
            var parts = new List<string>(keys.Count);
            foreach (int key in keys) parts.Add($"{key}:{table[key]:0.##}");
            return string.Join(",", parts);
        }
    }
}
