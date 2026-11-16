using System;
using LazyKickers.Core;
using LazyKickers.Save;
using UnityEngine;

namespace LazyKickers.UI
{
    // Pending title preferences are separate from the financial save and never rebase its offline clock.
    public static class TitlePreferences
    {
        [Serializable] sealed class Pending {public int version=1;public long baseRevision;public string saveId;public GameSettings settings;}
        static string Key(string directory)=>"TitlePreferencesV1."+SaveCodec.Hash(directory.ToUpperInvariant());
        public static GameSettings Copy(GameSettings source)=>JsonUtility.FromJson<GameSettings>(JsonUtility.ToJson(source));
        public static GameSettings Load(string directory,string saveId,long revision,GameSettings fallback)
        {
            string key=Key(directory);
            if(PlayerPrefs.HasKey(key))try
            {
                var pending=JsonUtility.FromJson<Pending>(PlayerPrefs.GetString(key));
                if(pending!=null&&pending.version==1&&pending.saveId==saveId&&pending.baseRevision==revision&&Valid(pending.settings))return pending.settings;
            }
            catch(ArgumentException){}
            return Copy(fallback);
        }
        public static void Save(string directory,string saveId,long revision,GameSettings preferences)
        {
            if(!Valid(preferences))throw new ArgumentException("設定値が範囲外です。");
            PlayerPrefs.SetString(Key(directory),JsonUtility.ToJson(new Pending{baseRevision=revision,saveId=saveId,settings=preferences}));PlayerPrefs.Save();
        }
        public static void Consume(string directory)
        {PlayerPrefs.DeleteKey(Key(directory));try{PlayerPrefs.Save();}catch(PlayerPrefsException){/* Stale id/revision cannot apply to the committed save. */}}
        static bool Unit(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&value>=0&&value<=1;
        static bool Valid(GameSettings s)=>s!=null&&Unit(s.masterVolume)&&Unit(s.musicVolume)&&Unit(s.effectsVolume)&&
            (s.uiScale==100||s.uiScale==125||s.uiScale==150)&&
            s.width>=1280&&s.height>=720&&s.width<=7680&&s.height<=4320;
    }
}
