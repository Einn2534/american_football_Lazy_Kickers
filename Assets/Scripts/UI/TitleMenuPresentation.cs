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
        RectTransform titleHeading, titleField, newGamePrompt;
        UnityEngine.UI.Button cancelNewGame, confirmNewGame;
        UnityEngine.UI.RawImage titleIllustration;
        Vector2 lastTitleSize;
        bool infoFromSettings, lastCanContinue, lastTitleNotice, lastTitleRetry;
        bool TitleUtilityOpen=>(titleSettings?.Root.activeSelf??false)||(titleInformation?.activeSelf??false);
        void BuildTitleMenus(Transform parent,GameConfig config)
        {
            titleAudio=gameObject.AddComponent<GameAudio>();titleAudio.Initialize(host.Preferences,1);
            titleSettingsButton=ui.Button(parent,"TitleSettings","設定",new Vector2(.61f,.30f),new Vector2(.96f,.39f),()=>{
                titleSettings.Root.SetActive(true);titleSettings.Refresh();EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseSettings"));});
            titleCreditsButton=ui.Button(parent,"TitleCredits","クレジット",new Vector2(.61f,.19f),new Vector2(.96f,.28f),()=>ShowTitleInformation(false,false));
            titleSettings=new SettingsView(ui,parent,()=>host.Preferences,edit=>{
                bool saved=host.ChangeTitleSettings(edit);if(saved)titleAudio.SetPreferences(host.Preferences);return saved;
            },()=>"設定は進行の再開前にも保存できます。\n最大8時間・基準収益の50%を不在時に精算。\n"+(host.SettingsError??host.Error??host.Loaded?.message)+"\n"+ui.VersionText(config.buildNumber),CloseTitleUtility,()=>ShowTitleInformation(true,true),()=>{});
            var panel=ui.Panel("TitleInformation",parent,new Color(.025f,.06f,.1f),Vector2.zero,Vector2.one);panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            titleInformation=panel.gameObject;titleInfoHeading=ui.Label(panel,"",42,new Vector2(.08f,.88f),new Vector2(.92f,.98f));
            var credits=ui.ScrollContent("CreditsScroll",panel,new Vector2(.10f,.15f),new Vector2(.90f,.87f));titleCreditsScroll=credits.parent.parent.gameObject;
            string licenses = ui.TouchLayout ? "ライセンス文書はアプリに同梱しています。" : "各ライセンス全文は同梱のLicensesフォルダを参照してください。";
            ui.Label(ui.FlowCard("CreditsText",credits,760),ui.VersionText(config.buildNumber)+"\n\nゲーム・キャラクター・音楽\n本プロジェクト制作\n\nスマートフォン版のUI素材\nFree Game UI Assets（CC0 1.0）\n\n日本語フォント\nNoto Sans CJK JP — SIL Open Font License 1.1\n\n開発基盤\nUnity / Unity UI / TextMeshPro / Newtonsoft.Json\n\n"+licenses+(ui.TouchLayout ? "\nプライバシーポリシー・お問い合わせは「設定」へ。" : ""),30,new Vector2(.04f,.03f),new Vector2(.96f,.97f));
            var help=ui.ScrollContent("TitleHelpScroll",panel,new Vector2(.10f,.15f),new Vector2(.90f,.87f));titleHelpScroll=help.parent.parent.gameObject;
            ui.Label(ui.FlowCard("Controls",help,300), ui.TouchLayout ? "操作\n"+UiFactory.TouchControls : "操作\n1/2/3：チーム/設備/リーグ　Space：応援\nTab/Shift+Tab：前後の選択　Enter：決定\nEsc：最前面を閉じる。メインでは一時停止。\nスライダーは左右、スクロールバーは上下キーで調整できます。",30,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            for(int i=0;i<8;i++)ui.Label(ui.FlowCard("Guide"+i,help,220),$"案内 {i+1}/8\n"+GamePresentation.GuideDescription(i),30,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            ui.Button(panel,"CloseTitleInformation","戻る",new Vector2(.30f,.025f),new Vector2(.70f,.12f),CloseTitleUtility);
            titleInformation.SetActive(false);
            ui.Navigation.ScopeProvider=()=>confirmation!=null&&confirmation.activeSelf?confirmation.transform:
                titleInformation.activeSelf?titleInformation.transform:titleSettings.Root.activeSelf?titleSettings.Root.transform:ui.Root;
        }
        void BuildTitleCover(RectTransform background)
        {
            background.GetComponent<UnityEngine.UI.Image>().color = new Color32(10,22,39,255);
            titleField = ui.Panel("KickoffCover", background, Color.clear, Vector2.zero, Vector2.one);
            var art = new GameObject("KickoffIllustration", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            art.transform.SetParent(titleField, false);
            UiFactory.Place(art.transform, 0, .19f, 1, 1);
            titleIllustration = art.GetComponent<UnityEngine.UI.RawImage>();
            titleIllustration.texture = Resources.Load<Texture2D>("Art/Kickoff22");
            titleIllustration.raycastTarget = false;

            var nameplate = ui.Panel("KickoffNameplate", titleField, Color.white, Vector2.zero, new Vector2(1,.19f));
            nameplate.GetComponent<UnityEngine.UI.Image>().color = new Color32(13,35,59,255);
            ui.Panel("GoldTrim",nameplate,new Color32(255,184,61,255),new Vector2(0,.96f),Vector2.one);
            ui.Panel("SkyTrim",nameplate,new Color32(62,180,248,255),Vector2.zero,new Vector2(1,.024f));
            titleHeading.SetParent(nameplate, false);
            var wordmark = titleHeading.GetComponent<TextMeshProUGUI>();
            wordmark.fontStyle = FontStyles.Bold | FontStyles.Italic;
            wordmark.color = new Color32(255,248,219,255);
            wordmark.alignment = TextAlignmentOptions.Center;
            wordmark.fontSizeMax = 78;
            wordmark.textWrappingMode = TextWrappingModes.NoWrap;
            wordmark.margin = Vector4.zero;
            UiFactory.Place(titleHeading,.04f,.07f,.96f,.92f);
        }

        void CropTitleCover(float width, float height)
        {
            var texture = titleIllustration.texture;
            if (!texture || width <= 0 || height <= 0) return;
            float ratio = width / (height*.81f) * texture.height / texture.width;
            float u = Mathf.Min(1,ratio), v = Mathf.Min(1,1/ratio);
            titleIllustration.uvRect = new Rect((1-u)*.5f,(1-v)*.58f,u,v);
        }

        void LayoutPhoneTitle(bool hasNotice, bool showRetry)
        {
            Vector2 size = ((RectTransform)ui.Root).rect.size;
            bool canContinue = host.CanContinue;
            if (size.x <= 0 || size.y <= 0) return;
            if (size == lastTitleSize && canContinue == lastCanContinue && hasNotice == lastTitleNotice && showRetry == lastTitleRetry) return;
            lastTitleSize = size;
            lastCanContinue = canContinue;
            lastTitleNotice = hasNotice;
            lastTitleRetry = showRetry;
            var primary = canContinue ? continued : start;
            var secondary = canContinue ? start : continued;
            UiFactory.StylePhoneButton(primary,true);
            UiFactory.StylePhoneButton(secondary,false);
            primary.GetComponentInChildren<TextMeshProUGUI>(true).fontSizeMax = 49;
            secondary.GetComponentInChildren<TextMeshProUGUI>(true).fontSizeMax = 32;
            message.color = new Color32(220,234,246,255);
            if (size.x < size.y)
            {
                float utilityBottom = showRetry ? .123f : .055f;
                UiFactory.Place(retry.transform,.065f,.025f,.935f,.105f);
                UiFactory.Place(titleSettingsButton.transform,.065f,utilityBottom,.494f,utilityBottom+.082f);
                UiFactory.Place(titleCreditsButton.transform,.506f,utilityBottom,.935f,utilityBottom+.082f);
                float primaryBottom = utilityBottom+.103f;
                if (canContinue)
                {
                    UiFactory.Place(secondary.transform,.065f,primaryBottom,.935f,primaryBottom+.080f);
                    primaryBottom+=.100f;
                }
                UiFactory.Place(primary.transform,.065f,primaryBottom,.935f,primaryBottom+.113f);
                float coverBottom = primaryBottom+.135f;
                if (hasNotice)
                {
                    UiFactory.Place(message.transform,.055f,coverBottom,.945f,coverBottom+.112f);
                    coverBottom+=.126f;
                }
                UiFactory.Place(titleField,0,coverBottom,1,1);
                CropTitleCover(size.x,size.y*(1-coverBottom));
                UiFactory.Place(confirmation.transform,.05f,.21f,.95f,.79f);
                UiFactory.Place(newGamePrompt,.06f,.48f,.94f,.96f);
                UiFactory.Place(cancelNewGame.transform,.09f,.265f,.91f,.445f);
                UiFactory.Place(confirmNewGame.transform,.09f,.045f,.91f,.225f);
            }
            else
            {
                UiFactory.Place(titleField,.015f,.15f,.57f,.98f);
                CropTitleCover(size.x*.555f,size.y*.83f);
                float primaryBottom = canContinue ? .51f : .37f;
                UiFactory.Place(primary.transform,.60f,primaryBottom,.97f,primaryBottom+.16f);
                UiFactory.Place(secondary.transform,.60f,.36f,.97f,.49f);
                UiFactory.Place(titleSettingsButton.transform,.60f,.21f,.97f,.34f);
                UiFactory.Place(titleCreditsButton.transform,.60f,.06f,.97f,.19f);
                UiFactory.Place(message.transform,.60f,primaryBottom+.18f,.97f,.96f);
                UiFactory.Place(retry.transform,.03f,.01f,.31f,.13f);
                UiFactory.Place(confirmation.transform,.12f,.18f,.88f,.82f);
                UiFactory.Place(newGamePrompt,.05f,.38f,.95f,.92f);
                UiFactory.Place(cancelNewGame.transform,.08f,.09f,.46f,.28f);
                UiFactory.Place(confirmNewGame.transform,.54f,.09f,.92f,.28f);
            }
        }
        void ShowTitleInformation(bool help,bool fromSettings)
        {
            infoFromSettings=fromSettings;titleSettings.Root.SetActive(false);titleInformation.SetActive(true);
            titleHelpScroll.SetActive(help);titleCreditsScroll.SetActive(!help);titleInfoHeading.text=help?"遊び方":"クレジット";
            EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseTitleInformation"));
        }
        void CloseTitleUtility()
        {
            if(titleSettings.TryClosePrivacy())return;
            if(titleInformation.activeSelf&&infoFromSettings)
            {infoFromSettings=false;titleInformation.SetActive(false);titleSettings.Root.SetActive(true);EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseSettings"));return;}
            titleInformation.SetActive(false);titleSettings.Root.SetActive(false);EventSystem.current.SetSelectedGameObject(titleSettingsButton.gameObject);
        }
    }
}
