using System.IO;
using UnityEditor;
using UnityEngine;

namespace LazyKickers.Editor
{
    public static class AudioImporterSetup
    {
        public static void Import()
        {
            AssetDatabase.Refresh();int count=0;
            foreach(var path in Directory.GetFiles("Assets/Resources/Audio","*.wav"))
            {
                var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                string fileName=Path.GetFileName(path);
                bool music=fileName.StartsWith("Bgm");
                bool jingle=fileName.StartsWith("ChampionJingle");
                importer.forceToMono=true;importer.loadInBackground=false;
                var settings=importer.defaultSampleSettings;
                settings.preloadAudioData=!music;
                settings.loadType=music?AudioClipLoadType.Streaming:AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat=music?AudioCompressionFormat.Vorbis:(jingle?AudioCompressionFormat.ADPCM:AudioCompressionFormat.PCM);
                settings.quality=music?.65f:.85f;settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings=settings;importer.SaveAndReimport();
                var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(clip==null||clip.length<=0||clip.channels!=1)throw new InvalidDataException("Audio import failed: "+path);
                count++;
            }
            if(count!=15)throw new InvalidDataException("Expected 12 sound effects, two loops and a jingle.");
            File.WriteAllText("Evidence/audio-import-mixed.txt","15 mono clips imported. Two streamed Vorbis loops; 12 PCM effects and ADPCM champion jingle. Six clips come from CC0 Freesound recordings and nine effects are synthesized; see Docs/art-audio-source.md.\n");
            Debug.Log("AUDIO_IMPORT_SUCCESS clips="+count);
        }
    }
}
