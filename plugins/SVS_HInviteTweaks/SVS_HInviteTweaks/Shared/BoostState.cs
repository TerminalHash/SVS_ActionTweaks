#nullable enable
using System.Collections.Generic;

namespace SVS_HInviteTweaks
{
    /// <summary>
    /// Actors whose command-96 selection is pending a target call. Keyed by
    /// actor index so an unrelated target call cannot consume the boost.
    /// </summary>
    internal static class BoostState
    {
        private static readonly HashSet<int> Actors = new();

        internal static void Mark(int actorIndex)
        {
            if (actorIndex >= 0) Actors.Add(actorIndex);
        }

        internal static void Clear() => Actors.Clear();

        internal static void Clear(int actorIndex)
        {
            if (actorIndex >= 0) Actors.Remove(actorIndex);
        }

        internal static bool IsPending(int actorIndex)
            => actorIndex >= 0 && Actors.Contains(actorIndex);

        internal static void Consume(int actorIndex)
        {
            if (actorIndex >= 0) Actors.Remove(actorIndex);
        }
    }
}
