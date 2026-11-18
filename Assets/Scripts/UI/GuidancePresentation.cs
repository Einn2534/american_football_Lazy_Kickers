using System;
using System.Collections.Generic;
using LazyKickers.Core;
using UnityEngine;
using TMPro;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        sealed class Notice {public string id,text;public int target;public double until;}
        readonly List<Notice> notices=new List<Notice>(3);
        GameObject guidancePanel;
        TextMeshProUGUI guidanceText;
        UnityEngine.UI.Button guidanceAction,guidanceClose;
        int currentGuide=-1;
        double visitStart;
        double lastGuidanceWall;
        long visitTD;
        bool stagnationShown;
        static readonly string[] GuidePrompt={
            "選手が自動で運びます。\n右端に着くとTDとコイン！",
            "RBを1人増員しましょう。\n球を同時に運べます。",
            "供給か報酬を強化しましょう。\n球待ちと1回の収入を改善できます。",
            "TDと累計収益の両方で次へ。\n買い物で進捗は減りません。",
            "L2からは守備が登場。\nOLを雇って道を開けましょう。",
            "金色バーの守備は停止中。\nその間にRBが通る様子を観察。",
            "QBとWRを各1人雇いましょう。\n両方そろうとパスが始まります。",
            "WRの初TDを見届けましょう。\nQBとWRの強化で経路が変わります。"
        };
        void BuildGuidance(Transform parent)
        {
            var panel=ui.Panel("Guidance",parent,UiFactory.Surface,new Vector2(.68f,.60f),new Vector2(.985f,.84f));guidancePanel=panel.gameObject;
            guidanceText=ui.Label(panel,"",28,new Vector2(.04f,.34f),new Vector2(.96f,.97f));
            guidanceAction=MainButton(panel,"GuidanceAction","",new Vector2(.04f,.02f),new Vector2(.48f,.29f),GuidanceAction);
            guidanceClose=MainButton(panel,"CloseGuidance","",new Vector2(.52f,.02f),new Vector2(.96f,.29f),DismissGuidance);
            Session.AchievementUnlocked+=OnAchievement;Session.LeagueCleared+=OnLeagueCleared;
            ResetVisit();
        }
        void ResetVisit(){visitStart=Session.State.onlineSeconds;visitTD=Session.State.leagues[Session.State.currentLeague-1].td;stagnationShown=false;}
        void AddNotice(string id,string text,int target=0)
        {
            foreach(var notice in notices)if(notice.id==id)return;
            if(notices.Count==3)notices.RemoveAt(0);
            notices.Add(new Notice{id=id,text=text,target=target});
        }
        void OnAchievement(int id)=>AddNotice("ACH"+id,"実績解除！\n"+Simulation.Config.achievements[id].name);
        void OnLeagueCleared(int league)
        {
            if(league>=8)return;audio?.Play(GameSound.Promote);
            AddNotice("LEAGUE"+league,$"次のリーグを解放！\nL{league+1} {Simulation.Config.leagues[league].name}\n移動は無料です。",league+1);
        }
        void RefreshGuidance()
        {
            if(guidancePanel==null)return;
            double elapsed=Math.Max(0,WallSeconds-lastGuidanceWall);lastGuidanceWall=WallSeconds;
            // A queued notice gets its full lifetime when it first reaches the front.
            // Result/confirmation time must not expire an unseen season multiplier.
            if(notices.Count>0)
            {
                var front=notices[0];
                if(front.until==0)front.until=WallSeconds+(front.target>0?30:8);
                else if(Clock.Paused||UtilityOpen||ProgressionModalOpen||OfflineModalOpen)front.until+=elapsed;
                if(WallSeconds>=front.until)notices.RemoveAt(0);
            }
            if(notices.Count>0&&notices[0].until==0)notices[0].until=WallSeconds+(notices[0].target>0?30:8);
            var s=Session.State;
            if(!Session.Paused&&!Session.Frozen&&!stagnationShown&&s.currentLeague>=2&&s.onlineSeconds-visitStart>=30&&s.leagues[s.currentLeague-1].td==visitTD)
            {stagnationShown=true;AddNotice("STAGNATION","突破が難しいときは、\nリーグ1で資金を増やせます。",1);}
            currentGuide=notices.Count>0?-1:MilestoneTracker.NextGuide(s);
            bool visible=notices.Count>0||currentGuide>=0;
            guidancePanel.SetActive(visible);
            var canvasRect=(RectTransform)ui.Root;
            float canvasHeight=Mathf.Max(1,canvasRect.rect.height);
            float top=fieldFrame.anchorMax.y;
            float bottom=Mathf.Max(fieldFrame.anchorMin.y,top-190/canvasHeight);
            var guideRect=(RectTransform)guidancePanel.transform;
            guideRect.anchorMin=new Vector2(canvasRect.rect.width<1500?.52f:.64f,bottom);guideRect.anchorMax=new Vector2(.985f,top);
            if(!visible)return;
            if(notices.Count>0)
            {
                var notice=notices[0];guidanceText.text=notice.text;
                guidanceAction.gameObject.SetActive(notice.target>0);guidanceAction.GetComponentInChildren<TextMeshProUGUI>().text=notice.target==1?"リーグ1へ":"進む";
                guidanceClose.GetComponentInChildren<TextMeshProUGUI>().text=notice.target>0?"このまま":"閉じる";
            }
            else
            {
                s.tutorial[currentGuide].shown=true;
                guidanceText.text=$"案内 {currentGuide+1}/8\n"+GuidePrompt[currentGuide];
                guidanceAction.gameObject.SetActive(true);guidanceAction.GetComponentInChildren<TextMeshProUGUI>().text="全スキップ";
                guidanceClose.GetComponentInChildren<TextMeshProUGUI>().text="案内を閉じる";
            }
            guidanceAction.interactable=guidanceClose.interactable=!Blocked;
        }
        void GuidanceAction()
        {
            if(notices.Count>0){if(Session.EnqueueLeague(notices[0].target))notices.RemoveAt(0);}
            else if(currentGuide>=0)Session.DismissGuide(currentGuide,true);
            Refresh();
        }
        void DismissGuidance()
        {
            if(notices.Count>0)notices.RemoveAt(0);else if(currentGuide>=0)Session.DismissGuide(currentGuide,false);Refresh();
        }
    }
}
