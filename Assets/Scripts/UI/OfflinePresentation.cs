using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using LazyKickers.Save;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        GameObject offlinePanel;
        TextMeshProUGUI offlineText, offlineAmount;
        UnityEngine.UI.Button offlineClose,offlineRetry;
        bool offlineWasVisible, leftForClubAd;
        bool lastOfflineReady;
        string lastOfflineError;
        bool OfflineModalOpen=>Session?.OfflineActive??false;
        bool PrepareExternalAction()=>!DetectInterruption(Math.Max(0,WallSeconds-lastUpdateWall),UtcNowProvider());
        void OnApplicationPause(bool paused)
        {
            if(!Application.isMobilePlatform)return;
            HandleMobilePause(paused,paused && ClubStoreOpen && ClubStore.Shared.AdBusy);
        }
        void HandleMobilePause(bool paused,bool clubAdInProgress)
        {
            if(Session==null || paused==Session.IsInBackground)return;
            if(paused)
            {
                bool shopDeparture=clubAdInProgress && ClubStoreOpen && Session.Paused && !Session.OfflineActive && !Session.Frozen;
                Session.SuspendForBackground();
                leftForClubAd=shopDeparture && Session.SaveError==null;
                Clock.SetPaused(true);
            }
            else
            {
                lastProcessedUtc=UtcNowProvider();
                Session.ResumeFromBackground();
                var result=Session.OfflineResult;
                if(leftForClubAd && ClubStoreOpen && Session.OfflineResultReady && !Session.Frozen &&
                    Session.SaveError==null && result.paused && result.coins==0 && !result.clockReversed && !Session.OfflineSamplesInvalidated)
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
            offlineText=ui.Label(panel,"",34,new Vector2(.08f,.34f),new Vector2(.92f,.92f));
            offlineClose=ui.Button(panel,"CloseOffline","閉じる",new Vector2(.10f,.13f),new Vector2(.45f,.27f),CloseOffline);
            offlineRetry=ui.Button(panel,"RetryOffline","保存を再試行",new Vector2(.55f,.13f),new Vector2(.90f,.27f),RetryOffline);
            if (ui.TouchLayout)
            {
                ui.Label(panel,"不在報酬",42,new Vector2(.07f,.82f),new Vector2(.93f,.94f)).fontStyle=FontStyles.Bold;
                var receipt=ui.Panel("OfflineReward",panel,Color.white,new Vector2(.075f,.56f),new Vector2(.925f,.80f));
                PhoneArt.Apply(receipt.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
                var coin=ui.Panel("RewardCoin",receipt,Color.white,new Vector2(.055f,.18f),new Vector2(.22f,.82f));
                PhoneArt.Apply(coin.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.Coin);
                offlineAmount=ui.Label(receipt,"",48,new Vector2(.24f,.05f),new Vector2(.95f,.95f));
                offlineAmount.color=new Color32(255,214,127,255);
                offlineAmount.fontStyle=FontStyles.Bold;
                UiFactory.Place(offlineText.transform,.075f,.29f,.925f,.55f);
                offlineClose.GetComponentInChildren<TextMeshProUGUI>().text="試合に戻る";
            }
            if (!ui.TouchLayout)
                ui.Button(panel,"OpenOfflineSaveFolder","保存場所を開く",new Vector2(.30f,.015f),new Vector2(.70f,.10f),()=>ProfileHost.Instance?.OpenSaveFolder());
            offlinePanel=panel.gameObject;offlinePanel.SetActive(Session.OfflineActive);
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
            if(Session.OfflinePending || Session.OfflineClosing)Session.RetryOfflineSettlement();else Session.SaveSnapshot("paused");
            Clock.SetPaused(Session.Paused);OnSaveAttemptFinished();Refresh();
        }
        void CloseOffline()
        {
            PrepareExternalAction();
            if(Session.CloseOfflineResult()!=WriteStatus.Saved){RefreshOfflinePanel();return;}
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
            if(!offlineWasVisible || lastOfflineReady!=Session.OfflineResultReady || lastOfflineError!=Session.SaveError)
            {
                string reason=q.clockReversed?"時計が戻ったため今回は0コイン。収益を再計測します。":q.paused?"停止状態のため不在報酬は0コインです。":q.rate==0?"変更後の収益を計測中です。今回は0コイン。":"最大8時間、基準収益の50%を加算します。";
                double elapsed=Math.Max(0,(q.endUtc-q.originUtc).TotalSeconds);
                string cap=q.paused||q.clockReversed?"停止・時計逆行のため上限判定対象外":elapsed>Simulation.Config.rules.offlineCap?"8時間の上限を適用":"8時間の上限内（上限適用なし）";
                offlineText.text=Session.AwaitingBackgroundCheckpoint
                    ?"中断直前の保存を確認できません。\n「保存を再試行」で確認後、不在報酬を精算します。"
                    :(Session.OfflineResultReady?"不在精算を保存しました":"不在精算の保存を待っています")+$"\n経過 {elapsed:F1}秒 / 対象 {q.eligibleSeconds:F1}秒\n{cap} / 効率50%\n基準 {q.rate:F3}コイン/秒 / 今回 {q.coins:N0}コイン\n{reason}\n"+(Session.OfflineResultReady?"加算済みです。閉じる操作では入金しません。":Session.SaveError??"進行と購入を停止しています。");
                if (offlineAmount != null)
                {
                    offlineAmount.text=Session.OfflineResultReady ? $"＋{q.coins:N0} コイン" : "保存を確認中";
                    if (Session.OfflineResultReady)
                    {
                        var time=TimeSpan.FromSeconds((double)q.eligibleSeconds);
                        string duration=time.TotalHours>=1 ? $"{(int)time.TotalHours}時間{time.Minutes}分" : time.TotalMinutes>=1 ? $"{(int)time.TotalMinutes}分{time.Seconds}秒" : $"{time.Seconds}秒";
                        offlineText.text=$"対象時間　{duration}\n基準収益　{q.rate:F2} コイン/秒\n{reason}\n報酬を保存しました。";
                    }
                }
                lastOfflineReady=Session.OfflineResultReady;lastOfflineError=Session.SaveError;
            }
            offlineClose.interactable=Session.OfflineResultReady && !Session.Frozen;
            offlineRetry.interactable=Session.OfflinePending || Session.SaveError!=null || Session.Frozen;
            if (offlineAmount != null)
            {
                offlineRetry.gameObject.SetActive(offlineRetry.interactable);
                UiFactory.Place(offlineClose.transform,.10f,.11f,offlineRetry.interactable ? .46f : .90f,.25f);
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
