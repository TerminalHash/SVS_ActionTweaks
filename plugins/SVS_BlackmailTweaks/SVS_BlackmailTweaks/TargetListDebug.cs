#nullable enable
using System;
using System.Text;
using SV;

namespace SVS_BlackmailTweaks
{
    /// <summary>
    /// Advanced-debug dump of the vanilla target candidate list for the
    /// blackmail usage commands. Logs every candidate that the target picker
    /// visited, whether it made it into calcTable, and with what weight.
    /// </summary>
    internal static class TargetListDebug
    {
        internal static void Log(ThinkingManager manager, SaveData.Actor? actor, int commandID, int result)
        {
            if (!Plugin.AggressiveVerbose) return;

            try
            {
                int actorIndex = actor?.charasGameParam?.Index ?? -1;
                string actorLabel = Label(actor);
                var table = manager?.calcTable;

                Plugin.DebugInfo(
                    $"[Blackmail DEBUG] target start cmd={commandID} actor={actorLabel} actorIndex={actorIndex} " +
                    $"rolled={result} table={TableText(table)}");

                var candidates = manager?.interpersonalActionInfo?.actorIsNotCharacters;
                if (candidates == null)
                {
                    Plugin.DebugInfo("[Blackmail DEBUG] target candidates=(null)");
                    return;
                }

                for (int i = 0; i < candidates.Count; i++)
                {
                    var cand = candidates[i];
                    if (cand == null)
                    {
                        Plugin.DebugInfo($"[Blackmail DEBUG] target[{i}] null");
                        continue;
                    }

                    int idx = cand.charasGameParam?.Index ?? -1;
                    bool isPc = cand.charasGameParam?.isPC == true;
                    bool inPool = false;
                    float weight = 0f;
                    if (table != null && idx >= 0 && table.ContainsKey(idx))
                    {
                        inPool = true;
                        weight = table[idx];
                    }

                    string selected = idx == result ? " selected" : "";
                    Plugin.DebugInfo(
                        $"[Blackmail DEBUG] target[{i}] {Label(cand)} index={idx} isPC={isPc} " +
                        $"inPool={inPool} weight={weight:0.##}{selected}");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[Blackmail DEBUG] target list failed: {ex.Message}");
            }
        }

        internal static string Label(SaveData.Actor? actor)
        {
            if (actor == null) return "null";
            int index = -1;
            try { index = actor.charasGameParam?.Index ?? -1; } catch { }
            string name = "";
            try { name = actor.Name ?? ""; } catch { }
            string role = "";
            try { role = actor.charasGameParam?.isPC == true ? "(PC)" : "(NPC)"; } catch { }
            return string.IsNullOrEmpty(name) ? $"#{index}{role}" : $"{name}#{index}{role}";
        }

        internal static string TableText(Il2CppSystem.Collections.Generic.Dictionary<int, float>? table)
        {
            if (table == null) return "(null)";
            var sb = new StringBuilder();
            foreach (var kv in table)
            {
                if (sb.Length != 0) sb.Append(", ");
                sb.Append(kv.Key).Append('=').Append(kv.Value.ToString("0.##"));
            }
            return sb.Length == 0 ? "(empty)" : sb.ToString();
        }
    }
}
