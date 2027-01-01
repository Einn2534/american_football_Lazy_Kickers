#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.Collections;
using System.IO;
using System.Globalization;
using LazyKickers.Economy;
using LazyKickers.Core;
using LazyKickers.Save;
using UnityEngine;

namespace LazyKickers.UI
{
    // 検証専用。通常UIイベントと通常実時間を使用し、時計・通貨・進行値を書き換えない。
    [DefaultExecutionOrder(-10000)]
    public sealed class QaStartup : MonoBehaviour
    {
        static readonly string[] Arguments=Environment.GetCommandLineArgs();
        static bool Flag(string name)=>Array.IndexOf(Arguments,name)>=0;
        public static bool ContinueRequested=>Flag("-qaContinue");
        public static bool Enabled=>Flag("-qaStart") || ContinueRequested;
        static bool ModeM2=>Flag("-qaM2");
        static bool ModeM3=>Flag("-qaM3");
        static bool ModeM4=>Flag("-qaM4");
        static bool ModeM5=>Flag("-qaM5");
        static bool ModeM6=>Flag("-qaM6");
        static bool ModeM7=>Flag("-qaM7");
        static bool HourMode=>Flag("-qaHour");
        public static void ApplyFixture(LazyKickers.Core.GameConfig config)
        {
            if(!Flag("-qaShortLeagues"))return;
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-qaProfile");
            if(!ModeM5 || !Enabled || index<0 || index+1>=args.Length || !System.Text.RegularExpressions.Regex.IsMatch(args[index+1],"^M5-[0-9]{14}$"))throw new ArgumentException("短縮境界検証には専用M5プロフィールが必要です。");
            foreach(var league in config.leagues){league.requiredTD=league.requiredCoins=1;league.defenseCounts=new int[3];}
            config.verificationLabel="短縮境界検証（目標1TD/1コイン・守備0）";
            config.Validate();Debug.Log("QA_CONFIG_BOUNDARY requiredTD=1 requiredCoins=1 defenses=0 productionMasterUnchanged=true");
        }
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
        bool finalSeasonDone;
        bool preparingM5Ui;
        bool retainedSeasonStarted;
        readonly bool[] multiplierCaptured=new bool[4];
        string modalKey;
        double modalReadyAt;
        long lastOfflineSequence=-1;
        bool failureCaptured,didWakeProbe;
        bool sleepProbeAnnounced,sleepPauseReady;
        double offlineReadyAt,activePlayStarted=-1;
        bool hourReached,hourUnexpected;
        [Serializable] sealed class HourEvidence
        {
            public string build,input;
            public double wallSeconds,simulationSeconds,onlineSeconds;
            public long touchdowns,coins,offlineIncome,claimSequence;
            public int inventory,activeAttacks;
        }
        [Serializable] sealed class QuoteEvidence
        {
            public string originUtc,endUtc,eligibleSeconds,rate;
            public long coins,beforeCoins,claimSequence;
            public long baseCoinsNumerator;
            public int baseRateDenominatorTicks;
            public bool paused,clockReversed;
        }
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
            if(Flag("-qaMilestoneContinue")||Flag("-qaM5Retained"))File.WriteAllText(Path.Combine(directory,"runtime-config.json"),JsonUtility.ToJson(game.Simulation.Config,true));
            Debug.Log("QA_INITIAL_STATE mode="+(ContinueRequested?"continue":"new")+" coins="+game.Session.State.coins+" paidRB="+game.Session.State.paidHires[0]+" supply="+game.Session.State.levels[4]+" td="+initialTD+" runtimeStock="+game.Simulation.Supply.Inventory);
            if(ContinueRequested)StartCoroutine(CaptureAfterUiRefresh("resumed-initial.png"));
            if(ModeM5){game.Session.PrestigeChanged+=SnapshotPrestige;game.Session.ResultConfirmed+=SnapshotResult;if(Flag("-qaM5Ui150")){preparingM5Ui=true;StartCoroutine(PrepareM5Ui());}}
            if(ModeM6)game.Session.OfflineSettled+=OnM6Settlement;
            if(ModeM7)ProfileHost.Instance.gameObject.AddComponent<QaMenuSweep>().Initialize(game);
            if(QaPurchasePolicy.Requested!=null)game.gameObject.AddComponent<QaPurchasePolicy>().Initialize(game);
            if(QaPerformance.Requested)game.gameObject.AddComponent<QaPerformance>().Initialize(game);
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
            if(HourMode){UpdateHour();return;}
            if(Flag("-qaMilestoneContinue")){UpdateMilestoneContinue();return;}
            if(QaPurchasePolicy.Requested!=null)return;
            if(QaPerformance.Requested)return;
            if(ModeM7)return;
            if(ModeM2){UpdateM2();return;}
            if(ModeM3){UpdateM3();return;}
            if(ModeM4){UpdateM4();return;}
            if(ModeM5){UpdateM5();return;}
            if(ModeM6){UpdateM6();return;}
            if(!capturedEnd && game.WallSeconds>=600){capturedEnd=true;StartCoroutine(CaptureAfterUiRefresh("ten-minutes.png"));}
            if(game.WallSeconds>=605)Application.Quit();
        }
        void UpdateHour()
        {
            if(game.Session.OfflineActive && !hourUnexpected){hourUnexpected=true;Debug.LogError("QA_FAILURE: 通常値1時間放置中に中断精算が発生しました。");}
            if(!capturedEnd && game.Simulation.Seconds>=600){capturedEnd=true;StartCoroutine(CaptureAfterUiRefresh("ten-minutes.png"));}
            if(!hourReached && game.Simulation.Seconds>=3600)
            {
                hourReached=true;quitAt=game.WallSeconds+.7;
                var s=game.Session.State;
                var record=new HourEvidence {build=game.Simulation.Config.buildNumber,input="automatic new-game UI event; no purchases; actual elapsed time",wallSeconds=game.WallSeconds,
                    simulationSeconds=game.Simulation.Seconds,onlineSeconds=s.onlineSeconds,touchdowns=s.lifetimeTD,coins=s.coins,offlineIncome=s.lifetimeOfflineIncome,
                    claimSequence=s.offline.claimSequence,inventory=game.Simulation.Supply.Inventory,activeAttacks=game.Simulation.ActiveAttackCount};
                File.WriteAllText(Path.Combine(directory,"hour-reached.json"),JsonUtility.ToJson(record,true));
                Debug.Log("QA_HOUR_REACHED wall="+game.WallSeconds.ToString("F3",CultureInfo.InvariantCulture)+" sim="+game.Simulation.Seconds.ToString("F3",CultureInfo.InvariantCulture)+" td="+s.lifetimeTD+" coins="+s.coins);
                StartCoroutine(CaptureAfterUiRefresh("one-hour.png"));
            }
            if(hourReached && !pauseRequested && game.WallSeconds>=quitAt){pauseRequested=true;quitAt=game.WallSeconds+.3;Invoke("Pause");}
            if(pauseRequested && !quitRequested && game.WallSeconds>=quitAt && game.Clock.Paused){quitRequested=true;Invoke("QuitGame");}
        }
        void SaveQuote(long sequence)
        {
            var q=game.Session.OfflineResult;
            var data=new QuoteEvidence {originUtc=q.originUtc.ToString("O"),endUtc=q.endUtc.ToString("O"),eligibleSeconds=q.eligibleSeconds.ToString(CultureInfo.InvariantCulture),
                rate=q.rate.ToString(CultureInfo.InvariantCulture),coins=q.coins,beforeCoins=game.Session.State.coins-(game.Session.OfflineResultReady?q.coins:0),
                claimSequence=sequence,paused=q.paused,clockReversed=q.clockReversed,baseCoinsNumerator=q.baseCoinsNumerator,baseRateDenominatorTicks=q.baseRateDenominatorTicks};
            File.WriteAllText(Path.Combine(directory,"offline-quote-"+sequence+".json"),JsonUtility.ToJson(data,true));
            Debug.Log("QA_M6_QUOTE seq="+sequence+" coins="+q.coins+" seconds="+q.eligibleSeconds+" committed="+game.Session.OfflineResultReady);
        }
        void OnM6Settlement(LazyKickers.Core.OfflineQuote quote)=>CaptureM6Claim();
        void CaptureM6Claim()
        {
            long sequence=game.Session.State.offline.claimSequence;if(sequence==lastOfflineSequence)return;
            if(Flag("-qaM6ExpectFailure") && !failureCaptured)Debug.LogError("QA_FAILURE: 書込不可fixtureが失敗しませんでした。");
            lastOfflineSequence=sequence;SaveQuote(sequence);CopyCheckpoint("offline-claim-"+sequence);
            offlineReadyAt=game.WallSeconds+1;activePlayStarted=-1;
        }
        void UpdateM6()
        {
            if(pauseRequested)
            {if(!quitRequested && game.WallSeconds>=quitAt && game.Clock.Paused){quitRequested=true;Invoke("QuitGame");}return;}
            if(game.Session.OfflinePending)
            {
                if(!failureCaptured)
                {
                    failureCaptured=true;offlineReadyAt=game.WallSeconds+3;CopyCheckpoint("before-offline-retry");SaveQuote(game.Session.State.offline.claimSequence+1);
                    Debug.Log("QA_M6_WRITE_FAILURE_VISIBLE coins="+game.Session.State.coins);
                }
                if(game.WallSeconds>=offlineReadyAt)
                {
                    if(Flag("-qaM6ExpectFailure"))
                    {
                        string profile=ProfileHost.Instance.Store.DirectoryPath;
                        if(Path.GetFullPath(profile)!=Path.GetFullPath(ProfileDirectory))throw new InvalidOperationException("Unexpected fixture path");
                        string temp=Path.Combine(profile,"save.tmp");if(File.Exists(temp))File.SetAttributes(temp,FileAttributes.Normal);
                    }
                    TryInvoke("RetryOffline");
                }
                return;
            }
            if(game.Session.OfflineResultReady)
            {
                CaptureM6Claim();
                if(game.WallSeconds>=offlineReadyAt)TryInvoke("CloseOffline");
                return;
            }
            if(Flag("-qaM6HoldPaused"))
            {
                if(!sleepPauseReady&&game.Session.State.onlineSeconds>=61)
                {Invoke("Pause");sleepPauseReady=true;WriteSleepReady("paused");}
                if(sleepPauseReady&&lastOfflineSequence>=1){pauseRequested=true;quitAt=game.WallSeconds+.3;}
                return;
            }
            if(Flag("-qaM6SleepProbe")&&lastOfflineSequence<1)
            {
                if(!sleepProbeAnnounced&&game.Session.State.onlineSeconds>=61)
                {sleepProbeAnnounced=true;WriteSleepReady("minimized-running");}
                return;
            }
            if(game.Clock.Paused){TryInvoke("Resume");return;}
            if(activePlayStarted<0)activePlayStarted=game.WallSeconds;
            if(Flag("-qaM6WakeQuit") && !didWakeProbe && game.WallSeconds-activePlayStarted>=5)
            {
                didWakeProbe=true;Debug.Log("QA_M6_REAL_MAIN_THREAD_SUSPEND seconds=12");System.Threading.Thread.Sleep(12000);
                Debug.Log("QA_INPUT source=native-quit-request action=quit-before-update-after-real-suspension");Application.Quit();return;
            }
            if(game.WallSeconds-activePlayStarted>=15)
            {pauseRequested=true;quitAt=game.WallSeconds+.3;StartCoroutine(CaptureAfterUiRefresh("m6-before-exit.png"));Invoke("Pause");}
        }
        void WriteSleepReady(string mode)
        {
            CopyCheckpoint("pre-sleep-"+mode);
            File.WriteAllText(Path.Combine(directory,"sleep-protocol-ready.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{
                build=game.Simulation.Config.buildNumber,mode,readyUtc=DateTime.UtcNow.ToString("O"),savedUtc=game.Session.LastSuccessUtc,
                lastProcessedUtc=game.LastProcessedUtc.ToString("O"),paused=game.Clock.Paused,state=SaveCodec.Clone(game.Session.State),
                expectedSuspendUtc=StateValidation.ParseUtc(game.Session.LastSuccessUtc).AddSeconds(29).ToString("O")},Newtonsoft.Json.Formatting.Indented));
            File.WriteAllText(Path.Combine(directory,"runtime-config.json"),JsonUtility.ToJson(game.Simulation.Config,true));
            Debug.Log("QA_SLEEP_PROTOCOL_READY mode="+mode+" savedUtc="+game.Session.LastSuccessUtc);
        }
        void SnapshotPrestige(int count)=>CopyCheckpoint("prestige-"+count);
        void SnapshotResult()=>CopyCheckpoint("result-"+game.Session.State.prestigeCount);
        void CopyCheckpoint(string name)
        {
            string profile=ProfileHost.Instance.Store.DirectoryPath;
            File.Copy(Path.Combine(profile,"save.json"),Path.Combine(directory,name+"-save.json"));
            if(File.Exists(Path.Combine(profile,"save.bak")))File.Copy(Path.Combine(profile,"save.bak"),Path.Combine(directory,name+"-save.bak"));
            Debug.Log("QA_CHECKPOINT_COPY kind="+name+" season="+game.Session.State.seasonId+" coins="+game.Session.State.coins);
            StartCoroutine(CaptureAfterUiRefresh(name+".png"));
        }
        void UpdateM5()
        {
            if(preparingM5Ui)return;
            if(Flag("-qaM5Retained")&&game.Session.OfflineActive)
            {if(game.Session.OfflineResultReady){CaptureM6Claim();TryInvoke("CloseOffline");}return;}
            if(finalSeasonDone)
            {
                if(!pauseRequested && game.WallSeconds>=quitAt){pauseRequested=true;quitAt=game.WallSeconds+.3;Invoke("Pause");}
                if(pauseRequested && !quitRequested && game.WallSeconds>=quitAt && game.Clock.Paused){quitRequested=true;Invoke("QuitGame");}
                return;
            }
            if(game.Session.Frozen)return;
            var state=game.Session.State;
            if(Flag("-qaM5Retained")&&!retainedSeasonStarted)
            {
                retainedSeasonStarted=true;
                bool ready=ContinueRequested&&state.prestigeCount==0&&state.champion&&state.seasonResultSeen&&state.lifetimeTD>=100000;
                for(int i=0;i<13;i++)ready&=state.achievements[i];
                if(!ready){Debug.LogError("QA_FAILURE: retained-season run requires an earned champion with all first thirteen achievements");Application.Quit();return;}
                CopyCheckpoint("retained-before-update");TryInvoke("Pause");TryInvoke("MenuPrestige");return;
            }
            if(Flag("-qaM5Ui150")&&state.prestigeCount>0&&!multiplierCaptured[state.prestigeCount])
            {
                foreach(var label in GameObject.Find("UI").GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                    if(label.text.Contains("優勝特典 "+state.prestigeCount+"/3") && label.text.Contains("倍"))
                    {multiplierCaptured[state.prestigeCount]=true;Debug.Log("QA_M5_MULTIPLIER_VISIBLE p="+state.prestigeCount);StartCoroutine(CaptureAfterUiRefresh("multiplier-"+state.prestigeCount+".png"));break;}
            }
            if(GameObject.Find("PrestigePanel")!=null)
            {
                if(TryInvoke("ReviewPrestige")||TryInvoke("ReviewRules"))return;
                if(ModalReady(state.seasonId+":confirm","confirm-"+state.prestigeCount+".png"))TryInvoke("ConfirmPrestige");
                return;
            }
            if(GameObject.Find("ResultPanel")!=null)
            {
                if(!ModalReady(state.seasonId+":ending","ending-"+state.prestigeCount+".png"))return;
                if(state.prestigeCount<3)TryInvoke("EndingNextSeason");
                else
                {
                    var next=GameObject.Find("EndingNextSeason").GetComponent<UnityEngine.UI.Button>();
                    if(!next.IsInteractable() || !game.Session.CanPrestige(state.seasonId) || game.Session.PreviewPrestige().PrestigeCount!=3)
                        Debug.LogError("QA_FAILURE: 優勝特典上限で転生できません。");
                    else Debug.Log("QA_M5_RESTART_AVAILABLE bonusCapped=true p=3");
                    if(Flag("-qaM5Retained"))
                    {
                        bool all=true;foreach(bool achieved in state.achievements)all&=achieved;
                        if(!all)Debug.LogError("QA_FAILURE: retained-season run lost an achievement");
                        else Debug.Log("QA_M5_RETAINED_ALL15 confirmed=true lifetimeTD="+state.lifetimeTD);
                    }
                    if(TryInvoke("EndingContinue")){finalSeasonDone=true;quitAt=game.WallSeconds+.3;}
                }
                return;
            }
            if(state.highestLeague>state.currentLeague && !game.Clock.Paused)
            {TryInvoke("LeagueTab");TryInvoke("MoveLeague"+(state.currentLeague+1));}
            if(game.WallSeconds>=480){Debug.LogError("QA_FAILURE: M5の4シーズン通しが完了しません。");finalSeasonDone=true;quitAt=game.WallSeconds;}
        }
        void UpdateMilestoneContinue()
        {
            if(game.Session.OfflineActive){if(game.Session.OfflineResultReady){CaptureM6Claim();TryInvoke("CloseOffline");}return;}
            if(game.Session.Frozen||game.Session.SaveError!=null)return;
            if(pauseRequested){if(!quitRequested&&game.WallSeconds>=quitAt){quitRequested=true;Invoke("QuitGame");}return;}
            if(GameObject.Find("ResultPanel")!=null){TryInvoke("EndingContinue");return;}
            if(game.Clock.Paused){TryInvoke("Resume");return;}
            if(game.Session.State.lifetimeTD>=100000)
            {
                var s=game.Session.State;bool all=true;for(int i=0;i<13;i++)all&=s.achievements[i];
                if(!all)Debug.LogError("QA_FAILURE: earned 100000 TD did not retain/unlock all first thirteen achievements");
                Debug.Log("QA_MILESTONE_FIRST13_COMPLETE td="+s.lifetimeTD+" coins="+s.coins+" offline="+s.lifetimeOfflineIncome);
                Invoke("Pause");CopyCheckpoint("all-first13-achievements");pauseRequested=true;quitAt=game.WallSeconds+1;return;
            }
            if(game.WallSeconds>=1200){Debug.LogError("QA_FAILURE: milestone continuation did not reach 100000 TD");Invoke("Pause");pauseRequested=true;quitAt=game.WallSeconds+1;}
        }
        IEnumerator PrepareM5Ui()
        {
            foreach(var name in new[]{"Pause","OpenSettings","CycleResolution","CycleResolution","CycleUiScale","CycleUiScale","CloseSettings","Resume"})
            {Invoke(name);yield return new WaitForSecondsRealtime(.25f);}
            if(Screen.width!=1280||Screen.height!=720||game.Session.State.settings.uiScale!=150)Debug.LogError("QA_FAILURE: M5 UI150 setup geometry mismatch");
            preparingM5Ui=false;
        }
        bool ModalReady(string key,string capture)
        {
            if(modalKey!=key)
            {
                bool ending=key.EndsWith(":ending",StringComparison.Ordinal);
                modalKey=key;modalReadyAt=game.WallSeconds+(ending?1.75:1);StartCoroutine(CaptureAfterUiRefresh(capture,ending?1.35f:.3f));
            }
            return game.WallSeconds>=modalReadyAt;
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
        IEnumerator CaptureAfterUiRefresh(string name,float delay=.3f)
        {
            yield return new WaitForSecondsRealtime(delay);
            if((ModeM5&&Flag("-qaM5Ui150")&&!preparingM5Ui)||Flag("-qaUi150Title"))
            {
                Canvas.ForceUpdateCanvases();var canvas=GameObject.Find("UI").GetComponent<Canvas>();
                var text=new System.Collections.Generic.List<object>();
                foreach(var label in canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                {
                    if(string.IsNullOrWhiteSpace(label.text))continue;label.ForceMeshUpdate();
                    float pixels=label.fontSize*canvas.scaleFactor;
                    text.Add(new{label.name,label.text,pixels,overflow=label.isTextOverflowing});
                    if(pixels<17.8f||label.isTextOverflowing)Debug.LogError("QA_FAILURE: M5 text visibility "+label.text);
                }
                var selected=UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
                if(name.StartsWith("confirm-")&&(selected==null||selected.name!="CancelPrestige"))Debug.LogError("QA_FAILURE: Prestige initial focus must be Back");
                if(Screen.width!=1280||Screen.height!=720||game.Session.State.settings.uiScale!=150)Debug.LogError("QA_FAILURE: M5 capture geometry "+name);
                File.WriteAllText(Path.Combine(directory,Path.GetFileNameWithoutExtension(name)+"-ui.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{build=game.Simulation.Config.buildNumber,width=Screen.width,height=Screen.height,uiScale=game.Session.State.settings.uiScale,selected=selected?.name,text},Newtonsoft.Json.Formatting.Indented));
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,name));Debug.Log("QA_SCREENSHOT path="+Path.Combine(directory,name));
        }
        void OnDestroy(){if(game!=null && ModeM5){game.Session.PrestigeChanged-=SnapshotPrestige;game.Session.ResultConfirmed-=SnapshotResult;}if(game!=null && ModeM6)game.Session.OfflineSettled-=OnM6Settlement;}
    }
}
#endif
