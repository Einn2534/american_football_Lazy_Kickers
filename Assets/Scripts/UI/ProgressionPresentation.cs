using LazyKickers.Core;
using LazyKickers.Save;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        GameObject resultPanel,prestigePanel;
        TextMeshProUGUI resultText,prestigeText;
        UnityEngine.UI.Button resultContinue,resultNext,prestigeConfirm,prestigeBack,prestigeOpen,resultOpen;
        UnityEngine.UI.Button resultRetry,prestigeRetry;
        string prestigeSeason;
        bool prestigeFromResult,prestigeFromMenu,resumeAfterPrestige;
        GameObject prestigeChoices,prestigeReview;
        TextMeshProUGUI pointsText,nextPointText,championText,reviewNumbers;
        RectTransform pointsFill;
        UnityEngine.UI.Button reviewButton;
        readonly int[] allocation=new int[3];
        readonly TextMeshProUGUI[] benefitText=new TextMeshProUGUI[3];
        readonly UnityEngine.UI.Button[] minus=new UnityEngine.UI.Button[3],plus=new UnityEngine.UI.Button[3];
        CanvasGroup endingTeam;
        readonly UnityEngine.UI.Image[] endingPortraits=new UnityEngine.UI.Image[4];
        readonly TextMeshProUGUI[] endingCounts=new TextMeshProUGUI[4];
        float endingStarted;
        bool ProgressionModalOpen=>(resultPanel?.activeSelf??false)||(prestigePanel?.activeSelf??false);
        void BuildProgressionPanels(Transform parent,GameConfig config)
        {
            resultOpen=MainButton(leagueActions,"OpenResult","優勝結果",new Vector2(.02f,.54f),new Vector2(.98f,.96f),ShowResult,hasAvailabilityRule:true);
            prestigeOpen=MainButton(leagueActions,"OpenPrestige","転生",new Vector2(.02f,.04f),new Vector2(.98f,.46f),()=>ShowPrestige(false),hasAvailabilityRule:true);
            var result=ui.Panel("ResultPanel",parent,new Color(.025f,.06f,.1f,.99f),Vector2.zero,Vector2.one);
            result.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            resultText=ui.Label(result,"",38,new Vector2(.08f,.42f),new Vector2(.92f,.94f));
            var lineup=ui.Panel("EndingTeam",result,Color.clear,new Vector2(.08f,.22f),new Vector2(.92f,.41f));endingTeam=lineup.gameObject.AddComponent<CanvasGroup>();
            for(int role=0;role<4;role++)
            {
                string name=config.roles[role].id.ToUpperInvariant();Sprite portrait=null;
                foreach(var sprite in Resources.LoadAll<Sprite>("Art/"+name))if(sprite.name==name+"_05")portrait=sprite;
                if(portrait==null)throw new System.InvalidOperationException("Ending portrait missing: "+name);
                var rect=ui.Panel("EndingRole"+role,lineup,Color.white,new Vector2(role*.25f+.02f,.32f),new Vector2(role*.25f+.23f,1));
                endingPortraits[role]=rect.GetComponent<UnityEngine.UI.Image>();endingPortraits[role].sprite=portrait;endingPortraits[role].preserveAspect=true;
                endingCounts[role]=ui.Label(lineup,"",27,new Vector2(role*.25f,0),new Vector2((role+1)*.25f,.31f));
            }
            resultContinue=ui.Button(result,"EndingContinue","続ける",new Vector2(.10f,.10f),new Vector2(.45f,.20f),ContinueAfterResult);
            resultNext=ui.Button(result,"EndingNextSeason","転生",new Vector2(.55f,.10f),new Vector2(.90f,.20f),()=>ShowPrestige(true));
            resultRetry=ui.Button(result,"RetryResultSave","保存を再試行",new Vector2(.30f,.015f),new Vector2(.70f,.085f),RetrySave);
            resultPanel=result.gameObject;resultPanel.SetActive(false);
            var confirmation=ui.Panel("PrestigePanel",parent,new Color(.025f,.06f,.1f,.99f),Vector2.zero,Vector2.one);
            confirmation.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            BuildPrestigePanel(confirmation);
            prestigePanel=confirmation.gameObject;prestigePanel.SetActive(false);
        }

        void BuildPrestigePanel(RectTransform panel)
        {
            var choices=ui.Panel("PrestigeChoices",panel,Color.clear,Vector2.zero,Vector2.one);
            prestigeChoices=choices.gameObject;
            var heading=ui.Label(choices,"転生",42,new Vector2(.06f,.89f),new Vector2(.43f,.98f));
            heading.alignment=TextAlignmentOptions.MidlineLeft;
            heading.fontStyle=FontStyles.Bold;
            pointsText=ui.Label(choices,"",36,new Vector2(.43f,.89f),new Vector2(.94f,.98f));
            pointsText.color=StadiumGold;
            pointsText.alignment=TextAlignmentOptions.MidlineRight;
            nextPointText=ui.Label(choices,"",27,new Vector2(.06f,.82f),new Vector2(.94f,.89f));
            var track=ui.Panel("PointTrack",choices,StadiumNavy,new Vector2(.07f,.80f),new Vector2(.93f,.818f));
            pointsFill=ui.Panel("PointFill",track,StadiumGold,Vector2.zero,Vector2.one);
            for(int i=0;i<3;i++)
            {
                int index=i;
                float bottom=.606f-.168f*i;
                var row=ui.Panel("Benefit"+i,choices,StadiumNavy,new Vector2(.05f,bottom),new Vector2(.95f,bottom+.15f));
                if(ui.TouchLayout)PhoneArt.Apply(row.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
                ui.Icon(row,i==0 ? 5 : i==1 ? 4 : 6,new Vector2(.018f,.22f),new Vector2(.122f,.78f));
                benefitText[i]=ui.Label(row,"",29,new Vector2(.126f,.045f),new Vector2(.61f,.955f));
                benefitText[i].alignment=TextAlignmentOptions.MidlineLeft;
                benefitText[i].margin=Vector4.zero;
                minus[i]=ui.Button(row,"DecreaseBenefit"+i,"－",new Vector2(.615f,.14f),new Vector2(.78f,.86f),()=>AdjustAllocation(index,-1));
                plus[i]=ui.Button(row,"IncreaseBenefit"+i,"＋",new Vector2(.8f,.14f),new Vector2(.98f,.86f),()=>AdjustAllocation(index,1));
            }
            championText=ui.Label(choices,"",25,new Vector2(.05f,.18f),new Vector2(.95f,.255f));
            championText.color=StadiumMuted;
            reviewButton=ui.Button(choices,"ReviewPrestige","転生を確認",new Vector2(.4f,.075f),new Vector2(.95f,.175f),()=>ShowPrestigeReview(true));

            var review=ui.Panel("PrestigeReview",panel,Color.clear,Vector2.zero,Vector2.one);
            prestigeReview=review.gameObject;
            heading=ui.Label(review,"転生しますか？",40,new Vector2(.05f,.86f),new Vector2(.95f,.97f));
            heading.fontStyle=FontStyles.Bold;
            var summary=ui.Panel("NewSeason",review,StadiumNavy,new Vector2(.06f,.525f),new Vector2(.94f,.835f));
            if(ui.TouchLayout)PhoneArt.Apply(summary.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
            ui.Icon(summary,0,new Vector2(.045f,.24f),new Vector2(.27f,.76f));
            reviewNumbers=ui.Label(summary,"",30,new Vector2(.29f,.03f),new Vector2(.98f,.97f));
            reviewNumbers.alignment=TextAlignmentOptions.MidlineLeft;
            prestigeText=ui.Label(review,"",26,new Vector2(.06f,.295f),new Vector2(.94f,.52f));
            // Keep the destructive button away from the previous page's tap position.
            prestigeConfirm=ui.Button(review,"ConfirmPrestige","転生する",new Vector2(.18f,.192f),new Vector2(.82f,.29f),ConfirmPrestige);
            prestigeBack=ui.Button(panel,"CancelPrestige","戻る",new Vector2(.05f,.075f),new Vector2(.38f,.175f),ProgressionBack);
            prestigeRetry=ui.Button(panel,"RetryPrestigeSave","保存を再試行",new Vector2(.40f,.075f),new Vector2(.95f,.175f),RetrySave);
        }

        PrestigePreview PreviewAllocation() => Session.PreviewPrestige(allocation[0],allocation[1],allocation[2]);

        void AdjustAllocation(int index,int delta)
        {
            if(!prestigeChoices.activeInHierarchy || !(delta>0 ? plus[index] : minus[index]).interactable)return;
            allocation[index]+=delta;
            RefreshProgressionPanels();
        }

        void ShowPrestigeReview(bool reviewing)
        {
            prestigeChoices.SetActive(!reviewing);
            prestigeReview.SetActive(reviewing);
            RefreshProgressionPanels();
            EventSystem.current.SetSelectedGameObject(prestigeBack.gameObject);
        }

        void RefreshPrestige(bool allowed)
        {
            var s=Session.State;
            var next=PreviewAllocation();
            bool retry=Session.SaveError!=null || Session.Frozen;
            prestigeRetry.gameObject.SetActive(retry);
            reviewButton.gameObject.SetActive(!retry);
            bool ready=allowed && !retry && next.Valid && Session.CanPrestige(prestigeSeason);
            bool reviewing=prestigeReview.activeSelf;
            reviewButton.interactable=ready;
            prestigeConfirm.interactable=ready && reviewing;
            UiFactory.Place(prestigeBack.transform,reviewing && !retry ? .18f : .05f,.075f,reviewing && !retry ? .82f : .38f,.175f);
            if(reviewing)
            {
                string unspent=next.UnspentPoints>0 ? $"\n★{next.UnspentPoints} 持ち越し" : "";
                reviewNumbers.text=$"<b>L1　走者1人</b>\n所持金 {s.coins:N0} → {next.StartingCoins:N0}\n初TD <color=#FFD46B>{next.FirstTouchdownCoins}コイン</color>\n補給 {next.SupplyMultiplier:F2}倍"+unspent;
                prestigeText.text=Session.SaveError ??
                    "増員・選手と設備のLv・リーグ進捗をリセット\n★・役割解放・実績・通算記録を引き継ぎます\n<color=#FFD46B>この操作は取り消せません</color>";
                return;
            }
            pointsText.text=$"残り ★{next.UnspentPoints}";
            nextPointText.text=next.NextPointTD==0 ? $"通算 {s.lifetimeTD:N0} TD　★上限" : $"次の★　通算 {s.lifetimeTD:N0} / {next.NextPointTD:N0} TD";
            pointsFill.anchorMax=new Vector2(next.NextPointTD==0 ? 1f : (float)s.lifetimeTD/next.NextPointTD,1);
            benefitText[0].text=BenefitLabel("TD報酬",0,$"{next.RewardMultiplier:F2}倍　{next.FirstTouchdownCoins}コイン");
            benefitText[1].text=BenefitLabel("ボール補給",1,$"{next.SupplyMultiplier:F2}倍");
            benefitText[2].text=BenefitLabel("開始コイン",2,$"{next.StartingCoins:N0}コイン");
            championText.text=Session.SaveError ?? (next.PrestigeCount>s.prestigeCount ?
                $"優勝特典　{1+s.prestigeCount*.25:F2} → {1+next.PrestigeCount*.25:F2}倍" : "★は転生のたびに振り直せます");
            for(int i=0;i<3;i++)
            {
                minus[i].interactable=ready && allocation[i]>0;
                plus[i].interactable=ready && next.UnspentPoints>0 && allocation[i]<PrestigePreview.MaxTier;
            }
        }

        string BenefitLabel(string title,int index,string value)
        {
            string level=allocation[index]==PrestigePreview.MaxTier ? "MAX" : "Lv"+allocation[index];
            return $"<b>{title}</b> <size=78%>{level}</size>\n<size=88%><color=#70EEB7>{value}</color></size>";
        }

        void UpdateProgressionPanels()
        {
            if(resultPanel.activeSelf)
            {
                float amount=Session.State.firstEndingSeen?1:Mathf.SmoothStep(0,1,(Time.unscaledTime-endingStarted)/1.2f);
                endingTeam.alpha=amount;endingTeam.transform.localScale=Vector3.one*(.9f+.1f*amount);
            }
            if(resumeAfterPrestige)
            {
                resumeAfterPrestige=false;resultPanel.SetActive(false);prestigePanel.SetActive(false);
                SetPortraitShop(false);
                SetPaused(false);
            }
            if(Session.State.champion && !Session.State.seasonResultSeen && !ProgressionModalOpen && !Session.OfflineActive && !Session.Frozen)ShowResult();
        }
        void ShowResult()
        {
            if(!PrepareExternalAction())return;
            if(!Session.State.champion || Session.Frozen || Session.OfflineActive)return;
            SetPaused(true);resultPanel.SetActive(true);prestigePanel.SetActive(false);pausePanel.SetActive(false);RefreshProgressionPanels();
            endingStarted=Time.unscaledTime;
            endingTeam.alpha=Session.State.firstEndingSeen?1:0;
            endingTeam.transform.localScale=Vector3.one*(Session.State.firstEndingSeen?1:.9f);
            if(!Session.State.seasonResultSeen)audio?.Champion();
            EventSystem.current.SetSelectedGameObject(resultContinue.gameObject);
            UnityEngine.Debug.Log("RESULT_OPEN season="+Session.State.seasonId+" p="+Session.State.prestigeCount+" first="+!Session.State.firstEndingSeen);
        }
        bool SaveResult()
        {
            if(!PrepareExternalAction())return false;
            if(Session.ConfirmResult(Session.State.seasonId)==WriteStatus.Saved)return true;
            RefreshProgressionPanels();return false;
        }
        void ContinueAfterResult()
        {
            if(!SaveResult())return;
            resultPanel.SetActive(false);SetPaused(false);
        }
        void ShowPrestige(bool fromResult)
        {
            if(!PrepareExternalAction())return;
            if(!Session.CanPrestige(Session.State.seasonId) || Session.Frozen || Session.OfflineActive)return;
            if(fromResult && !SaveResult())return;
            prestigeFromMenu=pausePanel.activeSelf;
            SetPaused(true);
            var state=Session.State;
            prestigeSeason=state.seasonId;
            prestigeFromResult=fromResult;
            allocation[0]=state.rewardBonusTier;
            allocation[1]=state.supplyBonusTier;
            allocation[2]=state.cashBonusTier;
            pausePanel.SetActive(false);
            resultPanel.SetActive(false);
            prestigePanel.SetActive(true);
            ShowPrestigeReview(false);
        }
        void ConfirmPrestige()
        {
            if(!prestigeReview.activeInHierarchy || !prestigeConfirm.interactable)return;
            if(Session.ConfirmPrestige(prestigeSeason,allocation[0],allocation[1],allocation[2])!=WriteStatus.Saved)
                RefreshProgressionPanels();
        }
        void OnPrestigeChanged(int count)
        {
            resumeAfterPrestige=true;
            receiptIndex=-1;
            lastTouchdownCoins=-1;
            notices.RemoveAll(n=>!n.id.StartsWith("ACH") || n.id=="ACH0");
            ResetVisit();
            audio?.SetLeague(1);
            string heading=count>0 ? $"優勝特典 {count}/3　{1+count*.25:F2}倍" : "転生　L1";
            AddNotice("SEASON_MULTIPLIER",$"{heading}\n1 TD　{Simulation.BaseTouchdownReward(0)}コイン");
            UnityEngine.Debug.Log("PRESTIGE_COMMITTED p="+count+" season="+Session.State.seasonId+" coins="+Session.State.coins+" roster="+Simulation.AgentCount);
        }
        void ProgressionBack()
        {
            if(Session.Frozen)return;
            if(prestigePanel.activeSelf)
            {
                if(prestigeReview.activeSelf){ShowPrestigeReview(false);return;}
                prestigePanel.SetActive(false);
                if(prestigeFromResult){resultPanel.SetActive(true);EventSystem.current.SetSelectedGameObject(resultContinue.gameObject);}
                else if(prestigeFromMenu){pausePanel.SetActive(true);EventSystem.current.SetSelectedGameObject(menuPrestige.gameObject);}
                else SetPaused(false);
            }
            else if(resultPanel.activeSelf)ContinueAfterResult();
        }
        void RefreshProgressionPanels()
        {
            if(resultPanel==null)return;
            var s=Session.State;int best=0;for(int i=1;i<4;i++)if(s.seasonRoleTD[i]>s.seasonRoleTD[best])best=i;
            for(int role=0;role<4;role++)
            {
                int count=Simulation.Config.roles[role].freeCount+s.paidHires[role];
                endingCounts[role].text=Simulation.Config.roles[role].id.ToUpperInvariant()+" "+count+"人";
                endingPortraits[role].color=count>0?Color.white:new Color(.35f,.4f,.45f,1);
            }
            resultText.text=(s.firstEndingSeen?"シーズン優勝！":"初めての優勝！")+$"\n8リーグを制覇しました\nチーム RB{1+s.paidHires[0]} / OL{s.paidHires[1]} / QB{s.paidHires[2]} / WR{s.paidHires[3]}\n初回クリア {TimeText(s.firstClearSeconds)}\n今季TD {s.seasonTD:N0} / 最多得点 {Simulation.Config.roles[best].name}\n優勝特典 {s.prestigeCount}/3　{(4+s.prestigeCount)/4.0:F2}倍"+(Session.SaveError==null?"":"\n"+Session.SaveError);
            resultOpen.interactable=!Blocked && s.champion;
            prestigeOpen.interactable=!Blocked && Session.CanPrestige(s.seasonId);
            menuPrestige.interactable=!Session.Frozen&&!Session.OfflineActive&&Session.CanPrestige(s.seasonId);
            LayoutPhonePauseActions(Session.Frozen || Session.SaveError!=null,menuPrestige.interactable);
            if(menuPrestige.gameObject.activeInHierarchy || prestigeOpen.gameObject.activeInHierarchy)
            {
                int available=Session.PreviewPrestige().UnspentPoints;
                string label=available>0 ? $"転生　★{available}" : "転生";
                menuPrestige.GetComponentInChildren<TextMeshProUGUI>(true).text=label;
                prestigeOpen.GetComponentInChildren<TextMeshProUGUI>(true).text=label;
            }
            bool frontAllowed=!Session.Frozen && !Session.OfflineActive;
            resultContinue.interactable=frontAllowed;resultNext.interactable=frontAllowed && Session.CanPrestige(s.seasonId);
            prestigeBack.interactable=frontAllowed;
            if(prestigePanel.activeSelf)RefreshPrestige(frontAllowed);
            resultRetry.interactable=prestigeRetry.interactable=!Session.OfflineActive && (Session.Frozen || Session.SaveError!=null);
        }
    }
}
