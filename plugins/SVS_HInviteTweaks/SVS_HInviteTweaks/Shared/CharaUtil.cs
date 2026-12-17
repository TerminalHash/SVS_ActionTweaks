#nullable enable
using System.Text;
using SV;

namespace SVS_HInviteTweaks
{
    /// <summary>
    /// Shared reads and labels that do not belong to one hook. Best-effort:
    /// unreadable state yields a sentinel instead of throwing.
    /// </summary>
    internal static class CharaUtil
    {
        internal static string ActorLabel(SaveData.Actor? actor)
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

        internal static string TableText(Il2CppSystem.Collections.Generic.Dictionary<int, float> table)
        {
            var sb = new StringBuilder();
            foreach (var kv in table)
            {
                if (sb.Length != 0) sb.Append(", ");
                sb.Append(kv.Key).Append('=').Append(kv.Value.ToString("0.##"));
            }
            return sb.ToString();
        }

        internal static int CurrentDirection()
        {
            try
            {
                return ThinkingManager.Instance?.interpersonalActionInfo?.actor
                    ?.charasGameParam?.thinkingPropertyTemp?.directionInterpersonalBehavior ?? -1;
            }
            catch { return -1; }
        }
    }
}
