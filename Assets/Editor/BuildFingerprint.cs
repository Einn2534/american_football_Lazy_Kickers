using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;

namespace LazyKickers.Editor
{
    public static class BuildFingerprint
    {
        [Serializable] public sealed class FileMark { public string path,sha256; public long bytes; }
        public static string HashFile(string path)
        {
            using(var hash=SHA256.Create())using(var file=File.OpenRead(path))
                return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        public static FileMark[] CaptureSources()
            =>Capture(new[]{"Assets","Packages","ProjectSettings","Docs/Licenses"}.SelectMany(folder=>Directory.GetFiles(folder,"*",SearchOption.AllDirectories)),Directory.GetCurrentDirectory());
        public static FileMark[] CaptureArtifacts(string directory)
            =>Capture(Directory.GetFiles(directory,"*",SearchOption.AllDirectories).Where(p=>Path.GetFileName(p)!="build-origin.json"),Path.GetFullPath(directory));
        static FileMark[] Capture(IEnumerable<string> paths,string root)
        {
            return paths.Select(p=>new FileMark{path=Path.GetRelativePath(root,Path.GetFullPath(p)).Replace('\\','/'),sha256=HashFile(p),bytes=new FileInfo(p).Length})
                .OrderBy(p=>p.path,StringComparer.Ordinal).ToArray();
        }
        public static void RequireSameSources(FileMark[] before)
        {
            var after=CaptureSources();
            if(before.Length!=after.Length||before.Where((p,i)=>p.path!=after[i].path||p.sha256!=after[i].sha256||p.bytes!=after[i].bytes).Any())
                throw new IOException("Source files changed during the build; no valid build origin can be issued");
        }
        public static void WriteOrigin(string directory,string output,string build,bool qaHarness,FileMark[] sources)
        {
            RequireSameSources(sources);
            var artifacts=CaptureArtifacts(directory);
            File.WriteAllText(Path.Combine(directory,"build-origin.json"),JsonConvert.SerializeObject(new{
                schema=1,capturedUtc=DateTime.UtcNow.ToString("O"),unity=UnityEngine.Application.unityVersion,
                contentVersion="1.0.0",build,qaHarness,output=output.Replace('\\','/'),
                sourceFiles=sources,artifactFiles=artifacts,
                scope="Raw build inputs captured after Prepare and before BuildPipeline.BuildPlayer; checked unchanged after the build. Artifacts captured after successful build."
            },Formatting.Indented));
        }
    }
}
