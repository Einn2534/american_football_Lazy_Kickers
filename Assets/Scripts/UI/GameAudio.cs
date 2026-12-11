using LazyKickers.Core;
using UnityEngine;

namespace LazyKickers.UI
{
    public enum GameSound { Button, Denied, Hire, Upgrade, Supply, Throw, Catch, Fail, Block, TD, Promote, Champion }

    // Fixed pool: no AudioSources or clips allocated during gameplay events.
    public sealed class GameAudio : MonoBehaviour
    {
        public static GameAudio Current {get;private set;}
        readonly AudioSource[] voices=new AudioSource[12];
        readonly AudioClip[] clips=new AudioClip[12];
        readonly double[] lastPlayed=new double[12];
        AudioSource music;
        AudioClip[] loops;
        AudioClip jingle;
        GameSettings settings;
        int tdPitch,league=1;
        static readonly float[] TdPitches={.94f,1f,1.07f};
        bool championMusic;
        public int ActiveVoiceCount
        {
            get {int n=0;foreach(var voice in voices)if(voice!=null&&voice.isPlaying)n++;return n;}
        }
        public void Initialize(GameSettings preferences,int initialLeague)
        {
            Current=this;
            if(UnityEngine.Object.FindAnyObjectByType<AudioListener>()==null)gameObject.AddComponent<AudioListener>();
            settings=preferences;
            for(int i=0;i<voices.Length;i++)
            {
                voices[i]=gameObject.AddComponent<AudioSource>();voices[i].playOnAwake=false;voices[i].spatialBlend=0;
                clips[i]=Resources.Load<AudioClip>("Audio/"+(GameSound)i);lastPlayed[i]=-1;
            }
            loops=new[]{Resources.Load<AudioClip>("Audio/Bgm1"),Resources.Load<AudioClip>("Audio/Bgm2")};
            jingle=Resources.Load<AudioClip>("Audio/ChampionJingle");
            music=gameObject.AddComponent<AudioSource>();music.playOnAwake=false;music.spatialBlend=0;
            SetLeague(initialLeague);RefreshVolumes();
        }
        public void SetPreferences(GameSettings preferences){settings=preferences;RefreshVolumes();}
        void OnDestroy(){if(Current==this)Current=null;}
        public void RefreshVolumes()
        {
            if(settings==null)return;
            float master=Mathf.Clamp01(settings.masterVolume);
            // Balanced SE gain with voice stealing keeps mobile speaker playback audible.
            foreach(var voice in voices)if(voice!=null)voice.volume=.28f*master*Mathf.Clamp01(settings.effectsVolume);
            if(music!=null)music.volume=.32f*master*Mathf.Clamp01(settings.musicVolume);
        }
        public void SetLeague(int value)
        {
            league=value;championMusic=false;
            var next=loops[(Mathf.Clamp(value,1,8)-1)/4];
            if(music.clip==next&&music.isPlaying)return;
            music.clip=next;music.loop=true;music.Play();
        }
        public void Play(GameSound sound)
        {
            int index=(int)sound;double now=Time.realtimeSinceStartupAsDouble;
            if(now-lastPlayed[index]<.1 || clips[index]==null)return;
            lastPlayed[index]=now;
            int target=-1;
            for(int i=0;i<voices.Length;i++)if(!voices[i].isPlaying){target=i;break;}
            if(target<0)
            {
                float maxTime=-1f;
                for(int i=0;i<voices.Length;i++)if(voices[i].time>maxTime){maxTime=voices[i].time;target=i;}
            }
            if(target>=0)
            {
                voices[target].clip=clips[index];
                voices[target].pitch=sound==GameSound.TD?TdPitches[tdPitch++%3]:1f;
                voices[target].Play();
            }
        }
        public void Champion()
        {
            championMusic=true;music.Stop();music.clip=jingle;music.loop=false;music.Play();Play(GameSound.Champion);
        }
        void Update()
        {
            if(championMusic&&music!=null&&!music.isPlaying&&Application.isFocused&&!AudioListener.pause)SetLeague(league);
        }
    }
}
