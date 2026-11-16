using System;
using UnityEngine;

namespace LazyKickers.UI
{
    public static class WindowInput
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        static readonly uint ProcessId=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
#endif
        public static bool Active
        {
            get
            {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                var window=GetForegroundWindow();
                if(window==IntPtr.Zero||IsIconic(window))return false;
                GetWindowThreadProcessId(window,out uint owner);return owner==ProcessId;
#else
                return Application.isFocused;
#endif
            }
        }
    }
}
