using System.Collections;
using LazyKickers.Core;
using LazyKickers.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;

namespace LazyKickers.UI
{
    public sealed partial class Bootstrap : MonoBehaviour
    {
        UiFactory ui;
        ProfileHost host;
        TextMeshProUGUI message;
        UnityEngine.UI.Button start,continued,retry,openFolder,quit;
        GameObject confirmation;
#if UNITY_EDITOR
        public static bool TestTouchLayout;
#endif
        void Start()
        {
            Application.runInBackground=!Application.isMobilePlatform; Application.targetFrameRate=60;
            var config=GameConfig.Load();
#if UNITY_EDITOR || LAZYKICKERS_QA
            QaStartup.ApplyFixture(config);
#endif
            host=ProfileHost.Ensure(config);
            Debug.Log("BOOT_OK content="+config.contentVersion+" build="+config.buildNumber+" editor="+Application.unityVersion);
            var scene=SceneManager.GetActiveScene().name;
            if(scene=="Bootstrap") { SceneManager.LoadScene("Title"); return; }
            if(scene=="Game")
            {
                if(host.Session==null) { SceneManager.LoadScene("Title"); return; }
                gameObject.AddComponent<GamePresentation>().Initialize(config,host.Session); return;
            }
#if UNITY_EDITOR
            ui=new UiFactory(TestTouchLayout||Application.isMobilePlatform);
#else
            ui=new UiFactory();
#endif
            var bg=ui.Panel("Background",ui.Root,new Color(.035f,.065f,.10f),Vector2.zero,Vector2.one);
            titleHeading=ui.Label(bg,UiFactory.GameTitle,60,new Vector2(.1f,.79f),new Vector2(.9f,.93f)).rectTransform;
            BuildTitleCover(bg,config);
            if (!ui.TouchLayout)
            {
                UiFactory.Place(titleField,.025f,.12f,.57f,.96f);
                ui.Root.Find("VersionOverlay")?.gameObject.SetActive(false);
            }
            ui.ApplyScale(host.Preferences.uiScale);
            SettingsView.ApplyScreen(host.Preferences,ui);
            message=ui.Label(bg,TitleNotice(),27,new Vector2(.60f,.62f),new Vector2(.97f,.77f));
            start=ui.Button(bg,"NewGame","はじめから",new Vector2(.61f,.52f),new Vector2(.96f,.61f),RequestNewGame);
            continued=ui.Button(bg,"Continue","つづきから",new Vector2(.61f,.41f),new Vector2(.96f,.50f),()=>{NewGameTiming.Begin();host.ContinueGame();});
            retry=ui.Button(bg,"RetryStart","保存の再試行",new Vector2(.03f,.005f),new Vector2(.27f,.08f),()=>host.RetryStart());
            if (!ui.TouchLayout)
            {
                openFolder=ui.Button(bg,"OpenSaveFolder","保存場所を開く",new Vector2(.30f,.005f),new Vector2(.57f,.08f),host.OpenSaveFolder);
                quit=ui.Button(bg,"Quit","終了",new Vector2(.61f,.08f),new Vector2(.96f,.17f),Application.Quit);
            }
            BuildTitleMenus(bg,config);
            var panel=ui.Panel("NewGameConfirmation",bg,new Color(.025f,.06f,.10f,.99f),new Vector2(.12f,.18f),new Vector2(.88f,.82f));
            panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            newGamePrompt=ui.Label(panel,"はじめから開始しますか？\n進行・実績を初期化します。\n既存ファイルは日時付きで退避します。",34,new Vector2(.05f,.38f),new Vector2(.95f,.92f)).rectTransform;
            cancelNewGame=ui.Button(panel,"CancelNewGame","戻る",new Vector2(.08f,.09f),new Vector2(.46f,.28f),()=>confirmation.SetActive(false));
            confirmNewGame=ui.Button(panel,"ConfirmNewGame","新規開始する",new Vector2(.54f,.09f),new Vector2(.92f,.28f),BeginNewGame);
            confirmation=panel.gameObject; confirmation.SetActive(false);
            if (ui.TouchLayout)
            {
                UiFactory.StylePhoneButton(titleSettingsButton, false);
                UiFactory.StylePhoneButton(titleCreditsButton, false);
                UiFactory.StylePhoneButton(retry, false);
                ui.StylePhoneDialog(confirmation, cancelNewGame);
                ui.StylePhoneDialog(titleInformation);
                ui.StylePhoneDialog(titleSettings.Root);
                UpdateTitleActions();
            }
            EventSystem.current.SetSelectedGameObject(host.CanContinue?continued.gameObject:start.gameObject);
            if(host.Duplicate) StartCoroutine(ExitDuplicate());
#if UNITY_EDITOR || LAZYKICKERS_QA
            if(QaTitleProbe.Requested)gameObject.AddComponent<QaTitleProbe>().Initialize(host);
            else if(QaStartup.Enabled && host.Store!=null && !host.HasPlayed)
            {
                if(QaStartup.ContinueRequested && host.CanContinue)StartCoroutine(QaStartup.Activate(continued,"Continue"));
                else if(!QaStartup.ContinueRequested && !host.Store.HasFiles)StartCoroutine(QaStartup.StartNewGame(start));
                else Debug.LogError("QA_SETUP_FAILED: 既存データを自動初期化しません。検証プロファイルと起動モードを確認してください。");
            }
#endif
        }
        void RequestNewGame()
        {
            if(host.Store==null || host.Store.HasPending) return;
            if(host.Store.HasFiles)
            {
                confirmation.SetActive(true);
                EventSystem.current.SetSelectedGameObject(GameObject.Find("CancelNewGame"));
            }
            else BeginNewGame();
        }
        void BeginNewGame() { NewGameTiming.Begin(); host.StartNewGame(); }
        string TitleNotice()
        {
            var load=host.Loaded;
            return host.SettingsError??host.Error??(load==null || load.status==LoadStatus.New || load.status==LoadStatus.Loaded ? "" : load.message);
        }
        void Update()
        {
            if(message==null) return;
            UpdateTitleActions();
            if(WindowInput.Active && Input.GetKeyDown(KeyCode.Escape))
            {if(confirmation.activeSelf){confirmation.SetActive(false);EventSystem.current.SetSelectedGameObject(start.gameObject);}else if(TitleUtilityOpen)CloseTitleUtility();}
        }
        void UpdateTitleActions()
        {
            bool pending=host.Store?.HasPending ?? false;
            bool modal=confirmation.activeSelf||TitleUtilityOpen;
            start.interactable=host.Store!=null && !pending && !modal;
            continued.interactable=host.CanContinue && !modal;
            bool showRetry=host.Error!=null || host.Loaded?.status==LoadStatus.Unreadable;
            retry.interactable=showRetry && !modal;
            titleDemo.Running=!modal;
            titleDemo.ApplyPreferences(host.Preferences);
            string notice=TitleNotice();
            message.text=notice;
            if (!ui.TouchLayout)
            {
                openFolder.interactable=quit.interactable=!modal;
                var size=((RectTransform)ui.Root).rect.size;
                if(size!=lastTitleSize || lastCanContinue!=host.CanContinue)
                {
                    lastTitleSize=size;
                    lastCanContinue=host.CanContinue;
                    UiFactory.StylePhoneButton(start,!lastCanContinue);
                    UiFactory.StylePhoneButton(continued,lastCanContinue);
                }
            }
            else
            {
                retry.gameObject.SetActive(showRetry);
                continued.gameObject.SetActive(host.CanContinue);
                LayoutPhoneTitle(!string.IsNullOrEmpty(notice),showRetry);
            }
            titleSettingsButton.interactable=titleCreditsButton.interactable=!modal&&!host.Duplicate;
        }
        IEnumerator ExitDuplicate() { yield return new WaitForSecondsRealtime(2); Application.Quit(); }
        void OnDestroy() { ui?.Dispose(); }
    }
}
