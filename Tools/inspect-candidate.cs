var label="__BUILD_LABEL__";if(!System.Text.RegularExpressions.Regex.IsMatch(label,"^M[78]\\.\\d+-ReleaseCandidate$"))throw new System.ArgumentException("Invalid candidate label");
var ce=System.Array.Find(System.AppDomain.CurrentDomain.GetAssemblies(),x=>x.GetName().Name=="Mono.Cecil");if(ce==null)throw new System.Exception("Metadata reader unavailable");
var definition=ce.GetType("Mono.Cecil.AssemblyDefinition");var read=definition.GetMethod("ReadAssembly",new[]{typeof(string)});
var root="Builds/__BUILD_LABEL__-1.0.0/FootballIdle-1.0.0_Data/Managed";var reports=new System.Collections.Generic.List<object>();
foreach(var path in System.IO.Directory.GetFiles(root,"LazyKickers*.dll")){
 var a=read.Invoke(null,new object[]{path});try{
  var m=definition.GetProperty("MainModule").GetValue(a);var types=new System.Collections.Generic.List<string>();
  foreach(var t in (System.Collections.IEnumerable)m.GetType().GetProperty("Types").GetValue(m)){
   var full=(string)t.GetType().GetProperty("FullName").GetValue(t);types.Add(full);
   if(full.StartsWith("LazyKickers.UI.Qa")||full.StartsWith("LazyKickers.Tests.")||full.StartsWith("LazyKickers.Editor."))throw new System.Exception("QA/editor/test type leaked: "+full);
  }
  foreach(var r in (System.Collections.IEnumerable)m.GetType().GetProperty("AssemblyReferences").GetValue(m)){
   var name=(string)r.GetType().GetProperty("Name").GetValue(r);if(name.StartsWith("UnityEditor")||name.Contains("TestRunner")||name.StartsWith("nunit"))throw new System.Exception("Editor/test dependency leaked: "+name);
  }
  using(var hash=System.Security.Cryptography.SHA256.Create()){var sha256=System.BitConverter.ToString(hash.ComputeHash(System.IO.File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();reports.Add(new{path,sha256,types});}
 }finally{((System.IDisposable)a).Dispose();}
}
if(reports.Count!=6)throw new System.Exception("Expected six game assemblies");
System.IO.File.WriteAllText("Evidence/__BUILD_LABEL__-code-inspection.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{result="PASS",buildLabel=label,qaTypesAbsent=true,editorTestDependenciesAbsent=true,assemblies=reports,limits="Static metadata inspection only; no Player start or runtime acceptance."},Newtonsoft.Json.Formatting.Indented));