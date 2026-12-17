#nullable enable
using System.Collections.Generic;

namespace SVS_BlackmailTweaks
{
    /// <summary>
    /// Actors whose boosted blackmail command is waiting for its target call.
    /// Keyed by actor index and command id so an unrelated target call cannot
    /// consume the boost.
    /// </summary>
    internal static class BoostState
    {
        private static readonly Dictionary<int, int> Pending = new();

        internal static void Mark(int actorIndex, int commandID)
        {
            if (actorIndex >= 0 && commandID >= 0) Pending[actorIndex] = commandID;
        }

        internal static bool IsPending(int actorIndex, int commandID)
            => actorIndex >= 0 && Pending.TryGetValue(actorIndex, out int cmd) && cmd == commandID;

        internal static void Consume(int actorIndex, int commandID)
        {
            if (IsPending(actorIndex, commandID)) Pending.Remove(actorIndex);
        }

        internal static void Clear(int actorIndex)
        {
            if (actorIndex >= 0) Pending.Remove(actorIndex);
        }

        internal static void Clear() => Pending.Clear();
    }
}
