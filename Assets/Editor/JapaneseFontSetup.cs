using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace LazyKickers.Editor
{
    public static class JapaneseFontSetup
    {
        public static void Generate()
        {
            const string path="Assets/Resources/Fonts/UI-Japanese.asset";
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            bool created=font==null;
            if(created)
            {
                var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/LazyKickersUIJP-Regular.otf");
                if(source==null)throw new FileNotFoundException("Japanese source font missing");
                font=TMP_FontAsset.CreateFontAsset(source,42,5,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,true);
                font.name="UI-Japanese";AssetDatabase.CreateAsset(font,path);
            }
            // TMP otherwise clears the prewarmed atlas when entering tests or building a Player.
            var serialized=new SerializedObject(font);
            var clearOnBuild=serialized.FindProperty("m_ClearDynamicDataOnBuild");
            if(clearOnBuild==null)throw new InvalidOperationException("TMP dynamic font build policy is unavailable");
            clearOnBuild.boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();
            font.ClearFontAssetData();
            var chars=new HashSet<char>();
            foreach(var file in Directory.GetFiles("Assets/Scripts/UI","*.cs").Concat(Directory.GetFiles("Assets/Resources/Data","*.json")))
                foreach(char c in File.ReadAllText(file))if(c>=' '&&!char.IsSurrogate(c)&&c!='\uFEFF'&&c!='\r'&&c!='\n'&&c!='\t')chars.Add(c);
            foreach(char c in "←→↑↓×＋％★☆●○■□✓–—：0123456789,./%-()[] ")chars.Add(c);
            string missing;font.TryAddCharacters(new string(chars.OrderBy(c=>c).ToArray()),out missing);
            // Unsupported C# punctuation from source is harmless; game text must be checked in Player.
            if(!AssetDatabase.Contains(font.material))AssetDatabase.AddObjectToAsset(font.material,font);
            foreach(var texture in font.atlasTextures)if(texture!=null)
            {if(!AssetDatabase.Contains(texture))AssetDatabase.AddObjectToAsset(texture,font);EditorUtility.SetDirty(texture);}
            EditorUtility.SetDirty(font.material);
            EditorUtility.SetDirty(font);AssetDatabase.SaveAssets();
            File.WriteAllText("Evidence/japanese-font-generation.txt","Prewarmed characters="+chars.Count+"; atlas pages="+font.atlasTextures.Length+"; source scan missing="+missing+"\n");
            Debug.Log("JAPANESE_FONT_READY chars="+chars.Count+" atlases="+font.atlasTextures.Length);
        }
    }
}
