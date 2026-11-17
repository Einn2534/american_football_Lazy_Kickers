#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;

namespace LazyKickers.UI
{
    // Diagnostic only. Missing samples stay empty; they are never interpreted as zero or stable.
    public sealed class QaMemoryCounters : IDisposable
    {
        sealed class Slot
        {
            public string name,category,unit,reason;
            public ProfilerRecorder recorder;
        }
        static readonly string[] Names={
            "App Committed Memory","App Resident Memory","Total Used Memory","Total Reserved Memory",
            "GC Used Memory","GC Reserved Memory","Audio Used Memory","Audio Reserved Memory",
            "Profiler Used Memory","Profiler Reserved Memory","Video Used Memory","Video Reserved Memory"
        };
        readonly Slot[] slots=new Slot[Names.Length];
        readonly string csv;
        int sample;
        bool disposed;
        public QaMemoryCounters(string directory,string buildNumber)
        {
            csv=Path.Combine(directory,"memory-counters.csv");
            string metadata=Path.Combine(directory,"memory-counter-metadata.json");
            if(File.Exists(csv)||File.Exists(metadata))throw new IOException("Existing counter evidence must be preserved");
            Directory.CreateDirectory(directory);
            try
            {
                var handles=new List<ProfilerRecorderHandle>();ProfilerRecorderHandle.GetAvailable(handles);
                var descriptions=new List<ProfilerRecorderDescription>();
                foreach(var handle in handles)descriptions.Add(ProfilerRecorderHandle.GetDescription(handle));
                var report=new List<object>();
                for(int i=0;i<Names.Length;i++)
                {
                    var slot=slots[i]=new Slot{name=Names[i],reason="Not listed as a Memory/Bytes counter"};
                    foreach(var description in descriptions)
                    {
                        if(description.Name!=slot.name||description.Category!=ProfilerCategory.Memory||description.UnitType.ToString()!="Bytes")continue;
                        slot.category=description.Category.ToString();slot.unit=description.UnitType.ToString();
                        try {slot.recorder=ProfilerRecorder.StartNew(description.Category,slot.name,1);slot.reason=slot.recorder.Valid?null:"Recorder unavailable";}
                        catch(Exception error){slot.reason=error.GetType().Name+": "+error.Message;}
                        break;
                    }
                    report.Add(new{slot.name,slot.category,slot.unit,available=slot.recorder.Valid,slot.reason,capacity=1});
                }
                File.WriteAllText(metadata,Newtonsoft.Json.JsonConvert.SerializeObject(new{
                    schema=1,build=buildNumber,unity=UnityEngine.Application.unityVersion,editor=UnityEngine.Application.isEditor,
                    development=UnityEngine.Debug.isDebugBuild,
                    counters=report,limits="Diagnostic categories only. Empty/unavailable values do not mean zero. Probe overhead is included; no acceptance threshold or game state is changed."
                },Newtonsoft.Json.Formatting.Indented));
                File.WriteAllText(csv,"sample,wallSeconds,name,available,samples,value\n");
            }
            catch {Dispose();throw;}
        }
        public void Sample(double seconds)
        {
            if(disposed)throw new ObjectDisposedException(nameof(QaMemoryCounters));
            if(double.IsNaN(seconds)||double.IsInfinity(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
            var rows=new StringBuilder(2048);
            foreach(var slot in slots)
            {
                bool valid=slot.recorder.Valid;int count=valid?slot.recorder.Count:0;
                rows.Append(sample).Append(',').Append(seconds.ToString("F6",CultureInfo.InvariantCulture)).Append(',')
                    .Append(slot.name).Append(',').Append(valid?1:0).Append(',').Append(count).Append(',');
                if(valid&&count>0)rows.Append(slot.recorder.LastValue.ToString(CultureInfo.InvariantCulture));
                rows.Append('\n');
            }
            File.AppendAllText(csv,rows.ToString());sample++;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            foreach(var slot in slots)if(slot!=null&&slot.recorder.Valid)slot.recorder.Dispose();
        }
    }
}
#endif
