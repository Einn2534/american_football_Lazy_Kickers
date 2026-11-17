// Windows QA helper, outside Assets. The runner calls it only after other real-time measurements finish.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
public static class RealSleepNative
{
    [StructLayout(LayoutKind.Sequential)] struct Luid { public uint low;public int high; }
    [StructLayout(LayoutKind.Sequential)] struct TokenPrivilege { public uint count;public Luid luid;public uint attributes; }
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool LookupPrivilegeValue(string system,string name,out Luid luid);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool AdjustTokenPrivileges(IntPtr token,bool disable,ref TokenPrivilege state,uint length,IntPtr previous,IntPtr returned);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateWaitableTimer(IntPtr security,bool manual,string name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr argument,bool resume);
    [DllImport("kernel32.dll")] static extern bool CancelWaitableTimer(IntPtr timer);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool QueryUnbiasedInterruptTime(out ulong time);
    [DllImport("powrprof.dll",SetLastError=true)] static extern byte SetSuspendState(byte hibernate,byte force,byte disableWake);
    public sealed class Observation
    {
        public string beforeUtc,afterUtc,wakeTargetUtc;
        public long beforeQpc,afterQpc,frequency;
        public ulong beforeUnbiased,afterUnbiased;
        public double elapsedSeconds,estimatedSleepSeconds,deadlineOffsetMilliseconds;
        public bool returnedSuccess;
        public int nativeError;
    }
    static void EnableShutdownPrivilege()
    {
        if(!OpenProcessToken(GetCurrentProcess(),0x28,out var token))throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            if(!LookupPrivilegeValue(null,"SeShutdownPrivilege",out var luid))throw new Win32Exception(Marshal.GetLastWin32Error());
            var state=new TokenPrivilege{count=1,luid=luid,attributes=2};
            bool changed=AdjustTokenPrivileges(token,false,ref state,0,IntPtr.Zero,IntPtr.Zero);int error=Marshal.GetLastWin32Error();
            if(!changed||error!=0)throw new Win32Exception(error,"Cannot enable this process's existing shutdown privilege");
        }
        finally{CloseHandle(token);}
    }
    public static Observation SuspendWithWakeTimer(int seconds,DateTime expectedSuspendUtc)
    {
        if(seconds!=600)throw new ArgumentOutOfRangeException(nameof(seconds));
        if(expectedSuspendUtc.Kind!=DateTimeKind.Utc)throw new ArgumentException("Sleep deadline must be UTC");
        EnableShutdownPrivilege();
        var timer=CreateWaitableTimer(IntPtr.Zero,true,null);if(timer==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            var target=DateTime.UtcNow.AddSeconds(seconds);long due=target.ToFileTimeUtc();
            bool armed=SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,true);int error=Marshal.GetLastWin32Error();
            if(!armed||error!=0)throw new Win32Exception(error,"Absolute wake timer could not promise resume support");
            var result=new Observation{beforeUtc=DateTime.UtcNow.ToString("O"),wakeTargetUtc=target.ToString("O"),frequency=Stopwatch.Frequency,beforeQpc=Stopwatch.GetTimestamp()};
            if(!QueryUnbiasedInterruptTime(out result.beforeUnbiased))throw new Win32Exception(Marshal.GetLastWin32Error());
            result.deadlineOffsetMilliseconds=(DateTime.UtcNow-expectedSuspendUtc).TotalMilliseconds;
            if(result.deadlineOffsetMilliseconds< -50||result.deadlineOffsetMilliseconds>200)throw new InvalidOperationException("Actual suspend API missed the 29-second deadline; sleep canceled");
            byte ok=SetSuspendState(0,0,0);error=Marshal.GetLastWin32Error();
            result.afterQpc=Stopwatch.GetTimestamp();result.afterUtc=DateTime.UtcNow.ToString("O");
            if(!QueryUnbiasedInterruptTime(out result.afterUnbiased))throw new Win32Exception(Marshal.GetLastWin32Error());
            result.elapsedSeconds=(result.afterQpc-result.beforeQpc)/(double)result.frequency;result.returnedSuccess=ok!=0;result.nativeError=ok==0?error:0;
            result.estimatedSleepSeconds=result.elapsedSeconds-(result.afterUnbiased-result.beforeUnbiased)/10000000.0;
            return result;
        }
        finally{CancelWaitableTimer(timer);CloseHandle(timer);}
    }
}
