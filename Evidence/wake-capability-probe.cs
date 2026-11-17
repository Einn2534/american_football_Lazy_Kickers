using System;using System.Runtime.InteropServices;
public static class WakeCapabilityProbe {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] public static extern IntPtr CreateWaitableTimer(IntPtr security,bool manual,string name);
 [DllImport("kernel32.dll",SetLastError=true)] public static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr argument,bool resume);
 [DllImport("kernel32.dll")] public static extern bool CancelWaitableTimer(IntPtr timer);
 [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr handle);
}
