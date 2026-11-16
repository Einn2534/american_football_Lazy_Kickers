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
        bool prestigeFromResult,resumeAfterPrestige;
        CanvasGroup endingTeam;
        readonly UnityEngine.UI.Image[] endingPortraits=new UnityEngine.UI.Image[4];
        readonly TextMeshProUGUI[] endingCounts=new TextMeshProUGUI[4];
        float endingStarted;
        bool ProgressionModalOpen=>(resultPanel?.activeSelf??false)||(prestigePanel?.activeSelf??false);
        void BuildProgressionPanels(Transform parent,GameConfig config)
        {
            resultOpen=MainButton(leagueActions,"OpenResult","優勝結果",new Vector2(.02f,.54f),new Vector2(.98f,.96f),ShowResult);
            prestigeOpen=MainButton(leagueActions,"OpenPrestige","シーズン更新",new Vector2(.02f,.04f),new Vector2(.98f,.46f),()=>ShowPrestige(false));
            var result=ui.Panel("ResultPanel",parent,new Color(.025f,.06f,.1f,.99f),Vector2.zero,Vector2.one);
            result.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            resultText=ui.Label(result,"",38,new Vector2(.08f,.42f),new Vector2(.92f,.94f));
            var lineup=ui.Panel("EndingTeam",result,Color.clear,new Vector2(.08f,.22f),new Vector2(.92f,.41f));endingTeam=lineup.gameObject.AddComponent<CanvasGroup>();
            for(int role=0;role<4;role++)
            {
                string name=config.roles[role].id.ToUpperInvariant();Sprite portrait=null;
                foreach(var sprite in Resources.LoadAll<Sprite>("Art/"+name))if(sprite.name==name+"_05")portrait=sprite;
                if(portrait==null)throw new System.InvalidOperationException("Ending portrait missing: "+name);
                var rect=ui.Panel("EndingRole"+role,lineup,Color.white,new Vector2(role*.25f+.02f,.22f),new Vector2(role*.25f+.23f,1));
                endingPortraits[role]=rect.GetComponent<UnityEngine.UI.Image>();endingPortraits[role].sprite=portrait;endingPortraits[role].preserveAspect=true;
                endingCounts[role]=ui.Label(lineup,"",27,new Vector2(role*.25f,0),new Vector2((role+1)*.25f,.23f));
            }
            resultContinue=ui.Button(result,"EndingContinue","続ける",new Vector2(.10f,.10f),new Vector2(.45f,.20f),ContinueAfterResult);
            resultNext=ui.Button(result,"EndingNextSeason","シーズン更新を見る",new Vector2(.55f,.10f),new Vector2(.90f,.20f),()=>ShowPrestige(true));
            resultRetry=ui.Button(result,"RetryResultSave","保存を再試行",new Vector2(.30f,.015f),new Vector2(.70f,.085f),RetrySave);
            resultPanel=result.gameObject;resultPanel.SetActive(false);
            var confirmation=ui.Panel("PrestigePanel",parent,new Color(.025f,.06f,.1f,.99f),Vector2.zero,Vector2.one);
            confirmation.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            prestigeText=ui.Label(confirmation,"",33,new Vector2(.08f,.34f),new Vector2(.92f,.94f));
            prestigeBack=ui.Button(confirmation,"CancelPrestige","戻る",new Vector2(.10f,.16f),new Vector2(.45f,.29f),ProgressionBack);
            prestigeConfirm=ui.Button(confirmation,"ConfirmPrestige","更新する",new Vector2(.55f,.16f),new Vector2(.90f,.29f),ConfirmPrestige);
            prestigeRetry=ui.Button(confirmation,"RetryPrestigeSave","保存を再試行",new Vector2(.30f,.03f),new Vector2(.70f,.12f),RetrySave);
            prestigePanel=confirmation.gameObject;prestigePanel.SetActive(false);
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
                resumeAfterPrestige=false;resultPanel.SetActive(false);prestigePanel.SetActive(false);SetPaused(false);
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
            SetPaused(true);prestigeSeason=Session.State.seasonId;prestigeFromResult=fromResult;
            resultPanel.SetActive(false);prestigePanel.SetActive(true);pausePanel.SetActive(false);RefreshProgressionPanels();
            EventSystem.current.SetSelectedGameObject(prestigeBack.gameObject);
        }
        void ConfirmPrestige()
        {
            if(Session.ConfirmPrestige(prestigeSeason)!=WriteStatus.Saved)RefreshProgressionPanels();
        }
        void OnPrestigeChanged(int count)
        {
            resumeAfterPrestige=true;
            notices.RemoveAll(n=>n.target>0||n.id=="PURCHASE_REJECTED"||n.id=="SEASON_MULTIPLIER");ResetVisit();audio?.SetLeague(1);
            AddNotice("SEASON_MULTIPLIER","シーズン更新 "+count+"/3\n通常報酬 "+((4+count)/4.0).ToString("F2")+"倍");
            UnityEngine.Debug.Log("PRESTIGE_COMMITTED p="+count+" season="+Session.State.seasonId+" coins="+Session.State.coins+" roster="+Simulation.AgentCount);
        }
        void ProgressionBack()
        {
            if(Session.Frozen)return;
            if(prestigePanel.activeSelf)
            {
                prestigePanel.SetActive(false);
                if(prestigeFromResult){resultPanel.SetActive(true);EventSystem.current.SetSelectedGameObject(resultContinue.gameObject);}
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
            resultText.text=(s.firstEndingSeen?"シーズン優勝！":"初めての優勝！")+$"\n8リーグを制覇しました\nチーム RB{1+s.paidHires[0]} / OL{s.paidHires[1]} / QB{s.paidHires[2]} / WR{s.paidHires[3]}\n初回クリア {TimeText(s.firstClearSeconds)}\n今季TD {s.seasonTD:N0} / 最多得点 {Simulation.Config.roles[best].name}\n更新{s.prestigeCount}/3　通常報酬{(4+s.prestigeCount)/4.0:F2}倍"+(Session.SaveError==null?"":"\n"+Session.SaveError);
            prestigeText.text=$"シーズンを更新しますか？\n更新 {s.prestigeCount} → {s.prestigeCount+1} / 3　報酬 {(5+s.prestigeCount)/4.0:F2}倍\n初期化: 財布・有料人数・全Lv・リーグ進捗・不在サンプル\n保持: 役割解放・実績・通算記録・初回終了・案内・設定\n無料RB1人、L1、0コインから再出発します。"+(Session.SaveError==null?"":"\n"+Session.SaveError);
            resultOpen.interactable=!Blocked && s.champion;
            prestigeOpen.interactable=!Blocked && Session.CanPrestige(s.seasonId);
            menuPrestige.interactable=!Session.Frozen&&!Session.OfflineActive&&Session.CanPrestige(s.seasonId);
            menuPrestige.GetComponentInChildren<TextMeshProUGUI>().text=s.prestigeCount>=3?"更新上限（3/3）":s.champion?"シーズン更新":"8リーグ優勝でシーズン更新";
            prestigeOpen.GetComponentInChildren<TextMeshProUGUI>().text=s.prestigeCount>=3?"更新上限（3/3）":"シーズン更新";
            bool frontAllowed=!Session.Frozen && !Session.OfflineActive;
            resultContinue.interactable=frontAllowed;resultNext.interactable=frontAllowed && Session.CanPrestige(s.seasonId);
            resultNext.GetComponentInChildren<TextMeshProUGUI>().text=s.prestigeCount>=3?"更新上限（3/3）":"シーズン更新を見る";
            prestigeConfirm.interactable=frontAllowed && Session.CanPrestige(prestigeSeason);prestigeBack.interactable=frontAllowed;
            resultRetry.interactable=prestigeRetry.interactable=!Session.OfflineActive && (Session.Frozen || Session.SaveError!=null);
        }
    }
}
