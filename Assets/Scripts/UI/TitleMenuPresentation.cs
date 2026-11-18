using LazyKickers.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed partial class Bootstrap
    {
        SettingsView titleSettings;
        GameObject titleInformation,titleHelpScroll,titleCreditsScroll;
        TextMeshProUGUI titleInfoHeading;
        UnityEngine.UI.Button titleSettingsButton,titleCreditsButton;
        GameAudio titleAudio;
        bool infoFromSettings;
        bool TitleUtilityOpen=>(titleSettings?.Root.activeSelf??false)||(titleInformation?.activeSelf??false);
        void BuildTitleMenus(Transform parent,GameConfig config)
        {
            titleAudio=gameObject.AddComponent<GameAudio>();titleAudio.Initialize(host.Preferences,1);
            titleSettingsButton=ui.Button(parent,"TitleSettings","設定",new Vector2(.61f,.30f),new Vector2(.96f,.39f),()=>{
                titleSettings.Root.SetActive(true);titleSettings.Refresh();EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseSettings"));});
            titleCreditsButton=ui.Button(parent,"TitleCredits","クレジット",new Vector2(.61f,.19f),new Vector2(.96f,.28f),()=>ShowTitleInformation(false,false));
            titleSettings=new SettingsView(ui,parent,()=>host.Preferences,edit=>{
                bool saved=host.ChangeTitleSettings(edit);if(saved)titleAudio.SetPreferences(host.Preferences);return saved;
            },()=>"設定は進行の再開前にも保存できます。\n最大8時間・基準収益の50%を不在時に精算。\n"+(host.SettingsError??host.Error??host.Loaded?.message)+"\n内容 1.0.0 / "+config.buildNumber,CloseTitleUtility,()=>ShowTitleInformation(true,true),()=>{});
            var panel=ui.Panel("TitleInformation",parent,new Color(.025f,.06f,.1f),Vector2.zero,Vector2.one);panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            titleInformation=panel.gameObject;titleInfoHeading=ui.Label(panel,"",42,new Vector2(.08f,.88f),new Vector2(.92f,.98f));
            var credits=ui.ScrollContent("CreditsScroll",panel,new Vector2(.10f,.15f),new Vector2(.90f,.87f));titleCreditsScroll=credits.parent.parent.gameObject;
            ui.Label(ui.FlowCard("CreditsText",credits,700),"ゲーム・画像・音楽\n本プロジェクトのオリジナル制作\n\n日本語フォント\nNoto Sans CJK JP — SIL Open Font License 1.1\n\n開発基盤\nUnity / Unity UI / TextMeshPro / Newtonsoft.Json\n\n各ライセンス全文は同梱のLicensesフォルダを参照してください。\n通信・アカウント・課金は必要ありません。",30,new Vector2(.04f,.03f),new Vector2(.96f,.97f));
            var help=ui.ScrollContent("TitleHelpScroll",panel,new Vector2(.10f,.15f),new Vector2(.90f,.87f));titleHelpScroll=help.parent.parent.gameObject;
            ui.Label(ui.FlowCard("Controls",help,300),"操作\n1/2/3：チーム/設備/リーグ　Space：応援\nTab/Shift+Tab：前後の選択　Enter：決定\nEsc：最前面を閉じる。メインでは一時停止。\nスライダーは左右、スクロールバーは上下キーで調整できます。",30,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            for(int i=0;i<8;i++)ui.Label(ui.FlowCard("Guide"+i,help,220),$"案内 {i+1}/8\n"+GamePresentation.GuideDescription(i),30,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            ui.Button(panel,"CloseTitleInformation","戻る",new Vector2(.30f,.025f),new Vector2(.70f,.12f),CloseTitleUtility);
            titleInformation.SetActive(false);
            ui.Navigation.ScopeProvider=()=>confirmation!=null&&confirmation.activeSelf?confirmation.transform:
                titleInformation.activeSelf?titleInformation.transform:titleSettings.Root.activeSelf?titleSettings.Root.transform:ui.Root;
        }
        void ShowTitleInformation(bool help,bool fromSettings)
        {
            infoFromSettings=fromSettings;titleSettings.Root.SetActive(false);titleInformation.SetActive(true);
            titleHelpScroll.SetActive(help);titleCreditsScroll.SetActive(!help);titleInfoHeading.text=help?"遊び方":"クレジット";
            EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseTitleInformation"));
        }
        void CloseTitleUtility()
        {
            if(titleInformation.activeSelf&&infoFromSettings)
            {infoFromSettings=false;titleInformation.SetActive(false);titleSettings.Root.SetActive(true);EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseSettings"));return;}
            titleInformation.SetActive(false);titleSettings.Root.SetActive(false);EventSystem.current.SetSelectedGameObject(titleSettingsButton.gameObject);
        }
    }
}
