using System.Collections;
using LazyKickers.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;

namespace LazyKickers.UI
{
    public sealed class Bootstrap : MonoBehaviour
    {
        UiFactory ui;
        ProfileHost host;
        TextMeshProUGUI message;
        UnityEngine.UI.Button start,continued,retry,openFolder,quit;
        GameObject confirmation;
        void Start()
        {
            Application.runInBackground=true; Application.targetFrameRate=60;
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
            ui=new UiFactory();
            var bg=ui.Panel("Background",ui.Root,new Color(.035f,.065f,.10f),Vector2.zero,Vector2.one);
            ui.Label(bg,"アメフト放置ゲーム",60,new Vector2(.1f,.79f),new Vector2(.9f,.93f));
            ui.Label(bg,"1.0.0 / "+config.buildNumber+" 成長と保存 検証ビルド",30,new Vector2(.1f,.70f),new Vector2(.9f,.78f));
            message=ui.Label(bg,host.Loaded?.message ?? host.Error,27,new Vector2(.1f,.56f),new Vector2(.9f,.69f));
            start=ui.Button(bg,"NewGame","はじめから",new Vector2(.30f,.44f),new Vector2(.70f,.53f),RequestNewGame);
            continued=ui.Button(bg,"Continue","つづきから",new Vector2(.30f,.32f),new Vector2(.70f,.41f),()=>{NewGameTiming.Begin();host.ContinueGame();});
            retry=ui.Button(bg,"RetryStart","保存の再試行",new Vector2(.30f,.20f),new Vector2(.70f,.29f),()=>host.RetryStart());
            openFolder=ui.Button(bg,"OpenSaveFolder","保存場所を開く",new Vector2(.08f,.06f),new Vector2(.46f,.15f),host.OpenSaveFolder);
            quit=ui.Button(bg,"Quit","終了",new Vector2(.54f,.06f),new Vector2(.92f,.15f),Application.Quit);
            var panel=ui.Panel("NewGameConfirmation",bg,new Color(.025f,.06f,.10f,.99f),new Vector2(.12f,.18f),new Vector2(.88f,.82f));
            panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            ui.Label(panel,"はじめから開始しますか？\n進行・実績を初期化します。\n既存ファイルは日時付きで退避します。",34,new Vector2(.05f,.38f),new Vector2(.95f,.92f));
            var cancel=ui.Button(panel,"CancelNewGame","戻る",new Vector2(.08f,.09f),new Vector2(.46f,.28f),()=>confirmation.SetActive(false));
            ui.Button(panel,"ConfirmNewGame","新規開始する",new Vector2(.54f,.09f),new Vector2(.92f,.28f),BeginNewGame);
            confirmation=panel.gameObject; confirmation.SetActive(false);
            EventSystem.current.SetSelectedGameObject(host.CanContinue?continued.gameObject:start.gameObject);
            if(host.Duplicate) StartCoroutine(ExitDuplicate());
#if UNITY_EDITOR || LAZYKICKERS_QA
            if(QaTitleProbe.Requested)gameObject.AddComponent<QaTitleProbe>().Initialize(host);
            else if(QaStartup.Enabled && host.Store!=null)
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
        void Update()
        {
            if(message==null) return;
            bool pending=host.Store?.HasPending ?? false;
            start.interactable=host.Store!=null && !pending && !confirmation.activeSelf;
            continued.interactable=host.CanContinue && !confirmation.activeSelf;
            retry.interactable=(host.Error!=null || host.Loaded?.status==LazyKickers.Save.LoadStatus.Unreadable) && !confirmation.activeSelf;
            openFolder.interactable=quit.interactable=!confirmation.activeSelf;
            message.text=host.Error ?? host.Loaded?.message;
            if(Input.GetKeyDown(KeyCode.Escape) && confirmation.activeSelf) confirmation.SetActive(false);
        }
        IEnumerator ExitDuplicate() { yield return new WaitForSecondsRealtime(2); Application.Quit(); }
        void OnDestroy() { ui?.Dispose(); }
    }
}
