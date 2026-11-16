using System;
using LazyKickers.Core;
using TMPro;
using UnityEngine;

namespace LazyKickers.UI
{
    public sealed class SettingsView
    {
        public readonly GameObject Root;
        readonly UiFactory ui;
        readonly Func<GameSettings> read;
        readonly Func<Action<GameSettings>,bool> write;
        readonly Func<string> status;
        readonly Action retryAction;
        readonly Func<bool> canRetry;
        readonly UnityEngine.UI.Button retryButton;
        GameSettings failedTarget;
        readonly TextMeshProUGUI[] volumeText=new TextMeshProUGUI[3];
        readonly UnityEngine.UI.Slider[] volumes=new UnityEngine.UI.Slider[3];
        readonly TextMeshProUGUI fullscreen,resolution,scale,reduced,shake,numbers,saveStatus;
        public SettingsView(UiFactory ui,Transform parent,Func<GameSettings> read,Func<Action<GameSettings>,bool> write,Func<string> status,Action back,Action help,Action retry,Func<bool> canRetry=null)
        {
            this.ui=ui;this.read=read;this.write=write;this.status=status;retryAction=retry;this.canRetry=canRetry;
            var panel=ui.Panel("SettingsPanel",parent,new Color(.025f,.06f,.1f),Vector2.zero,Vector2.one);panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;Root=panel.gameObject;
            ui.Label(panel,"設定",42,new Vector2(.08f,.88f),new Vector2(.92f,.98f));
            var content=ui.ScrollContent("SettingsScroll",panel,new Vector2(.12f,.15f),new Vector2(.88f,.87f));
            for(int i=0;i<3;i++)
            {
                int index=i;var card=ui.FlowCard("Volume"+i,content,140);
                volumeText[i]=ui.Label(card,"",30,new Vector2(.04f,.50f),new Vector2(.96f,.97f));
                float value=i==0?read().masterVolume:i==1?read().musicVolume:read().effectsVolume;
                volumes[i]=ui.VolumeSlider(card,"VolumeSlider"+i,value,v=>Change(s=>{if(index==0)s.masterVolume=v;else if(index==1)s.musicVolume=v;else s.effectsVolume=v;}));
            }
            fullscreen=Row(content,"ToggleFullscreen",()=>Change(s=>s.fullscreen=!s.fullscreen));
            resolution=Row(content,"CycleResolution",()=>Change(s=>{if(s.width>=1920){s.width=1600;s.height=900;}else if(s.width>=1600){s.width=1280;s.height=720;}else{s.width=1920;s.height=1080;}}));
            scale=Row(content,"CycleUiScale",()=>Change(s=>s.uiScale=s.uiScale==100?125:s.uiScale==125?150:100));
            reduced=Row(content,"ToggleReducedEffects",()=>Change(s=>s.reducedEffects=!s.reducedEffects));
            shake=Row(content,"ToggleShake",()=>Change(s=>s.shake=!s.shake));
            numbers=Row(content,"ToggleNumbers",()=>Change(s=>s.numbers=!s.numbers));
            saveStatus=ui.Label(ui.FlowCard("SaveAndOfflineStatus",content,260),"",28,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            var retryCard=ui.FlowCard("RetrySettingsSaveRow",content,90);retryButton=ui.Button(retryCard,"RetrySettingsSave","保存を再試行",new Vector2(.03f,.08f),new Vector2(.97f,.92f),Retry);
            var guide=ui.FlowCard("ShowGuideRow",content,90);ui.Button(guide,"ShowGuideAgain","遊び方と全8段階の案内を見る",new Vector2(.03f,.08f),new Vector2(.97f,.92f),help);
            ui.Button(panel,"CloseSettings","戻る",new Vector2(.30f,.025f),new Vector2(.70f,.12f),back);
            Refresh();Root.SetActive(false);
        }
        TextMeshProUGUI Row(Transform parent,string name,Action clicked)
        {
            var card=ui.FlowCard(name+"Row",parent,90);return ui.Button(card,name,"",new Vector2(.03f,.08f),new Vector2(.97f,.92f),clicked).GetComponentInChildren<TextMeshProUGUI>();
        }
        void Change(Action<GameSettings> edit)
        {
            var desired=TitlePreferences.Copy(read());edit(desired);ApplyDesired(desired);
        }
        void ApplyDesired(GameSettings desired)
        {
            var old=read();int width=old.width,height=old.height;bool full=old.fullscreen;
            if(write(s=>JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(desired),s)))
            {
                failedTarget=null;
                var next=read();
                if(width!=next.width||height!=next.height||full!=next.fullscreen)ApplyScreen(next,ui);else ui.ApplyScale(next.uiScale);
            }
            else failedTarget=desired;
            Refresh();
            var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;if(selected!=null)UiNavigation.Reveal(selected.transform);
        }
        void Retry()
        {
            if(failedTarget==null){retryAction();Refresh();return;}
            var target=failedTarget;retryAction();
            if(JsonUtility.ToJson(read())==JsonUtility.ToJson(target))
            {failedTarget=null;ApplyScreen(read(),ui);Refresh();}
            else ApplyDesired(target);
        }
        public static void ApplyScreen(GameSettings s,UiFactory ui)
        {
            if(Screen.fullScreen!=s.fullscreen || (!s.fullscreen && (Screen.width!=s.width||Screen.height!=s.height)))
                Screen.SetResolution(s.width,s.height,s.fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
            ui.ApplyScale(s.uiScale);
        }
        public void Refresh()
        {
            var s=read();
            retryButton.interactable=failedTarget!=null||(canRetry?.Invoke()??false);
            for(int i=0;i<3;i++)
            {
                float v=i==0?s.masterVolume:i==1?s.musicVolume:s.effectsVolume;volumes[i].SetValueWithoutNotify(v);
                volumeText[i].text=(i==0?"全体音量":i==1?"BGM音量":"効果音音量")+$"　{Mathf.RoundToInt(v*100)}%（左右キーでも調整）";
            }
            fullscreen.text="全画面："+(s.fullscreen?"ON（ディスプレイに合わせる）":"OFF");
            resolution.text=$"ウィンドウ解像度：{s.width} × {s.height}";
            scale.text=$"UI倍率：{s.uiScale}%";reduced.text="演出軽減："+(s.reducedEffects?"ON":"OFF");
            shake.text="画面の揺れ："+(s.shake?"ON":"OFF");numbers.text="得点の数値表示："+(s.numbers?"ON":"OFF");
            saveStatus.text=status();
        }
    }
}
