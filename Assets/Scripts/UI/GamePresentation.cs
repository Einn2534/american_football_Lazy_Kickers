using System.Diagnostics;
using System.Globalization;
using LazyKickers.Core;
using LazyKickers.Simulation;
using TMPro;
using UnityEngine;

namespace LazyKickers.UI
{
    public sealed class GamePresentation : MonoBehaviour
    {
        public FootballSimulation Simulation { get; private set; }
        public SimulationClock Clock { get; private set; }
        UiFactory ui; TextMeshProUGUI status; FieldGraphic field; GameObject pausePanel;
        double nextStatus, nextReport, lastUpdateWall;
        readonly Stopwatch wall = new Stopwatch(); bool firstReported;
        public double WallSeconds => wall.Elapsed.TotalSeconds;
        System.Action step;
        public void Initialize(GameConfig config)
        {
            Simulation = new FootballSimulation(config, new GameState()); Clock = new SimulationClock(config.rules); step=Simulation.Step;
            ui = new UiFactory();
            var bg = ui.Panel("Background",ui.Root,new Color(.035f,.065f,.10f),Vector2.zero,Vector2.one);
            ui.Label(bg,"アメフト放置ゲーム  1.0.0 / "+config.buildNumber,38,new Vector2(.02f,.88f),new Vector2(.72f,.98f));
            status = ui.Label(bg,"",34,new Vector2(.72f,.4f),new Vector2(.98f,.88f));
            ui.Label(bg,"RBは自動でボールを運びます。\n右端に到達すると10コイン。",28,new Vector2(.02f,.02f),new Vector2(.72f,.12f));
            ui.Label(bg,"工程用の図形表示です。\n保存・購入は次工程で実装します。",25,new Vector2(.72f,.15f),new Vector2(.98f,.4f));
            var frame = ui.Panel("FieldArea",bg,Color.clear,new Vector2(.03f,.15f),new Vector2(.70f,.86f));
            var fieldGo = new GameObject("Field",typeof(RectTransform),typeof(CanvasRenderer),typeof(FieldGraphic),typeof(UnityEngine.UI.AspectRatioFitter));
            fieldGo.transform.SetParent(frame,false);
            var aspect = fieldGo.GetComponent<UnityEngine.UI.AspectRatioFitter>(); aspect.aspectMode=UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio=100f/60;
            field=fieldGo.GetComponent<FieldGraphic>(); field.raycastTarget=false; field.Simulation=Simulation;
            ui.Button(bg,"Pause","一時停止",new Vector2(.75f,.03f),new Vector2(.97f,.12f),()=>SetPaused(true));
            var pause = ui.Panel("PausePanel",bg,new Color(.02f,.04f,.07f,.98f),new Vector2(.2f,.2f),new Vector2(.8f,.8f));
            pause.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            ui.Label(pause,"一時停止中",44,new Vector2(.1f,.65f),new Vector2(.9f,.87f));
            ui.Button(pause,"Resume","再開",new Vector2(.2f,.36f),new Vector2(.8f,.56f),()=>SetPaused(false));
            ui.Button(pause,"QuitGame","終了（この工程は未保存）",new Vector2(.2f,.08f),new Vector2(.8f,.28f),Application.Quit);
            pausePanel=pause.gameObject; pausePanel.SetActive(false);
            Simulation.Touchdown += OnTouchdown; nextReport=60; wall.Start();
            UnityEngine.Debug.Log("M1_NEW_GAME build="+config.buildNumber+" normalValues=true seed=1947 (no random draws in M1)");
#if UNITY_EDITOR || LAZYKICKERS_QA
            if (QaStartup.Enabled) gameObject.AddComponent<QaStartup>().Initialize(this);
#endif
        }
        void Update()
        {
            if (Simulation == null) return;
            if (Input.GetKeyDown(KeyCode.Escape)) SetPaused(!Clock.Paused);
            double now=wall.Elapsed.TotalSeconds;
            double elapsed=now-lastUpdateWall; lastUpdateWall=now;
            Clock.Advance(elapsed,step);
            field.Interpolation=Mathf.Clamp01((float)(Clock.Remainder/Simulation.Config.rules.tickSeconds)); field.SetVerticesDirty();
            if (wall.Elapsed.TotalSeconds >= nextStatus)
            {
                nextStatus=wall.Elapsed.TotalSeconds+.2;
                status.text=$"L1 練習場\n\n{Simulation.State.coins:N0} コイン\nTD {Simulation.State.lifetimeTD:N0}\n\nRB 1人\n在庫 {Simulation.Supply.Inventory} / 50\n供給 0.5球 / 秒\n\n経過 {Simulation.Seconds:F1}秒";
            }
            if (wall.Elapsed.TotalSeconds >= nextReport) { Report("M1_HEARTBEAT"); nextReport+=60; }
        }
        void OnTouchdown(long reward)
        {
            if (firstReported) return;
            firstReported=true; Report("M1_FIRST_TD");
            UnityEngine.Debug.Log("FIRST_TD_FROM_NEW_GAME_CLICK seconds="+NewGameTiming.ElapsedSeconds.ToString("F3",CultureInfo.InvariantCulture)+" build="+Simulation.Config.buildNumber);
            NewGameTiming.Clear();
        }
        void Report(string tag)
        {
            UnityEngine.Debug.Log(tag+" wall="+wall.Elapsed.TotalSeconds.ToString("F3",CultureInfo.InvariantCulture)+
                " sim="+Simulation.Seconds.ToString("F3",CultureInfo.InvariantCulture)+" td="+Simulation.State.lifetimeTD+
                " coins="+Simulation.State.coins+" stock="+Simulation.Supply.Inventory+" active="+Simulation.ActiveAttackCount);
        }
        public void SetPaused(bool paused) { Clock.SetPaused(paused); lastUpdateWall=wall.Elapsed.TotalSeconds; pausePanel.SetActive(paused); }
        void OnApplicationQuit() { if (Simulation != null) Report("M1_EXIT"); }
        void OnDestroy() { if (Simulation != null) Simulation.Touchdown -= OnTouchdown; ui?.Dispose(); }
    }
}
