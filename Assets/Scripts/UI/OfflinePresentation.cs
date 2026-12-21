using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using LazyKickers.Core;
using LazyKickers.Save;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        GameObject offlinePanel;
        TextMeshProUGUI offlineText, offlineAmount, offlineDoubleCaption;
        UnityEngine.UI.Button offlineClose,offlineRetry,offlineDouble;
        bool offlineWasVisible, leftForClubAd;
        bool lastOfflineReady, lastAwaitingCheckpoint, lastOfflineDoubled;
        string lastOfflineError;
        bool OfflineModalOpen=>Session?.OfflineActive??false;
        bool PrepareExternalAction()=>!DetectInterruption(Math.Max(0,WallSeconds-lastUpdateWall),UtcNowProvider());
        void OnApplicationPause(bool paused)
        {
            if(!Application.isMobilePlatform)return;
            HandleMobilePause(paused,paused && ClubStore.Shared.AdBusy);
        }
        void HandleMobilePause(bool paused,bool clubAdInProgress)
        {
            if(Session==null || paused==Session.IsInBackground)return;
            if(paused)
            {
                bool adDeparture=(clubAdInProgress || ClubStore.Shared.AdBusy) && !Session.OfflineActive && !Session.Frozen;
                Session.SuspendForBackground();
                leftForClubAd=adDeparture && Session.SaveError==null;
                Clock.SetPaused(true);
            }
            else
            {
                lastProcessedUtc=UtcNowProvider();
                Session.ResumeFromBackground();
                var result=Session.OfflineResult;
                if(leftForClubAd && Session.OfflineResultReady && !Session.Frozen &&
                    Session.SaveError==null && result.coins==0 && !result.clockReversed && !Session.OfflineSamplesInvalidated)
                {
                    // Complete the normal persisted close. A failed write leaves its retry screen intact.
                    Session.CloseOfflineResult();
                }
                leftForClubAd=false;
                Clock.SetPaused(Session.Paused);
                lastUpdateWall=WallSeconds;
                if(clubStorePanel!=null)ClubStore.Shared.Refresh();
            }
        }
        void BuildOfflinePanel(Transform parent)
        {
            var panel=ui.Panel("OfflinePanel",parent,new Color(.025f,.06f,.10f,1),Vector2.zero,Vector2.one);
            panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            offlineText=ui.Label(panel,"",34,new Vector2(.08f,.38f),new Vector2(.92f,.92f));
            offlineDouble=ui.Button(panel,"DoubleOfflineReward","",new Vector2(.10f,.28f),new Vector2(.90f,.37f),DoubleOffline);
            offlineDoubleCaption=offlineDouble.GetComponentInChildren<TextMeshProUGUI>();
            offlineClose=ui.Button(panel,"CloseOffline","閉じる",new Vector2(.10f,.13f),new Vector2(.45f,.25f),CloseOffline);
            offlineRetry=ui.Button(panel,"RetryOffline","保存を再試行",new Vector2(.55f,.13f),new Vector2(.90f,.25f),RetryOffline);
            if (ui.TouchLayout)
            {
                ui.Label(panel,"不在報酬",42,new Vector2(.07f,.84f),new Vector2(.93f,.95f)).fontStyle=FontStyles.Bold;
                var receipt=ui.Panel("OfflineReward",panel,Color.white,new Vector2(.075f,.61f),new Vector2(.925f,.82f));
                PhoneArt.Apply(receipt.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
                var coin=ui.Panel("RewardCoin",receipt,Color.white,new Vector2(.055f,.18f),new Vector2(.22f,.82f));
                PhoneArt.Apply(coin.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.Coin);
                offlineAmount=ui.Label(receipt,"",48,new Vector2(.24f,.05f),new Vector2(.95f,.95f));
                offlineAmount.color=new Color32(255,214,127,255);
                offlineAmount.fontStyle=FontStyles.Bold;
                UiFactory.Place(offlineText.transform,.075f,.39f,.925f,.59f);
                UiFactory.Place(offlineDouble.transform,.10f,.25f,.90f,.37f);
                UiFactory.Place(offlineClose.transform,.10f,.10f,.46f,.22f);
                UiFactory.Place(offlineRetry.transform,.54f,.10f,.90f,.22f);
                offlineClose.GetComponentInChildren<TextMeshProUGUI>().text="試合に戻る";
            }
            if (!ui.TouchLayout)
                ui.Button(panel,"OpenOfflineSaveFolder","保存場所を開く",new Vector2(.30f,.015f),new Vector2(.70f,.10f),()=>ProfileHost.Instance?.OpenSaveFolder());
            offlineDouble.gameObject.SetActive(false);
            offlinePanel=panel.gameObject;offlinePanel.SetActive(Session.OfflineActive);
        }
        void DoubleOffline()
        {
            if(!Session.OfflineResultReady || Session.Frozen)return;
            var q=Session.OfflineResult;
            long seq=Session.State.offline.claimSequence;
            if(q.coins<=0 || Session.State.lastOfflineDoubledSequence>=seq)return;
            ClubStore.Shared.WatchOfflineDouble(Session,seq,q.coins);
            RefreshOfflinePanel();
        }
        bool DetectInterruption(double elapsed,DateTime endUtc)
        {
            if(Session.OfflineActive)
            {
                if(endUtc<lastProcessedUtc)Session.InvalidateOfflineIncomeSamples();
                return false;
            }
            if(Session.Frozen)return false;
            if(elapsed<Simulation.Config.rules.suspendThreshold && endUtc>=lastProcessedUtc)return false;
            bool wasPaused=Session.Paused || Clock.Paused;
            if(Session.BeginOfflineSettlement(lastProcessedUtc,endUtc,wasPaused,true))
            {
                // The quoted interval is handled, including an already-detected rollback.
                // Preserve any additional rollback that happens during the following I/O.
                lastProcessedUtc=endUtc;
                Clock.SetPaused(true);Session.RetryOfflineSettlement();
                UnityEngine.Debug.Log("INTERRUPTION_SETTLEMENT seconds="+Session.OfflineResult.eligibleSeconds+" paused="+wasPaused+" coins="+Session.OfflineResult.coins);
            }
            OnSaveAttemptFinished();return true;
        }
        void RetryOffline()
        {
            if(Session.OfflinePending)Session.RetryOfflineSettlement();
            else if(Session.OfflineResultReady || Session.OfflineClosing)
            {
                if(Session.CloseOfflineResult()==WriteStatus.Saved)
                {
                    offlinePanel.SetActive(false);offlineWasVisible=false;
                    pausePanel.SetActive(Session.Paused && !ProgressionModalOpen && !UtilityOpen);
                }
            }
            else Session.SaveSnapshot("paused");
            Clock.SetPaused(Session.Paused);OnSaveAttemptFinished();Refresh();
        }
        void CloseOffline()
        {
            PrepareExternalAction();
            if(Session.CloseOfflineResult()!=WriteStatus.Saved){RefreshOfflinePanel();return;}
            ClubStore.Shared.CancelOfflinePreparation();
            offlinePanel.SetActive(false);offlineWasVisible=false;Clock.SetPaused(Session.Paused);
            OnSaveAttemptFinished();Refresh();
            pausePanel.SetActive(Session.Paused && !ProgressionModalOpen && !UtilityOpen);
            var selection=resultPanel.activeSelf?resultContinue.gameObject:prestigePanel.activeSelf?prestigeBack.gameObject:ClubStoreOpen?clubBack.gameObject:Session.Paused?resume.gameObject:GameObject.Find("Pause");
            EventSystem.current.SetSelectedGameObject(selection);
        }
        void RefreshOfflinePanel()
        {
            if(offlinePanel==null)return;
            bool visible=Session.OfflineActive;offlinePanel.SetActive(visible);
            if(!visible){offlineWasVisible=false;return;}
            foreach(var control in controls)control.button.interactable=false;
            resultContinue.interactable=resultNext.interactable=prestigeConfirm.interactable=prestigeBack.interactable=false;
            resultRetry.interactable=prestigeRetry.interactable=false;
            var q=Session.OfflineResult;
            var store=ClubStore.Shared;
            long seq=Session.State.offline.claimSequence;
            bool alreadyDoubled=Session.State.lastOfflineDoubledSequence>=seq && q.coins>0;
            bool eligibleDouble=Session.OfflineResultReady && !Session.Frozen && Session.State.lastOfflineDoubledSequence<seq && q.coins>0;
            if(!offlineWasVisible || lastOfflineReady!=Session.OfflineResultReady || lastOfflineError!=Session.SaveError || lastAwaitingCheckpoint!=Session.AwaitingBackgroundCheckpoint || lastOfflineDoubled!=alreadyDoubled)
            {
                int capHours=Math.Max(1,(int)Math.Round(Simulation.Config.rules.offlineCap/3600.0));
                int effPct=(int)Math.Round(Simulation.Config.rules.offlineEfficiency*100.0);
                string reason=q.clockReversed?"時計が戻ったため今回は0コイン。収益を再計測します。":q.paused?"停止状態のため不在報酬は0コインです。":q.rate==0?"変更後の収益を計測中です。今回は0コイン。":$"最大{capHours}時間、基準収益の{effPct}%を加算します。";
                double elapsed=Math.Max(0,(q.endUtc-q.originUtc).TotalSeconds);
                string cap=q.paused||q.clockReversed?"停止・時計逆行のため上限判定対象外":elapsed>Simulation.Config.rules.offlineCap?$"{capHours}時間の上限を適用":$"{capHours}時間の上限内（上限適用なし）";
                offlineText.text=Session.AwaitingBackgroundCheckpoint
                    ?"中断直前の保存を確認できません。\n「保存を再試行」で確認後、不在報酬を精算します。"
                    :(Session.OfflineResultReady?"不在精算を保存しました":"不在精算の保存を待っています")+$"\n経過 {elapsed:F1}秒 / 対象 {q.eligibleSeconds:F1}秒\n{cap} / 効率{effPct}%\n基準 {q.rate:F3}コイン/秒 / 今回 {q.coins:N0}コイン\n{reason}\n"+(Session.OfflineResultReady?"加算済みです。閉じる操作では入金しません。":Session.SaveError??"進行と購入を停止しています。");
                if (offlineAmount != null)
                {
                    long shownCoins=alreadyDoubled?Amount.Add(q.coins,q.coins,Simulation.Config.rules.moneyCap):q.coins;
                    offlineAmount.text=Session.OfflineResultReady ? $"＋{shownCoins:N0} コイン" : "保存を確認中";
                    if (Session.OfflineResultReady)
                    {
                        var time=TimeSpan.FromSeconds((double)q.eligibleSeconds);
                        string duration=time.TotalHours>=1 ? $"{(int)time.TotalHours}時間{time.Minutes}分" : time.TotalMinutes>=1 ? $"{(int)time.TotalMinutes}分{time.Seconds}秒" : $"{time.Seconds}秒";
                        offlineText.text=$"対象時間　{duration}\n基準収益　{q.rate:F2} コイン/秒\n{reason}\n"+(alreadyDoubled?"2倍ボーナスを保存しました。":"報酬を保存しました。");
                    }
                }
                lastOfflineReady=Session.OfflineResultReady;lastOfflineError=Session.SaveError;lastAwaitingCheckpoint=Session.AwaitingBackgroundCheckpoint;lastOfflineDoubled=alreadyDoubled;
            }
            if(offlineDouble!=null)
            {
                bool showDouble=Session.OfflineResultReady && q.coins>0;
                offlineDouble.gameObject.SetActive(showDouble);
                offlineDouble.interactable=eligibleDouble && (store.Available || store.OwnsAdFreeBoost) && !store.AdBusy;
                if(offlineDoubleCaption!=null)
                {
                    if(alreadyDoubled)offlineDoubleCaption.text=$"2倍ボーナス受取済み（＋{q.coins:N0}コイン）";
                    else if(store.AdBusy)offlineDoubleCaption.text=store.OwnsAdFreeBoost?"保存中...":"準備中...";
                    else if(store.OwnsAdFreeBoost)offlineDoubleCaption.text=$"＋{q.coins:N0}コインを受け取る";
                    else offlineDoubleCaption.text=$"動画で2倍（＋{q.coins:N0}コイン）";
                }
            }
            // The base reward is committed. A delayed ad callback must not trap the player here.
            offlineClose.interactable=Session.OfflineResultReady && !Session.Frozen;
            offlineRetry.interactable=Session.OfflinePending || Session.SaveError!=null || Session.Frozen;
            if (offlineAmount != null)
            {
                offlineRetry.gameObject.SetActive(offlineRetry.interactable);
                UiFactory.Place(offlineClose.transform,.10f,.10f,offlineRetry.interactable ? .46f : .90f,.22f);
            }
            pausePanel.SetActive(false);
            if(!offlineWasVisible)
            {
                offlineWasVisible=true;
                EventSystem.current.SetSelectedGameObject((offlineClose.IsInteractable()?offlineClose:offlineRetry).gameObject);
                UnityEngine.Debug.Log("OFFLINE_PANEL origin="+q.originUtc.ToString("O")+" end="+q.endUtc.ToString("O")+" coins="+q.coins+" committed="+Session.OfflineResultReady);
            }
            var selected=EventSystem.current.currentSelectedGameObject;
            var selectable=selected==null?null:selected.GetComponent<UnityEngine.UI.Selectable>();
            if(selected==null || !selected.transform.IsChildOf(offlinePanel.transform) || selectable==null || !selectable.IsInteractable())
                EventSystem.current.SetSelectedGameObject((offlineClose.IsInteractable()?offlineClose:offlineRetry).gameObject);
        }
    }
}
