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
        readonly GameObject settingsScroll,privacyScroll;
        readonly TextMeshProUGUI heading;
        readonly UnityEngine.UI.Button privacyButton;
        public SettingsView(UiFactory ui,Transform parent,Func<GameSettings> read,Func<Action<GameSettings>,bool> write,Func<string> status,Action back,Action help,Action retry,Func<bool> canRetry=null)
        {
            this.ui=ui;this.read=read;this.write=write;this.status=status;retryAction=retry;this.canRetry=canRetry;
            var panel=ui.Panel("SettingsPanel",parent,new Color(.025f,.06f,.1f),Vector2.zero,Vector2.one);panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;Root=panel.gameObject;
            heading=ui.Label(panel,"設定",42,new Vector2(.08f,.88f),new Vector2(.92f,.98f));
            var content=ui.ScrollContent("SettingsScroll",panel,new Vector2(.12f,.15f),new Vector2(.88f,.87f));
            settingsScroll=content.parent.parent.gameObject;
            for(int i=0;i<3;i++)
            {
                int index=i;var card=ui.FlowCard("Volume"+i,content,140);
                volumeText[i]=ui.Label(card,"",30,new Vector2(.04f,.50f),new Vector2(.96f,.97f));
                float value=i==0?read().masterVolume:i==1?read().musicVolume:read().effectsVolume;
                volumes[i]=ui.VolumeSlider(card,"VolumeSlider"+i,value,v=>Change(s=>{if(index==0)s.masterVolume=v;else if(index==1)s.musicVolume=v;else s.effectsVolume=v;}));
            }
            if (!ui.TouchLayout)
            {
                fullscreen=Row(content,"ToggleFullscreen",()=>Change(s=>s.fullscreen=!s.fullscreen));
                resolution=Row(content,"CycleResolution",()=>Change(s=>{if(s.width>=1920){s.width=1600;s.height=900;}else if(s.width>=1600){s.width=1280;s.height=720;}else{s.width=1920;s.height=1080;}}));
            }
            scale=Row(content,"CycleUiScale",()=>Change(s=>s.uiScale=s.uiScale==100?125:s.uiScale==125?150:100));
            reduced=Row(content,"ToggleReducedEffects",()=>Change(s=>s.reducedEffects=!s.reducedEffects));
            shake=Row(content,"ToggleShake",()=>Change(s=>s.shake=!s.shake));
            numbers=Row(content,"ToggleNumbers",()=>Change(s=>s.numbers=!s.numbers));
            saveStatus=ui.Label(ui.FlowCard("SaveAndOfflineStatus",content,260),"",28,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            var retryCard=ui.FlowCard("RetrySettingsSaveRow",content,90);retryButton=ui.Button(retryCard,"RetrySettingsSave","保存を再試行",new Vector2(.03f,.08f),new Vector2(.97f,.92f),Retry);
            var guide=ui.FlowCard("ShowGuideRow",content,90);ui.Button(guide,"ShowGuideAgain","遊び方と全8段階の案内を見る",new Vector2(.03f,.08f),new Vector2(.97f,.92f),help);
            if(ui.TouchLayout)
            {
                var row=ui.FlowCard("PrivacyRow",content,90);
                privacyButton=ui.Button(row,"OpenPrivacy","プライバシーポリシー",new Vector2(.03f,.08f),new Vector2(.97f,.92f),ShowPrivacy);
                var policy=ui.ScrollContent("PrivacyScroll",panel,new Vector2(.07f,.15f),new Vector2(.93f,.87f));
                privacyScroll=policy.parent.parent.gameObject;
                void Paragraph(string name,string text,float height)
                {
                    var label=ui.Label(ui.FlowCard(name,policy,height),text,28,new Vector2(.04f,.03f),new Vector2(.96f,.97f));
                    label.alignment=TextAlignmentOptions.MidlineLeft;
                }
                Paragraph("LocalData",UiFactory.GameTitle+"\n\n進行・設定・最終保存時刻を端末に保存し、再開と不在報酬に使います。",260);
                Paragraph("AdvertisingData","任意の広告\n広告を利用すると、Googleの広告サービスがIPアドレスから推定したおおよその地域、広告などの識別子、広告の操作、診断情報を収集・共有します。広告配信・効果測定・不正防止に使います。",430);
                Paragraph("AdvertisingChoices","広告の選択\n対象地域では試合メニューの「クラブショップ」から「広告のプライバシー設定」を開き、選択を変更できます。",240);
                Paragraph("DeleteData","保存データの削除\nAndroidの設定から本作のストレージを消去すると、端末内の進行と設定が消えます。",240);
                Paragraph("Support","購入とお問い合わせ\nGoogle Playは商品の購入と復元に、商品情報と購入履歴を使います。支払情報はGoogle Playが扱います。本作のストアページの「アプリのサポート」から開発者にご連絡ください。",390);
                privacyScroll.SetActive(false);
            }
            ui.Button(panel,"CloseSettings","戻る",new Vector2(.30f,.025f),new Vector2(.70f,.12f),back);
            Refresh();Root.SetActive(false);
        }
        void ShowPrivacy()
        {
            heading.text="プライバシーポリシー";
            settingsScroll.SetActive(false);
            privacyScroll.SetActive(true);
            privacyScroll.GetComponent<UnityEngine.UI.ScrollRect>().verticalNormalizedPosition=1;
            ui.Navigation.RequestFocus(GameObject.Find("CloseSettings"));
        }
        internal bool TryClosePrivacy()
        {
            if(privacyScroll==null || !privacyScroll.activeInHierarchy)return false;
            privacyScroll.SetActive(false);
            settingsScroll.SetActive(true);
            heading.text="設定";
            ui.Navigation.RequestFocus(privacyButton.gameObject);
            return true;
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
            if(!ui.TouchLayout && (Screen.fullScreen!=s.fullscreen || (!s.fullscreen && (Screen.width!=s.width||Screen.height!=s.height))))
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
                volumeText[i].text=(i==0?"全体音量":i==1?"BGM音量":"効果音音量")+$"　{Mathf.RoundToInt(v*100)}%" + (ui.TouchLayout ? "" : "（左右キーでも調整）");
            }
            if (!ui.TouchLayout)
            {
                fullscreen.text="全画面："+(s.fullscreen?"ON（ディスプレイに合わせる）":"OFF");
                resolution.text=$"ウィンドウ解像度：{s.width} × {s.height}";
            }
            scale.text=$"UI倍率：{s.uiScale}%";reduced.text="演出軽減："+(s.reducedEffects?"ON":"OFF");
            shake.text="画面の揺れ："+(s.shake?"ON":"OFF");numbers.text="得点の数値表示："+(s.numbers?"ON":"OFF");
            saveStatus.text=status();
        }
    }
}
