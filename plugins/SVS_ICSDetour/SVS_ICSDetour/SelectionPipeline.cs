#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using SV;

namespace SVS_ICSDetour
{
    /// <summary>
    /// Single native detour on <c>ThinkingManager.InterpersonalCommandSelection</c>
    /// with an ordered handler chain.
    ///
    /// The method returns <c>ValueTuple&lt;int,float&gt;</c>, which Harmony cannot
    /// safely rewrite, so it is hooked natively. After the vanilla roll each
    /// handler sees the current winner and may replace it; returning
    /// <c>null</c> keeps the current value. Handlers run on the game thread,
    /// in ascending priority, and see the previous handler's result.
    ///
    /// <c>manager.calcTable</c> is live at handler time: it holds every
    /// eligible command and its weight for this decision.
    /// </summary>
    public static class SelectionPipeline
    {
        /// <summary>Replacement result, or null to keep the current one.</summary>
        public delegate (int id, float weight)? Handler(
            ThinkingManager manager, SaveData.Actor actor, int id, float weight);

        /// <summary>Receives handler failures; set by the owning plugin's logger.</summary>
        public static Action<string>? Warn;

        private sealed class Entry
        {
            internal readonly Handler Callback;
            internal readonly int Priority;
            internal readonly string Name;

            internal Entry(Handler callback, int priority)
            {
                Callback = callback;
                Priority = priority;
                Name = callback.Method.DeclaringType?.Name + "." + callback.Method.Name;
            }
        }

        private static readonly List<Entry> Handlers = new();
        private static IDisposable? _detour;
        private static SelectionDelegate? _original;
        private static bool _installed;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate ulong SelectionDelegate(IntPtr self, IntPtr actor);

        /// <summary>Register a handler. Returns a subscription that removes it.</summary>
        public static IDisposable Subscribe(Handler handler, int priority = 0)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            var entry = new Entry(handler, priority);
            Handlers.Add(entry);
            Handlers.Sort((a, b) => a.Priority.CompareTo(b.Priority));

            try { EnsureInstalled(); }
            catch
            {
                Handlers.Remove(entry);
                throw;
            }
            return new Subscription(entry);
        }

        public static bool IsInstalled => _installed;

        private static void EnsureInstalled()
        {
            if (_installed) return;

            var method = AccessTools.Method(
                typeof(ThinkingManager),
                nameof(ThinkingManager.InterpersonalCommandSelection),
                new[] { typeof(SaveData.Actor) })
                ?? throw new InvalidOperationException(
                    "ThinkingManager.InterpersonalCommandSelection(SaveData.Actor) not found");

            IntPtr pointer = NativeDetour.Resolve(method);
            _detour = NativeDetour.Install(pointer, (SelectionDelegate)Hook, out SelectionDelegate original);
            _original = original;
            _installed = true;
        }

        private static void Uninstall()
        {
            if (!_installed) return;
            try { _detour?.Dispose(); } catch { }
            _detour = null;
            _original = null;
            _installed = false;
        }

        private static ulong Hook(IntPtr self, IntPtr actorPtr)
        {
            if (_original == null)
            {
                Warn?.Invoke("[ICSDetour] original trampoline is null; selection left untouched");
                return Pack(-1, 0f);
            }

            ulong raw;
            try { raw = _original(self, actorPtr); }
            catch (Exception ex)
            {
                // Same outcome the old per-plugin detour used: no selection
                // rather than letting a managed exception cross the native
                // boundary.
                Warn?.Invoke($"[ICSDetour] original selection threw: {ex.Message}");
                return Pack(-1, 0f);
            }

            try
            {
                if (Handlers.Count == 0 || self == IntPtr.Zero || actorPtr == IntPtr.Zero) return raw;

                var (id, weight) = Unpack(raw);
                if (id < 0) return raw;

                var manager = ThinkingManager.Instance;
                var actor = new Il2CppObjectBase(actorPtr).Cast<SaveData.Actor>();
                if (manager == null || actor == null) return raw;

                // Snapshot: a handler may subscribe/unsubscribe while running.
                Entry[] snapshot = Handlers.ToArray();
                foreach (var entry in snapshot)
                {
                    if (!Handlers.Contains(entry)) continue;
                    try
                    {
                        var replaced = entry.Callback(manager, actor, id, weight);
                        if (replaced.HasValue)
                        {
                            id = replaced.Value.id;
                            weight = replaced.Value.weight;
                        }
                    }
                    catch (Exception ex)
                    {
                        Warn?.Invoke($"[ICSDetour] handler {entry.Name} failed: {ex.Message}");
                    }
                }

                return Pack(id, weight);
            }
            catch (Exception ex)
            {
                Warn?.Invoke($"[ICSDetour] pipeline failed: {ex.Message}");
                return raw;
            }
        }

        public static ulong Pack(int id, float weight)
        {
            uint lo = unchecked((uint)id);
            uint hi = unchecked((uint)BitConverter.SingleToInt32Bits(weight));
            return ((ulong)hi << 32) | lo;
        }

        public static (int id, float weight) Unpack(ulong raw)
            => ((int)(raw & 0xFFFFFFFF), BitConverter.Int32BitsToSingle((int)(raw >> 32)));

        private sealed class Subscription : IDisposable
        {
            private Entry? _entry;

            internal Subscription(Entry entry) => _entry = entry;

            public void Dispose()
            {
                var entry = _entry;
                if (entry == null) return;
                _entry = null;

                Handlers.Remove(entry);
                if (Handlers.Count == 0) Uninstall();
            }
        }
    }
}
