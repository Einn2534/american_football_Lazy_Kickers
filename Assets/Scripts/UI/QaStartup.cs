#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.Collections;
using System.IO;
using System.Globalization;
using LazyKickers.Economy;
using UnityEngine;

namespace LazyKickers.UI
{
    // 検証専用。通常UIイベントと通常実時間を使用し、時計・通貨・進行値を書き換えない。
    public sealed class QaStartup : MonoBehaviour
    {
        static bool Flag(string name)=>Array.IndexOf(Environment.GetCommandLineArgs(),name)>=0;
        public static bool ContinueRequested=>Flag("-qaContinue");
        public static bool Enabled=>Flag("-qaStart") || ContinueRequested;
        static bool ModeM2=>Flag("-qaM2");
        static bool ModeM3=>Flag("-qaM3");
        static bool ModeM4=>Flag("-qaM4");
        public static string ProfileDirectory
        {
            get
            {
                var args=Environment.GetCommandLineArgs(); int index=Array.IndexOf(args,"-qaProfile");
                if(index<0)return null;
                if(index+1>=args.Length || !System.Text.RegularExpressions.Regex.IsMatch(args[index+1],"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,63}$"))throw new ArgumentException("検証プロフィール名が不正です。");
                return Path.Combine(Application.persistentDataPath,"Verification",args[index+1]);
            }
        }
        GamePresentation game;
        string directory;
        bool capturedFirst,capturedEnd,firstBallReported,hireRequested,supplyRequested,growthCaptured,pauseRequested,quitRequested;
        long initialTD;
        double quitAt;
        bool visitedL2,returnedL1,blockCaptured;
        double enteredL2At;
        long initialRbTD,initialWrTD;
        bool flightCaptured,mixedCaptured,flightMoveRequested;
        public static IEnumerator StartNewGame(UnityEngine.UI.Button button)=>Activate(button,"NewGame");
        public static IEnumerator Activate(UnityEngine.UI.Button button,string action)
        {
            yield return null;
            Debug.Log("QA_INPUT source=automatic-ui-event action="+action); button.onClick.Invoke();
        }
        public void Initialize(GamePresentation presentation)
        {
            game=presentation; initialTD=game.Session.State.lifetimeTD;
            initialRbTD=game.Session.State.roleTD[0];initialWrTD=game.Session.State.roleTD[3];
            var args=Environment.GetCommandLineArgs(); int index=Array.IndexOf(args,"-qaEvidenceDirectory");
            directory=index>=0 && index+1<args.Length?args[index+1]:Path.Combine(Application.persistentDataPath,"qa-evidence");
            Directory.CreateDirectory(directory);
            Debug.Log("QA_INITIAL_STATE mode="+(ContinueRequested?"continue":"new")+" coins="+game.Session.State.coins+" paidRB="+game.Session.State.paidHires[0]+" supply="+game.Session.State.levels[4]+" td="+initialTD+" runtimeStock="+game.Simulation.Supply.Inventory);
            if(ContinueRequested)StartCoroutine(CaptureAfterUiRefresh("resumed-initial.png"));
        }
        void Update()
        {
            if(game==null)return;
            if(!firstBallReported && game.Simulation.ActiveAttackCount>0)
            {
                firstBallReported=true; Debug.Log("QA_FIRST_BALL wall="+game.WallSeconds.ToString("F3",CultureInfo.InvariantCulture)+" sim="+game.Simulation.Seconds.ToString("F3",CultureInfo.InvariantCulture));
            }
            if(!capturedFirst && game.Session.State.lifetimeTD>initialTD)
            {capturedFirst=true;StartCoroutine(CaptureAfterUiRefresh("first-td.png"));}
            if(ModeM2){UpdateM2();return;}
            if(ModeM3){UpdateM3();return;}
            if(ModeM4){UpdateM4();return;}
            if(!capturedEnd && game.WallSeconds>=600){capturedEnd=true;StartCoroutine(CaptureAfterUiRefresh("ten-minutes.png"));}
            if(game.WallSeconds>=605)Application.Quit();
        }
        void UpdateM4()
        {
            var state=game.Session.State;bool flying=false;
            foreach(var ball in game.Simulation.Balls)if(ball.active && ball.state==LazyKickers.Simulation.BallState.Flying){flying=true;break;}
            if(!flightCaptured && flying){flightCaptured=true;StartCoroutine(CaptureAfterUiRefresh("pass-flight.png"));}
            if(!mixedCaptured && state.roleTD[0]>initialRbTD && state.roleTD[3]>initialWrTD)
            {
                mixedCaptured=true;Debug.Log("QA_M4_MIXED rbTD="+(state.roleTD[0]-initialRbTD)+" wrTD="+(state.roleTD[3]-initialWrTD)+" catches="+state.catches+" attempts="+state.passAttempts);
                StartCoroutine(CaptureAfterUiRefresh("mixed-scoring.png"));
            }
            if(!flightMoveRequested && mixedCaptured && game.WallSeconds>=60 && flying)
            {TryInvoke("LeagueTab");flightMoveRequested=TryInvoke("MoveLeague1");if(flightMoveRequested)Debug.Log("QA_M4_MOVE_REQUESTED_WHILE_FLYING");}
            if(flightMoveRequested && state.currentLeague==1 && !returnedL1)
            {
                returnedL1=true;quitAt=game.WallSeconds+10;
                Debug.Log("QA_M4_RETURNED activeAttacks="+game.Simulation.ActiveAttackCount+" catches="+state.catches+" rbTD="+state.roleTD[0]+" wrTD="+state.roleTD[3]);
                StartCoroutine(CaptureAfterUiRefresh("after-flight-move.png"));
            }
            if(!pauseRequested && ((returnedL1 && game.WallSeconds>=quitAt) || game.WallSeconds>=180))
            {
                if(!returnedL1 || !mixedCaptured)Debug.LogError("QA_FAILURE: M4の両役割得点と飛行中移動が完了しません。");
                pauseRequested=true;quitAt=game.WallSeconds+.3;Invoke("Pause");
            }
            if(pauseRequested && !quitRequested && game.WallSeconds>=quitAt && game.Clock.Paused){quitRequested=true;Invoke("QuitGame");}
        }
        void UpdateM3()
        {
            var state=game.Session.State;
            if(pauseRequested)
            {
                if(!quitRequested && game.WallSeconds>=quitAt && game.Clock.Paused){quitRequested=true;Invoke("QuitGame");}
                return;
            }
            if(!visitedL2 && state.currentLeague==2)
            {
                visitedL2=true;enteredL2At=game.WallSeconds;
                Debug.Log("QA_M3_L2_ENTERED wall="+enteredL2At.ToString("F3",CultureInfo.InvariantCulture)+" coins="+state.coins);
                StartCoroutine(CaptureAfterUiRefresh("l2-entered.png"));
            }
            if(visitedL2 && state.currentLeague==1)
            {
                if(!returnedL1)
                {returnedL1=true;quitAt=game.WallSeconds+15;Debug.Log("QA_M3_RETURNED_L1 coins="+state.coins+" blocks="+state.blocks+" l2td="+state.leagues[1].td);StartCoroutine(CaptureAfterUiRefresh("returned-l1.png"));}
                if(game.WallSeconds>=quitAt){pauseRequested=true;quitAt=game.WallSeconds+.3;Invoke("Pause");}
                return;
            }
            if(game.Clock.Paused || game.Session.Frozen)return;
            if(state.currentLeague==1)
            {
                if(state.highestLeague>=2){TryInvoke("LeagueTab");TryInvoke("MoveLeague2");return;}
                if(state.paidHires[0]<2 && game.Session.Economy.Quote(state,PurchaseKind.Hire,0,PurchaseAmount.One).count>0)
                {TryInvoke("TeamTab");TryInvoke("Hire0");return;}
                if(state.paidHires[0]>=2 && state.levels[4]==0 && game.Session.Economy.Quote(state,PurchaseKind.Upgrade,4,PurchaseAmount.One).count>0)
                {TryInvoke("EquipmentTab");TryInvoke("Upgrade4");}
            }
            else if(state.currentLeague==2)
            {
                if(state.paidHires[1]<3 && game.Session.Economy.Quote(state,PurchaseKind.Hire,1,PurchaseAmount.One).count>0)
                {TryInvoke("TeamTab");TryInvoke("Hire1");}
                if(!blockCaptured && state.blocks>=3)
                {blockCaptured=true;StartCoroutine(CaptureAfterUiRefresh("ol-blocks.png"));}
                if(state.paidHires[1]>=3 && state.blocks>=20 && state.leagues[1].td>=5 && game.WallSeconds-enteredL2At>=45)
                {TryInvoke("LeagueTab");TryInvoke("MoveLeague1");}
            }
            if(game.WallSeconds>=590){Debug.LogError("QA_FAILURE: M3の通し操作が時間内に完了しません。");pauseRequested=true;quitAt=game.WallSeconds+.3;Invoke("Pause");}
        }
        void UpdateM2()
        {
            var state=game.Session.State;
            if(!ContinueRequested && !game.Clock.Paused && !game.Session.Frozen)
            {
                if(!hireRequested && state.paidHires[0]==0 && game.Session.Economy.Quote(state,PurchaseKind.Hire,0,PurchaseAmount.One).count>0)
                {hireRequested=TryInvoke("Hire0");}
                if(!supplyRequested && state.paidHires[0]>0 && state.levels[4]==0 && game.Session.Economy.Quote(state,PurchaseKind.Upgrade,4,PurchaseAmount.One).count>0)
                {if(GameObject.Find("Upgrade4")==null)TryInvoke("EquipmentTab");supplyRequested=TryInvoke("Upgrade4");}
            }
            if(!growthCaptured && state.paidHires[0]>=1 && state.levels[4]>=1)
            {growthCaptured=true;StartCoroutine(CaptureAfterUiRefresh("growth.png"));}
            double duration=ContinueRequested?20:75;
            if(!capturedEnd && game.WallSeconds>=duration-1){capturedEnd=true;StartCoroutine(CaptureAfterUiRefresh("before-exit.png"));}
            if(!pauseRequested && game.WallSeconds>=duration)
            {
                if(state.paidHires[0]<1 || state.levels[4]<1)Debug.LogError("QA_FAILURE: M2の購入状態に達していません。");
                Debug.Log("QA_FINAL_STATE coins="+state.coins+" paidRB="+state.paidHires[0]+" supply="+state.levels[4]+" td="+state.lifetimeTD);
                pauseRequested=true;quitAt=game.WallSeconds+.3;Invoke("Pause");
            }
            if(pauseRequested && !quitRequested && game.WallSeconds>=quitAt && game.Clock.Paused)
            {quitRequested=true;Invoke("QuitGame");}
        }
        static void Invoke(string name)
        {
            if(!TryInvoke(name))Debug.LogError("QA_FAILURE: 操作できません "+name);
        }
        static bool TryInvoke(string name)
        {
            var obj=GameObject.Find(name);var button=obj==null?null:obj.GetComponent<UnityEngine.UI.Button>();
            if(button==null || !button.IsInteractable())return false;
            Debug.Log("QA_INPUT source=automatic-ui-event action="+name);button.onClick.Invoke();return true;
        }
        IEnumerator CaptureAfterUiRefresh(string name)
        {
            yield return new WaitForSecondsRealtime(.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,name));Debug.Log("QA_SCREENSHOT path="+Path.Combine(directory,name));
        }
    }
}
#endif
