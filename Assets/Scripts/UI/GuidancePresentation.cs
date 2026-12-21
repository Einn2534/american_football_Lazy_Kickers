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
        long lastTouchdownCoins=-1;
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
            var panel=ui.Panel("Guidance",parent,UiFactory.Surface,Vector2.zero,Vector2.one);guidancePanel=panel.gameObject;
            guidanceText=ui.Label(panel,"",28,new Vector2(.01f,.02f),new Vector2(.59f,.98f));
            guidanceText.lineSpacing = -9;
            guidanceAction=MainButton(panel,"GuidanceAction","",new Vector2(.60f,.15f),new Vector2(.79f,.85f),GuidanceAction);
            guidanceClose=MainButton(panel,"CloseGuidance","",new Vector2(.80f,.15f),new Vector2(.99f,.85f),DismissGuidance);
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
        void OnAchievement(int id)
        {
            // The first score and first recruit already have a coaching message on the match screen.
            if(phonePortrait && (id==0||id==1))
            {
                if(MilestoneTracker.NextGuide(Session.State)==id+1)return;
                if(id==0){AddNotice("ACH0",$"初タッチダウン！\n＋{lastTouchdownCoins:N0}コイン");return;}
            }
            AddNotice("ACH"+id,"実績解除！\n"+Simulation.Config.achievements[id].name);
        }
        string PhoneGuideText(int guide)
        {
            var state=Session.State;
            if(guide==0)return "右端でタッチダウン（TD）";
            if(guide==1)
            {
                return lastTouchdownCoins>=0 ? $"タッチダウン！　＋{lastTouchdownCoins:N0}コイン（下で走者を増員）"
                    : $"1 TD　{Simulation.BaseTouchdownReward(state.levels[5]):N0}コイン（下のボタンで走者を増員）";
            }
            if(guide==2 && state.paidHires[0]>0)
            {
                int runners=Simulation.Config.roles[0].freeCount+state.paidHires[0];
                return $"{runners}人で同時にボールを運べます";
            }
            return GuidePrompt[guide];
        }
        void OnLeagueCleared(int league)
        {
            if(league>=8)return;audio?.Play(GameSound.Promote);
            AddNotice("LEAGUE"+league,$"L{league+1} {Simulation.Config.leagues[league].name} 解放",league+1);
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
                else if(Clock.Paused||UtilityOpen||ProgressionModalOpen||OfflineModalOpen||portraitShopOpen)front.until+=elapsed;
                if(WallSeconds>=front.until)notices.RemoveAt(0);
            }
            if(notices.Count>0&&notices[0].until==0)notices[0].until=WallSeconds+(notices[0].target>0?30:8);
            var s=Session.State;
            if(!Session.Paused&&!Session.Frozen&&!stagnationShown&&s.currentLeague>=2&&s.onlineSeconds-visitStart>=30&&s.leagues[s.currentLeague-1].td==visitTD)
            {stagnationShown=true;AddNotice("STAGNATION","突破が難しいときは、\nリーグ1で資金を増やせます。",1);}
            currentGuide=notices.Count>0?-1:MilestoneTracker.NextGuide(s);
            bool hasMessage = notices.Count > 0 || currentGuide >= 0;
            bool visible = !portraitShopOpen && (!phonePortrait || hasMessage);
            if (phonePortrait && guidancePanel.activeSelf != visible) layoutDirty = true;
            guidancePanel.SetActive(visible);
            if(portraitShopOpen)return;
            bool previousAction = guidanceAction.gameObject.activeSelf;
            guidanceClose.gameObject.SetActive(hasMessage);
            if (!hasMessage)
            {
                guidanceText.text = string.Empty;
                guidanceAction.gameObject.SetActive(false);
                return;
            }
            if(notices.Count>0)
            {
                var notice=notices[0];guidanceText.text=notice.text;
                guidanceAction.gameObject.SetActive(notice.target>0);guidanceAction.GetComponentInChildren<TextMeshProUGUI>().text=notice.target==1?"L1へ":"無料で移動";
                guidanceClose.GetComponentInChildren<TextMeshProUGUI>().text=notice.target>0?"残る":"閉じる";
            }
            else
            {
                s.tutorial[currentGuide].shown=true;
                guidanceText.text=phonePortrait ? PhoneGuideText(currentGuide) : $"案内 {currentGuide+1}/8\n"+GuidePrompt[currentGuide];
                guidanceAction.gameObject.SetActive(!phonePortrait || currentGuide>=2);
                guidanceAction.GetComponentInChildren<TextMeshProUGUI>().text=phonePortrait ? (currentGuide==2 ? "設備へ" : "全案内\nスキップ") : "全スキップ";
                guidanceClose.GetComponentInChildren<TextMeshProUGUI>().text=phonePortrait ? "閉じる" : "案内を閉じる";
            }
            if (phonePortrait && previousAction != guidanceAction.gameObject.activeSelf) layoutDirty = true;
        }
        void GuidanceAction()
        {
            if(notices.Count>0){if(Session.EnqueueLeague(notices[0].target))notices.RemoveAt(0);}
            else if(phonePortrait && currentGuide==2)SetPortraitShop(true,1);
            else if(currentGuide>=0)Session.DismissGuide(currentGuide,true);
            Refresh();
        }
        void DismissGuidance()
        {
            if(notices.Count>0)notices.RemoveAt(0);else if(currentGuide>=0)Session.DismissGuide(currentGuide,false);Refresh();
        }
    }
}
