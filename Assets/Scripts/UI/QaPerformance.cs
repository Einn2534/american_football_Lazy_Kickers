#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LazyKickers.Save;
using UnityEngine;
using UnityEngine.Profiling;

namespace LazyKickers.UI
{
    [DefaultExecutionOrder(10000)]
    public sealed class QaPerformance : MonoBehaviour
    {
        static readonly string[] Arguments=Environment.GetCommandLineArgs();
        public static bool Requested=>Array.IndexOf(Arguments,"-qaPerformance")>=0;
        bool MemoryOnly=>Array.IndexOf(Arguments,"-qaMemoryOnly")>=0;
        bool CategoryCounters=>Array.IndexOf(Arguments,"-qaMemoryCategories")>=0;
        readonly double[] frames=new double[1_000_000];
        readonly bool[] foreground=new bool[1_000_000];
        GamePresentation game;FieldEffects effects;string directory;System.Diagnostics.Process process;
        QaMemoryCounters memoryCounters;
        int frameCount,failures,endingPauseFrames;bool measuring,complete,firstTenMinutes;
        double began,lastFrame,startOnline,nextMemory;long startTD;int startRendered;
#if UNITY_STANDALONE_WIN
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct MemoryCounters
        {
            public uint size,pageFaults;
            public UIntPtr peakWorkingSet,workingSet,peakPagedPool,pagedPool,peakNonPagedPool,nonPagedPool,pagefile,peakPagefile,privateUsage;
        }
        [System.Runtime.InteropServices.DllImport("psapi.dll",SetLastError=true)] static extern bool GetProcessMemoryInfo(IntPtr handle,out MemoryCounters counters,uint size);
#endif
        public static bool ReadProcessMemory(out long privateBytes,out long workingBytes)
        {
#if UNITY_STANDALONE_WIN
            if(GetProcessMemoryInfo(new IntPtr(-1),out var counters,(uint)System.Runtime.InteropServices.Marshal.SizeOf<MemoryCounters>()))
            {privateBytes=checked((long)counters.privateUsage.ToUInt64());workingBytes=checked((long)counters.workingSet.ToUInt64());return privateBytes>0&&workingBytes>0;}
#endif
            privateBytes=workingBytes=0;return false;
        }
        public void Initialize(GamePresentation view)
        {
            game=view;var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-qaEvidenceDirectory");
            if(QaStartup.ProfileDirectory==null||index<0||index+1>=args.Length)throw new ArgumentException("Performance measurement requires isolated evidence/profile");
            directory=args[index+1];Directory.CreateDirectory(directory);process=System.Diagnostics.Process.GetCurrentProcess();effects=UnityEngine.Object.FindAnyObjectByType<FieldEffects>();
            if(effects==null)throw new InvalidOperationException("Performance field renderer missing");
            File.WriteAllText(Path.Combine(directory,"runtime-config.json"),JsonUtility.ToJson(game.Simulation.Config,true));
            File.WriteAllText(Path.Combine(directory,"environment.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{build=game.Simulation.Config.buildNumber,pid=process.Id,categoryCounters=CategoryCounters,cpu=SystemInfo.processorType,gpu=SystemInfo.graphicsDeviceName,ramMB=SystemInfo.systemMemorySize,os=SystemInfo.operatingSystem,quality=QualitySettings.names[QualitySettings.GetQualityLevel()],vSync=QualitySettings.vSyncCount,frameLimit=Application.targetFrameRate,memoryCounter="Win32 GetProcessMemoryInfo / PROCESS_MEMORY_COUNTERS_EX"},Newtonsoft.Json.Formatting.Indented));
            File.WriteAllText(Path.Combine(directory,"memory.csv"),"wallSeconds,onlineSeconds,privateBytes,workingSetBytes,unityAllocated,unityReserved,monoUsed,monoHeap,gcUsed,objects,audioSources,fontAtlases,agents,defenders,ballSlots,activeAttacks,inventory,retainedAttackIds,historyBits,particles,width,height,foreground,unityFocused,paused,td\n");
            if(CategoryCounters)memoryCounters=new QaMemoryCounters(directory,game.Simulation.Config.buildNumber);
            StartCoroutine(Prepare());
        }
        void Fail(string reason){if(failures++<10)Debug.LogError("QA_FAILURE: performance "+reason);}
        bool Click(string name)
        {
            var obj=GameObject.Find(name);var button=obj==null?null:obj.GetComponent<UnityEngine.UI.Button>();
            if(button==null||!button.IsInteractable()){Fail("UI unavailable "+name);return false;}
            Debug.Log("QA_PERFORMANCE_INPUT automatic-ui-event "+name);button.onClick.Invoke();return true;
        }
        IEnumerator Prepare()
        {
            double deadline=Time.realtimeSinceStartupAsDouble+10;
            while(game.Session.OfflineActive)
            {
                if(Time.realtimeSinceStartupAsDouble>=deadline||game.Session.Frozen||game.Session.SaveError!=null){AbortPreparation("Initial settlement/save did not complete");yield break;}
                if(game.Session.OfflineResultReady&&!Click("CloseOffline")){AbortPreparation("Initial settlement close unavailable");yield break;}
                yield return null;
            }
            if(game.Session.State.champion&&!game.Session.State.seasonResultSeen){AbortPreparation("Unseen result is outside the prepared workload");yield break;}
            if(game.Session.Paused&&!Click("Resume")){AbortPreparation("Workload resume unavailable");yield break;}
            if(!WorkloadValid()||game.Session.Paused||game.Session.Frozen||game.Session.SaveError!=null){AbortPreparation("Initial workload conditions not met");yield break;}
#if UNITY_STANDALONE_WIN
            yield return new WaitForSecondsRealtime(1);process.Refresh();
            if(MemoryOnly){ShowWindow(process.MainWindowHandle,6);Debug.Log("QA_PERFORMANCE_MEMORY_ONLY background=true frame_acceptance=false");}
            else Debug.Log("QA_PERFORMANCE_FOREGROUND_REQUEST handle="+process.MainWindowHandle.ToInt64()+" accepted="+SetForegroundWindow(process.MainWindowHandle));
#endif
            if(MemoryOnly)yield return new WaitForSecondsRealtime(60);
            else
            {
            Debug.Log("QA_PERFORMANCE_WARMUP needs=60_continuous_foreground_seconds initial_focus_click_is_preparation");
            deadline=Time.realtimeSinceStartupAsDouble+300;double quietSince=-1;
            while(quietSince<0||Time.realtimeSinceStartupAsDouble-quietSince<60)
            {
                if(Time.realtimeSinceStartupAsDouble>=deadline){AbortPreparation("Foreground quiet period unavailable within five minutes");yield break;}
                if(!WorkloadValid()||game.Session.Paused||game.Session.Frozen||game.Session.SaveError!=null||game.Session.OfflineActive){AbortPreparation("Workload changed before timed measurement");yield break;}
                if(!WindowInput.Active||Input.anyKeyDown)quietSince=-1;
                else if(quietSince<0)quietSince=Time.realtimeSinceStartupAsDouble;
                yield return null;
            }
            }
            began=lastFrame=Time.realtimeSinceStartupAsDouble;startOnline=game.Session.State.onlineSeconds;startTD=game.Session.State.lifetimeTD;
            startRendered=Time.renderedFrameCount;
            nextMemory=0;measuring=true;Debug.Log("QA_PERFORMANCE_BEGIN actualSeconds=3600 frameSeconds=600");
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"measurement-start.png"));
        }
        void AbortPreparation(string reason)
        {
            Fail(reason);complete=true;
            File.WriteAllText(Path.Combine(directory,"preparation-failure.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{build=game.Simulation.Config.buildNumber,reason,failures,saveError=game.Session.SaveError}));
            Debug.LogError("QA_PERFORMANCE_PREPARATION_FAILED "+reason);Application.Quit();
        }
        bool WorkloadValid()
        {
            var s=game.Session.State;
            if(Screen.width!=1920||Screen.height!=1080||s.currentLeague!=8||game.Simulation.AgentCount!=200||game.Simulation.DefenseCount!=30||s.settings.reducedEffects||!s.settings.shake||!s.settings.numbers||s.settings.uiScale!=100)return false;
            foreach(var level in s.levels)if(level!=30)return false;return true;
        }
        void Update()
        {
            if(!measuring||complete)return;
            double now=Time.realtimeSinceStartupAsDouble,elapsed=now-began,delta=now-lastFrame;lastFrame=now;
            if(!MemoryOnly&&WindowInput.Active&&Input.anyKeyDown)Fail("unexpected focused input during measurement");
            if(game.Session.Paused)
            {
                if(firstTenMinutes&&game.Session.State.champion&&!game.Session.State.seasonResultSeen&&GameObject.Find("EndingContinue")!=null)
                {endingPauseFrames++;Click("EndingContinue");}
                else Fail("unexpected pause invalidates active workload");
            }
            if(!WorkloadValid())Fail("required screen/roster/effects changed");
            if(game.Session.OfflineActive||game.Session.Frozen||game.Session.SaveError!=null)Fail("interruption/save failure occurred");
            if(!firstTenMinutes)
            {
                if(frameCount==frames.Length)Fail("frame sample capacity exceeded");
                else {frames[frameCount]=delta*1000;foreground[frameCount]=WindowInput.Active;frameCount++;}
                if(elapsed>=600&&game.Session.State.onlineSeconds-startOnline>=600){firstTenMinutes=true;SaveFrames(elapsed);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"ten-minutes.png"));}
            }
            if(elapsed>=nextMemory){SampleMemory(elapsed);nextMemory+=60;}
            if(failures>0){complete=true;if(!firstTenMinutes)SaveFrames(elapsed);StartCoroutine(Finish(elapsed));return;}
            if(elapsed>=3600&&game.Session.State.onlineSeconds-startOnline>=3600){complete=true;StartCoroutine(Finish(elapsed));}
            if(elapsed>3900&&!complete){Fail("one hour of online progression was not reached");complete=true;StartCoroutine(Finish(elapsed));}
        }
        void SaveFrames(double seconds)
        {
            var text=new StringBuilder("frame,milliseconds,foreground\n");int focused=0;
            for(int i=0;i<frameCount;i++){text.Append(i).Append(',').Append(frames[i].ToString("F6",CultureInfo.InvariantCulture)).Append(',').Append(foreground[i]?1:0).Append('\n');if(foreground[i])focused++;}
            File.WriteAllText(Path.Combine(directory,"frames.csv"),text.ToString());
            var sorted=new double[frameCount];Array.Copy(frames,sorted,frameCount);Array.Sort(sorted);double p95=sorted[Math.Max(0,(int)Math.Ceiling(frameCount*.95)-1)];
            File.WriteAllText(Path.Combine(directory,"ten-minute-result.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{build=game.Simulation.Config.buildNumber,seconds,categoryCounters=CategoryCounters,onlineSeconds=game.Session.State.onlineSeconds-startOnline,samples=frameCount,foregroundSamples=focused,p95Milliseconds=p95,failures},Newtonsoft.Json.Formatting.Indented));
            Debug.Log("QA_PERFORMANCE_TEN_MINUTES samples="+frameCount+" p95ms="+p95+" foreground="+focused+" failures="+failures);
        }
        // Probe and screenshot overhead remains in the following frame samples; it is never filtered out.
        void SampleMemory(double seconds)
        {
            memoryCounters?.Sample(seconds);
            bool memoryAvailable=ReadProcessMemory(out long privateBytes,out long workingBytes);
            if(!memoryAvailable)Fail("Win32 process memory counters unavailable");
            var sim=game.Simulation;var ids=new HashSet<LazyKickers.Simulation.AttackId>();int bits=0,active=0;
            foreach(var ball in sim.Balls)
            {
                if(ball.attackId.sequence!=0)ids.Add(ball.attackId);if(ball.active)active++;
                uint mask=ball.tackledDefenses;while(mask!=0){bits++;mask&=mask-1;}mask=ball.contactedGuards;while(mask!=0){bits++;mask&=mask-1;}
            }
            foreach(var agent in sim.Agents)if(agent.linkedAttack.sequence!=0)ids.Add(agent.linkedAttack);
            if(ids.Count>360||bits>9600||sim.Balls.Length!=160||active!=sim.ActiveAttackCount||sim.Supply.Inventory>50)Fail("bounded attack/history/ball storage invariant");
            int objects=Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Length,audio=GameAudio.Current.GetComponents<AudioSource>().Length;
            int atlases=Resources.Load<TMPro.TMP_FontAsset>("Fonts/UI-Japanese").atlasTextures.Length;
            if(audio!=13||atlases!=1)Fail("audio/font storage changed");
            var values=new object[]{seconds.ToString("F3",CultureInfo.InvariantCulture),game.Session.State.onlineSeconds.ToString("F3",CultureInfo.InvariantCulture),privateBytes,workingBytes,Profiler.GetTotalAllocatedMemoryLong(),Profiler.GetTotalReservedMemoryLong(),Profiler.GetMonoUsedSizeLong(),Profiler.GetMonoHeapSizeLong(),GC.GetTotalMemory(false),objects,audio,atlases,sim.AgentCount,sim.DefenseCount,sim.Balls.Length,sim.ActiveAttackCount,sim.Supply.Inventory,ids.Count,bits,effects.ActiveParticleCount,Screen.width,Screen.height,WindowInput.Active?1:0,Application.isFocused?1:0,game.Session.Paused?1:0,game.Session.State.lifetimeTD};
            File.AppendAllText(Path.Combine(directory,"memory.csv"),string.Join(",",values)+"\n");
            Debug.Log("QA_PERFORMANCE_MEMORY wall="+seconds+" private="+privateBytes+" objects="+objects+" ids="+ids.Count+" bits="+bits);
        }
        IEnumerator Finish(double seconds)
        {
            int renderedAtCutoff=Time.renderedFrameCount-startRendered;
            double onlineAtCutoff=game.Session.State.onlineSeconds-startOnline;
            long tdAtCutoff=game.Session.State.lifetimeTD-startTD;
            SampleMemory(seconds);if(GameObject.Find("Pause")?.GetComponent<UnityEngine.UI.Button>().IsInteractable()==true)Click("Pause");yield return new WaitForSecondsRealtime(.3f);
            File.WriteAllText(Path.Combine(directory,"hour-result.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{build=game.Simulation.Config.buildNumber,memoryOnly=MemoryOnly,categoryCounters=CategoryCounters,actualSeconds=seconds,onlineSeconds=onlineAtCutoff,tdAdded=tdAtCutoff,renderedFrames=renderedAtCutoff,renderCountAtCutoff=true,failures,endingPauseFrames,frameSamples=frameCount,kind="Real elapsed native Player; normal master; max configuration workload fixture, not earned progression"},Newtonsoft.Json.Formatting.Indented));
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"one-hour.png"));Debug.Log("QA_PERFORMANCE_COMPLETE failures="+failures+" wall="+seconds+" online="+(game.Session.State.onlineSeconds-startOnline));
            yield return new WaitForSecondsRealtime(.3f);if(GameObject.Find("QuitGame")?.GetComponent<UnityEngine.UI.Button>().IsInteractable()==true)Click("QuitGame");else Application.Quit();
        }
        void OnDestroy(){memoryCounters?.Dispose();process?.Dispose();}
    }
}
#endif
