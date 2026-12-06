#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using AOT;

namespace VanhTran.PlatformSdk
{
    /// <summary>The four jslib entry points plus the two callbacks they answer through.</summary>
    internal static class PlatformInterop
    {
        internal delegate void ResultCallback(int requestId, IntPtr json);

        internal delegate void EventCallback(int unused, IntPtr payload);

        [DllImport("__Internal")]
        static extern int PSDK_Init(ResultCallback resultCallback, EventCallback eventCallback);

        [DllImport("__Internal")]
        static extern void PSDK_Call(int requestId, string method, string argsJson);

        [DllImport("__Internal")]
        static extern IntPtr PSDK_CallSync(string method, string argsJson);

        [DllImport("__Internal")]
        static extern void PSDK_Free(IntPtr ptr);

        internal static Action<int, string> OnResult;
        internal static Action<string> OnEvent;

        /// <summary>False when window.PSDK is missing (index.html was not produced by the packager).</summary>
        internal static bool Init() => PSDK_Init(HandleResult, HandleEvent) == 1;

        internal static void Call(int requestId, string method, string argsJson) => PSDK_Call(requestId, method, argsJson);

        /// <summary>Returns null when JS answered null (missing key) or failed (JS logs the error).</summary>
        internal static string CallSync(string method, string argsJson)
        {
            var ptr = PSDK_CallSync(method, argsJson);
            if (ptr == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                return Marshal.PtrToStringUTF8(ptr);
            }
            finally
            {
                PSDK_Free(ptr);
            }
        }

        [MonoPInvokeCallback(typeof(ResultCallback))]
        static void HandleResult(int requestId, IntPtr json) => OnResult?.Invoke(requestId, Marshal.PtrToStringUTF8(json));

        [MonoPInvokeCallback(typeof(EventCallback))]
        static void HandleEvent(int unused, IntPtr payload) => OnEvent?.Invoke(Marshal.PtrToStringUTF8(payload));
    }
}
#endif
