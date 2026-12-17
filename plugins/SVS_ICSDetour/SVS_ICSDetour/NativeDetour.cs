#nullable enable
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx.Unity.IL2CPP.Hook;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Runtime;

namespace SVS_ICSDetour
{
    /// <summary>
    /// Generic native detour helper. Needed only for IL2CPP methods whose
    /// managed signature Harmony cannot safely rewrite (ValueTuple returns);
    /// plain methods should keep using Harmony.
    /// </summary>
    public static unsafe class NativeDetour
    {
        /// <summary>Native entry point of an IL2CPP method.</summary>
        public static IntPtr Resolve(MethodInfo method)
        {
            if (method == null) throw new ArgumentNullException(nameof(method));

            FieldInfo? ptrField;
            try { ptrField = Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(method); }
            catch (Exception ex) { throw new InvalidOperationException($"No IL2CPP method-info pointer for {method}", ex); }
            if (ptrField == null)
                throw new InvalidOperationException($"No IL2CPP method-info pointer for {method}");

            var raw = (IntPtr)(ptrField.GetValue(null) ?? IntPtr.Zero);
            if (raw == IntPtr.Zero)
                throw new InvalidOperationException($"Native method info for {method} is null");

            var info = UnityVersionHandler.Wrap((Il2CppMethodInfo*)(void*)raw)
                ?? throw new InvalidOperationException($"Unwrappable method info for {method}");

            IntPtr pointer = info.MethodPointer;
            if (pointer == IntPtr.Zero)
                throw new InvalidOperationException($"Method pointer for {method} is null");
            return pointer;
        }

        /// <summary>
        /// Patch the native entry point. The returned handle owns the detour;
        /// dispose it to restore the original code.
        /// </summary>
        public static IDisposable Install<TDelegate>(IntPtr methodPointer, TDelegate hook, out TDelegate original)
            where TDelegate : Delegate
        {
            if (methodPointer == IntPtr.Zero) throw new ArgumentException("method pointer is null", nameof(methodPointer));
            if (hook == null) throw new ArgumentNullException(nameof(hook));

            var detour = INativeDetour.CreateAndApply(methodPointer, hook, out original);
            return new Handle(detour);
        }

        private sealed class Handle : IDisposable
        {
            private INativeDetour? _detour;

            internal Handle(INativeDetour detour) => _detour = detour;

            public void Dispose()
            {
                try { _detour?.Dispose(); } catch { }
                _detour = null;
            }
        }
    }
}
