using System;
using LazyKickers.Core;
using LazyKickers.Save;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        GameObject utilityPanel,recordScroll,helpScroll;
        SettingsView settingsView;
        TextMeshProUGUI utilityTitle,recordSummary;
        readonly TextMeshProUGUI[] achievementRows=new TextMeshProUGUI[15];
        bool utilityReturnPaused,helpFromSettings;
        bool UtilityOpen=>(utilityPanel?.activeSelf??false)||(settingsView?.Root.activeSelf??false)||ClubStoreOpen;
        static readonly string[] GuideText={
            "選手は自動でボールを運びます。右端に到達するとTDとコインを獲得します。最初は見ているだけで大丈夫です。",
            "RBを増やすと同時に球を運べます。増員は無料分を含めて80人まで。購入は1・10・MAXから選べます。",
            "球待ちが長ければ供給を、1回の収入を増やすなら報酬を強化します。必要額と不足額は購入ボタンで確認できます。",
            "リーグのTDと累計収益の両方で次が解放されます。買い物で進捗は減りません。下のリーグにもいつでも戻れます。",
            "L2でOLが解放されます。守備に止められたら道を開ける選手を雇いましょう。難しいときはL1で資金を増やせます。",
            "OLが守備を止めている間は、タックルとパス妨害が止まります。金色のバーが出た守備のそばをRBが通る様子を見てみましょう。",
            "L3でQBとWRが解放されます。投げる選手と受け取る選手が各1人以上必要です。QBだけではパスを始めません。",
            "WRは捕球した後に右端へ走ります。QBの強化は投球距離と再投球、WRの強化は移動と捕球を改善します。"
        };
        internal static string GuideDescription(int index)=>GuideText[index];
        void BuildMenus(Transform parent)
        {
            settingsView=new SettingsView(ui,parent,()=>Session.State.settings,edit=>{
                if(!PrepareExternalAction()||Session.Frozen||Session.OfflineActive)return false;
                bool saved=Session.UpdateSettings(edit)==WriteStatus.Saved;Refresh();return saved;
            },SettingsStatus,CloseUtility,ShowHelpFromSettings,RetrySave,()=>Session.Frozen||Session.SaveError!=null);
            var panel=ui.Panel("UtilityPanel",parent,new Color(.025f,.06f,.1f),Vector2.zero,Vector2.one);
            panel.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;utilityPanel=panel.gameObject;
            utilityTitle=ui.Label(panel,"",42,new Vector2(.08f,.88f),new Vector2(.92f,.98f));
            var records=ui.ScrollContent("RecordsScroll",panel,new Vector2(.08f,.15f),new Vector2(.92f,.87f));recordScroll=records.parent.parent.gameObject;
            recordSummary=ui.Label(ui.FlowCard("RecordSummary",records,740),"",30,new Vector2(.03f,.02f),new Vector2(.97f,.98f));
            for(int i=0;i<15;i++)achievementRows[i]=ui.Label(ui.FlowCard("Achievement"+i,records,160),"",30,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            var help=ui.ScrollContent("HelpScroll",panel,new Vector2(.08f,.15f),new Vector2(.92f,.87f));helpScroll=help.parent.parent.gameObject;
            HelpCard(help,"操作", ui.TouchLayout ? UiFactory.TouchControls : "マウスで購入・タブ・リーグを選びます。\n1/2/3：チーム/設備/リーグ　Space：応援\nTab/Shift+Tab：選択を移動　Enter：決定\nEsc：最前面の画面を閉じる。メインでは一時停止。\n音量スライダーは左右キーでも調整できます。",350);
            for(int i=0;i<8;i++)HelpCard(help,"案内 "+(i+1),GuideText[i],220);
            HelpCard(help,"応援と表示","応援は3秒間、通常TD報酬に整数で25%を追加。再使用は20秒後です。\n金色の縁取りはボール保持者。青が味方、赤が守備です。\n守備の装飾は金の突起＝タックラー、白の2本線＝チェイサー、水色のマスク＝パスガード。",300);
            string saving = ui.TouchLayout ? "30秒ごとに自動保存します。メニューの「保存してタイトルへ」でも保存できます。" : "30秒ごとの自動保存と、正常終了時に保存します。保存して終了してください。";
            HelpCard(help,"保存と不在報酬",saving+"\n不在報酬は最大8時間、試合中の50%のコインとTDです。TDは今のリーグの目標にも入ります。\n精算は保存成功後に加算済みとなり、閉じる操作で再入金しません。時計の逆行は報酬0で収益を再計測します。",350);
            HelpCard(help,"転生と優勝","メニューからいつでも転生できます。L1・走者1人に戻り、所持金・強化Lv・リーグ進捗をリセット。役割解放・実績・通算記録を引き継ぎます。\n通算TDで得た★は、転生のたびにTD報酬・ボール補給・開始コインに振り直せます。\nL8優勝後の転生でTD報酬にさらに1.25・1.50・1.75倍の特典がつきます。\n優勝特典2からは「縛りシーズン」を選べます。目標のリーグを制覇すると縛りが解け、ごほうびがずっと残ります。",500);
            ui.Button(panel,"CloseUtility","戻る",new Vector2(.30f,.025f),new Vector2(.70f,.12f),CloseUtility);
            utilityPanel.SetActive(false);
            ui.Navigation.ScopeProvider=NavigationScope;
        }
        void HelpCard(Transform content,string heading,string text,float height)
            =>ui.Label(ui.FlowCard(heading,content,height),heading+"\n"+text,30,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
        Transform NavigationScope()
        {
            if(OfflineModalOpen)return offlinePanel.transform;
            if(prestigePanel?.activeSelf??false)return prestigePanel.transform;
            if(resultPanel?.activeSelf??false)return resultPanel.transform;
            if(ClubStoreOpen)return clubStorePanel.transform;
            if(settingsView?.Root.activeSelf??false)return settingsView.Root.transform;
            if(utilityPanel?.activeSelf??false)return utilityPanel.transform;
            if(pausePanel?.activeSelf??false)return pausePanel.transform;
            if(portraitShopOpen)return phoneShopSheet;
            return ui.Root;
        }
        void OpenUtility(int page)
        {
            if(!PrepareExternalAction()||Session.Frozen||OfflineModalOpen)return;
            utilityReturnPaused=Clock.Paused;helpFromSettings=false;
            SetPaused(utilityReturnPaused || page!=0);pausePanel.SetActive(false);
            settingsView.Root.SetActive(page==2);utilityPanel.SetActive(page!=2);
            recordScroll.SetActive(page==0);helpScroll.SetActive(page==1);utilityTitle.text=page==0?"記録と実績":"遊び方";
            RefreshUtility();EventSystem.current.SetSelectedGameObject(GameObject.Find(page==2?"CloseSettings":"CloseUtility"));
        }
        void ShowHelpFromSettings()
        {
            settingsView.Root.SetActive(false);utilityPanel.SetActive(true);recordScroll.SetActive(false);helpScroll.SetActive(true);
            helpFromSettings=true;utilityTitle.text="遊び方";EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseUtility"));
        }
        void CloseUtility()
        {
            if(ClubStoreOpen){CloseClubStore();return;}
            if(settingsView.TryClosePrivacy())return;
            if(helpFromSettings)
            {helpFromSettings=false;utilityPanel.SetActive(false);settingsView.Root.SetActive(true);EventSystem.current.SetSelectedGameObject(GameObject.Find("CloseSettings"));return;}
            utilityPanel.SetActive(false);settingsView.Root.SetActive(false);SetPaused(utilityReturnPaused);
            EventSystem.current.SetSelectedGameObject(utilityReturnPaused?resume.gameObject:GameObject.Find("Pause"));
        }
        string SettingsStatus()
        {
            var data=Session.State.offline;IncomeSamples.FreezeRate(data);
            return "不在報酬の基準："+(data.observed?$"{data.baseCoinsPerSecond:F3} コイン/秒":"計測中")+(data.touchdownRateTicks>0?$"・{IncomeSamples.SavedTouchdownRate(data)*60:F1} TD/分":"")+"\n最大{PrestigeTree.OfflineCapSeconds(Session.State.Node(PrestigeTree.C2))/3600}時間・{Math.Round(SeasonRules.OfflineEfficiency(Session.State)*100)}%（応援と2倍の追加分は除外）\n"+(data.sampleSeconds<60?"収益を計測中です。\n":"")+(Session.SaveError??"保存済み："+Session.LastSuccessUtc)+"\n"+ui.VersionText(Simulation.Config.buildNumber);
        }
        void RefreshUtility()
        {
            if(settingsView?.Root.activeSelf??false)settingsView.Refresh();
            if(!(utilityPanel?.activeSelf??false)||!recordScroll.activeSelf)return;
            var s=Session.State;
            recordSummary.text=$"通算\n財布 {s.coins:N0} コイン\nオンライン {TimeText(s.onlineSeconds)}\nTD {s.lifetimeTD:N0}回 / RB{s.roleTD[0]:N0}・WR{s.roleTD[3]:N0}\n入金 {s.lifetimeIncome:N0} コイン\nうち不在 {s.lifetimeOfflineIncome:N0} コイン\nブロック {s.blocks:N0}回\n捕球 {s.catches:N0}回 / 投球 {s.passAttempts:N0}回\n初回優勝 {(s.firstClearSeconds<0?"未達":TimeText(s.firstClearSeconds))}\n\n現在のシーズン\nプレイ {TimeText(s.seasonSeconds)}\nTD {s.seasonTD:N0}回 / RB{s.seasonRoleTD[0]:N0}・WR{s.seasonRoleTD[3]:N0}\n入金 {s.seasonIncome:N0} コイン\n優勝特典 {s.prestigeCount}/3\n縛り達成 {System.Linq.Enumerable.Sum(s.ruleClears)}/{SeasonRules.Count*SeasonRules.MaxLevel}";
            for(int i=0;i<15;i++)
            {
                var a=Simulation.Config.achievements[i];achievementRows[i].text=(s.achievements[i]?"✓ 達成　":"未達　")+a.name+"\n"+AchievementRequirement(a)+"\n進捗 "+AchievementProgress(i);
            }
        }
        static string AchievementRequirement(AchievementDefinition a)
        {
            switch(a.condition)
            {
                case "lifetimeTD":return $"通算TD {a.target:N0}回";
                case "rbPaid":return $"有料RBを{a.target:N0}人雇う";
                case "teamCount":return $"現在の味方総数 {a.target:N0}人";
                case "blocks":return $"通算ブロック成功 {a.target:N0}回";
                case "catches":return $"通算捕球成功 {a.target:N0}回";
                case "wrTD":return $"WRの通算TD {a.target:N0}回";
                case "clearedLeague":return $"L{a.target}を一度クリア";
                case "prestige":return $"優勝後に転生 {a.target:N0}回完了";
                default:throw new InvalidOperationException("Unknown achievement condition");
            }
        }
        string AchievementProgress(int id)
        {
            var s=Session.State;long current=0,target=Simulation.Config.achievements[id].target;
            if(s.achievements[id])return "達成済み";
            switch(id)
            {
                case 0:case 8:case 9:case 10:current=s.lifetimeTD;break;
                case 1:current=s.paidHires[0];break;
                case 2:case 3:case 4:current=Simulation.AgentCount;break;
                case 5:current=s.blocks;break;case 6:current=s.catches;break;case 7:current=s.roleTD[3];break;
                case 13:case 14:current=s.prestigeCount;break;
                default:return s.achievements[id]?"達成":"未達";
            }
            return $"{current:N0}/{target:N0}";
        }
        static string TimeText(double seconds)
        {
            seconds=Math.Max(0,seconds);
            return Math.Floor(seconds/3600).ToString("N0")+":"+((int)(seconds%3600/60)).ToString("D2")+":"+((int)(seconds%60)).ToString("D2");
        }
    }
}
