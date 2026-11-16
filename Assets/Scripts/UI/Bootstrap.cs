using LazyKickers.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace LazyKickers.UI
{
    public sealed class Bootstrap : MonoBehaviour
    {
        UiFactory ui;
        void Start()
        {
            Application.runInBackground = true; Application.targetFrameRate = 60;
            var config = GameConfig.Load();
            Debug.Log("BOOT_OK content=" + config.contentVersion + " editor=" + Application.unityVersion);
            var scene = SceneManager.GetActiveScene().name;
            if (scene == "Bootstrap") { SceneManager.LoadScene("Title"); return; }
            if (scene == "Game") { gameObject.AddComponent<GamePresentation>().Initialize(config); return; }
            ui = new UiFactory();
            var bg = ui.Panel("Background", ui.Root, new Color(.035f,.065f,.10f), Vector2.zero, Vector2.one);
            ui.Label(bg, "アメフト放置ゲーム", 64, new Vector2(.1f,.69f), new Vector2(.9f,.84f));
            ui.Label(bg, "1.0.0 / " + config.buildNumber + " 最初のTD 検証ビルド", 30, new Vector2(.1f,.59f), new Vector2(.9f,.67f));
            ui.Label(bg, "制作中です。この工程では保存機能はありません。", 26, new Vector2(.1f,.49f), new Vector2(.9f,.57f));
            var start = ui.Button(bg, "NewGame", "はじめから", new Vector2(.35f,.32f), new Vector2(.65f,.42f), () => { NewGameTiming.Begin(); SceneManager.LoadScene("Game"); });
            ui.Button(bg, "Quit", "終了", new Vector2(.35f,.16f), new Vector2(.65f,.26f), Application.Quit);
            EventSystem.current.SetSelectedGameObject(start.gameObject);
#if UNITY_EDITOR || LAZYKICKERS_QA
            if (QaStartup.Enabled) StartCoroutine(QaStartup.StartNewGame(start));
#endif
        }
        void OnDestroy() { ui?.Dispose(); }
    }
}
