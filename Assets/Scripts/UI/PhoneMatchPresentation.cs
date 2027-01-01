using System;
using LazyKickers.Core;
using LazyKickers.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        RectTransform phoneLandscapeShop, phoneShopSheet, phonePurchaseBar, leagueProgressTrack, leagueProgressFill;
        Button quickHire, openTeamShop, closeTeamShop;
        TextMeshProUGUI quickHireText, quickHireTitle;
        string shopReceipt;
        int receiptIndex = -1;
        double receiptUntil;
        static readonly string[] RoleUpgradeLabels={"走力強化","守備封鎖","投球強化","捕球強化"};
        readonly TextMeshProUGUI[] phoneRoleInfo = new TextMeshProUGUI[4], roleUnlockHint = new TextMeshProUGUI[4];
        bool phonePortrait, portraitShopOpen;
        float sheetOpenedAt;
        long quickHireTick = -1;

        RectTransform BuildPhoneShopContainers(Transform background)
        {
            phoneLandscapeShop = ui.Panel("LandscapeShop", background, Color.clear, Vector2.zero, Vector2.one);
            phoneShopSheet = ui.Panel("PhoneShopSheet", background, new Color(.13f,.23f,.20f), Vector2.zero, Vector2.one);
            phoneShopSheet.GetComponent<Image>().raycastTarget = true;
            phoneShopSheet.gameObject.SetActive(false);
            return phoneLandscapeShop;
        }

        void BuildPhoneMatchControls(Transform background, RectTransform purchaseBar)
        {
            phonePurchaseBar = purchaseBar;
            quickHire = MainButton(background, "QuickHireRB", "RBを1人増員", Vector2.zero, Vector2.one, HireOneRunningBack, hasAvailabilityRule:true);
            ui.ButtonIcon(quickHire, 0);
            UiFactory.Select(quickHire, true);
            quickHireText = quickHire.GetComponentInChildren<TextMeshProUGUI>();
            quickHireText.fontSizeMax = 36;
            ui.Important(quickHireText);
            var colors = quickHire.colors;
            colors.disabledColor = new Color(.84f,.83f,.78f);
            quickHire.colors = colors;
            openTeamShop = MainButton(background, "OpenTeamShop", "チーム", Vector2.zero, Vector2.one, () => SetPortraitShop(true));
            closeTeamShop = MainButton(phoneShopSheet, "CloseTeamShop", "閉じる", Vector2.zero, Vector2.one, () => SetPortraitShop(false));
            amountButtons[0].GetComponentInChildren<TextMeshProUGUI>().text = "×1";
            amountButtons[1].GetComponentInChildren<TextMeshProUGUI>().text = "×10";
            leagueProgressTrack = ui.Panel("LeagueProgress", background, new Color(.09f,.15f,.13f), Vector2.zero, Vector2.one);
            leagueProgressFill = ui.Panel("LeagueProgressFill", leagueProgressTrack, new Color(.98f,.78f,.30f), Vector2.zero, Vector2.one);
            UiFactory.StylePhoneButton(boostButton, false);
            UiFactory.StylePhoneButton(tacticButton, false);
        }

        void HireOneRunningBack()
        {
            if (quickHireTick == Simulation.Tick || !Session.EnqueuePurchase(PurchaseKind.Hire,0,PurchaseAmount.One)) return;
            // Keep a second tap from buying at a different price while this purchase awaits the next game tick.
            quickHireTick = Simulation.Tick;
            quickHire.interactable = false;
        }

        void RecordPhonePurchase(PurchaseKind kind,int index,PurchaseQuote quote)
        {
            var state=Session.State;
            receiptIndex = index;
            receiptUntil = WallSeconds + 5;
            if(kind==PurchaseKind.Hire)
            {
                var role=Simulation.Config.roles[index];
                int count=role.freeCount+state.paidHires[index];
                shopReceipt=$"{count-quote.count}人 → {count}人";
            }
            else
            {
                int level=state.levels[index],oldLevel=level-quote.count;
                if(index==4)shopReceipt=$"{Simulation.SupplyPerSecond(oldLevel):F2} → {Simulation.SupplyPerSecond(level):F2} 球/秒";
                else if(index==5)shopReceipt=$"{Simulation.BaseTouchdownReward(oldLevel):N0} → {Simulation.BaseTouchdownReward(level):N0} コイン/TD";
                else shopReceipt=$"Lv{oldLevel} → Lv{level}";
            }
        }

        bool ReceiptVisible(int index) => index == receiptIndex && WallSeconds < receiptUntil;

        void BuildPhoneRosterRow(RectTransform card, int role, Button info)
        {
            phoneRoleInfo[role] = info.GetComponentInChildren<TextMeshProUGUI>();
            roleUnlockHint[role] = ui.Label(card,$"L{Simulation.Config.roles[role].unlockLeague}で解放",26,new Vector2(.43f,.05f),new Vector2(.98f,.95f));
            roleUnlockHint[role].color = new Color(.86f,.89f,.80f);
            roleUnlockHint[role].gameObject.SetActive(false);
        }

        void UpdatePhoneOrientation()
        {
            var bounds = ((RectTransform)ui.Root).rect;
            bool portrait = bounds.width < bounds.height;
            if (portrait == phonePortrait) return;
            phonePortrait = portrait;
            ApplyPhoneStadiumSkin(portrait);
            portraitShopOpen = false;
            phoneShopSheet.gameObject.SetActive(false);
            var parent = portrait ? phoneShopSheet : phoneLandscapeShop;
            phonePurchaseBar.SetParent(parent, false);
            teamPage.transform.SetParent(parent, false);
            equipmentPage.transform.SetParent(parent, false);
            leaguePage.transform.SetParent(parent, false);
            if (detailRole >= 0)
            {
                detailRole = -1;
                roleDetailRoot.SetActive(false);
                roleSummaryRoot.SetActive(true);
            }
        }

        void SetPortraitShop(bool open, int tab=0)
        {
            if (!phonePortrait || portraitShopOpen == open) return;
            if (detailRole >= 0)
            {
                detailRole = -1;
                roleDetailRoot.SetActive(false);
                roleSummaryRoot.SetActive(true);
            }
            portraitShopOpen = open;
            phoneShopSheet.gameObject.SetActive(open);
            if (open)
            {
                sheetOpenedAt = Time.unscaledTime;
                ShowTab(tab);
            }
            else Refresh();
            ui.Navigation.RequestFocus((open ? closeTeamShop : openTeamShop).gameObject);
        }

        void AnimatePhoneShop()
        {
            const float duration = .17f;
            float t = Session.State.settings.reducedEffects ? 1 : Mathf.Clamp01((Time.unscaledTime-sheetOpenedAt)/duration);
            float y = -phoneShopSheet.rect.height * (1-Mathf.SmoothStep(0,1,t));
            if (!Mathf.Approximately(phoneShopSheet.anchoredPosition.y,y))
                phoneShopSheet.anchoredPosition = new Vector2(0,y);
        }

        void LayoutPhonePurchases(bool portrait)
        {
            field.UsePortraitTurf = portrait;
            bool matchActions = portrait && !portraitShopOpen;
            bool tacticVisible = IsTacticVisible();
            quickHire.gameObject.SetActive(matchActions);
            openTeamShop.gameObject.SetActive(matchActions);
            pauseButton.gameObject.SetActive(!portraitShopOpen);
            cheerButton.gameObject.SetActive(!portraitShopOpen);
            boostButton.gameObject.SetActive(!portraitShopOpen);
            tacticButton.gameObject.SetActive(!portraitShopOpen && tacticVisible);
            leagueProgressTrack.gameObject.SetActive(portrait);
            leagueInfo.transform.parent.gameObject.SetActive(!portrait);
            if (portrait) LayoutPortraitMatch(tacticVisible);
            else LayoutLandscapeMatch(tacticVisible);

            if (!portrait || portraitShopOpen)
            {
                SetGrid(teamContent,1,portrait ? 128 : 288);
                SetGrid(equipmentContent,1,portrait ? 152 : 240);
                LayoutPhoneEquipmentCard(supplyLabel, 4, portrait);
                LayoutPhoneEquipmentCard(rewardLabel, 5, portrait);
                for (int i=0; i<milestoneViews.Length; i++)
                {
                    var view = milestoneViews[i];
                    if (view != null && view.card.activeSelf) LayoutPhoneMilestoneCard(view, portrait);
                }
                if (autoCard.activeSelf) LayoutPhoneAutoCard(portrait);
                for (int i=0; i<roleLabels.Count; i++)
                {
                    Transform card = roleLabels[i].transform.parent;
                    LayoutPhoneRosterRow(card,i,portrait);
                }
                UiFactory.Place(roleDetailScroll,.01f,0,.99f,.99f);
                roleDetailScroll.offsetMin = new Vector2(0,84);
                Vertical((RectTransform)roleDetailBack.transform,4,80);
            }
            if (guidancePanel.activeSelf)
            {
                bool hasAction=guidanceAction.gameObject.activeSelf;
                UiFactory.Place(guidanceText.transform,.025f,.01f,hasAction ? .515f : .785f,.99f);
                UiFactory.Place(guidanceAction.transform,.525f,.10f,.793f,.90f);
                UiFactory.Place(guidanceClose.transform,.807f,.10f,.978f,.90f);
            }
        }

        void LayoutPhoneRosterRow(Transform card, int index, bool portrait)
        {
            var hire=card.Find("Hire"+index);
            var upgrade=card.Find("Upgrade"+index);
            var info=phoneRoleInfo[index];
            bool locked=portrait && !Session.State.roleUnlocked[index];
            hire.gameObject.SetActive(!locked);
            upgrade.gameObject.SetActive(!locked);
            roleUnlockHint[index].gameObject.SetActive(locked);
            unlockTrophies[index].SetActive(locked);
            roleLabels[index].gameObject.SetActive(!portrait);
            var icon = card.Find("Icon"+index);
            if (portrait)
            {
                info.textWrappingMode=TextWrappingModes.Normal;
                info.fontSizeMax=26;
                UiFactory.Place(info.transform.parent,.024f,.035f,.457f,.965f);
                UiFactory.Place(info.transform,.205f,.015f,.992f,.985f);
                UiFactory.Place(icon,.038f,.25f,.112f,.75f);
                UiFactory.Place(hire,.466f,.13f,.718f,.87f);
                UiFactory.Place(upgrade,.728f,.13f,.982f,.87f);
            }
            else
            {
                info.text="説明";
                info.textWrappingMode=TextWrappingModes.NoWrap;
                info.fontSizeMax=30;
                UiFactory.Place(roleLabels[index].transform,.15f,.40f,.76f,.99f);
                UiFactory.Place(info.transform.parent,.77f,.47f,.98f,.92f);
                UiFactory.Place(info.transform,0,0,1,1);
                UiFactory.Place(icon,.015f,.79f,.15f,.96f);
                UiFactory.Place(hire,.02f,.035f,.49f,.39f);
                UiFactory.Place(upgrade,.51f,.035f,.98f,.39f);
            }
        }

        static void LayoutPhoneEquipmentCard(TextMeshProUGUI label, int index, bool portrait)
        {
            var card = label.transform.parent;
            var icon = card.Find("Icon" + index);
            var button = card.Find("Upgrade" + index);
            label.alignment = portrait ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            if (portrait)
            {
                UiFactory.Place(icon,.022f,.35f,.119f,.68f);
                UiFactory.Place(label.transform,.133f,.035f,.642f,.965f);
                UiFactory.Place(button,.655f,.13f,.977f,.87f);
            }
            else
            {
                UiFactory.Place(icon,.02f,.75f,.18f,.95f);
                UiFactory.Place(label.transform,.20f,.40f,.96f,.98f);
                UiFactory.Place(button,.03f,.04f,.97f,.35f);
            }
        }

        void LayoutPhoneAutoCard(bool portrait)
        {
            var card = autoCard.transform;
            var icon = card.Find("Icon10");
            autoLabel.alignment = portrait ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            if (portrait)
            {
                PhoneArt.Apply(card.GetComponent<Image>(), PhoneSprite.CardPanel);
                UiFactory.Place(icon,.022f,.35f,.119f,.68f);
                UiFactory.Place(autoLabel.transform,.133f,.035f,.40f,.965f);
                for (int i = 0; i < 3; i++)
                {
                    UiFactory.StylePhoneButton(autoButtons[i], false);
                    float left = .41f + i * .19f;
                    UiFactory.Place(autoButtons[i].transform,left,.13f,left+.18f,.87f);
                }
            }
            else
            {
                UiFactory.Place(icon,.02f,.75f,.18f,.95f);
                UiFactory.Place(autoLabel.transform,.20f,.40f,.96f,.98f);
                for (int i = 0; i < 3; i++)
                {
                    float left = .03f + i * .32f;
                    UiFactory.Place(autoButtons[i].transform,left,.04f,left+.30f,.35f);
                }
            }
        }

        static void LayoutPhoneMilestoneCard(MilestoneView view, bool portrait)
        {
            var card = view.card.transform;
            var icon = card.Find("Icon5");
            view.label.alignment = portrait ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            if (portrait)
            {
                PhoneArt.Apply(card.GetComponent<Image>(), PhoneSprite.CardPanel);
                UiFactory.StylePhoneButton(view.button, false);
                UiFactory.Place(icon,.022f,.35f,.119f,.68f);
                UiFactory.Place(view.label.transform,.133f,.035f,.642f,.965f);
                UiFactory.Place(view.button.transform,.655f,.13f,.977f,.87f);
            }
            else
            {
                UiFactory.Place(icon,.02f,.75f,.18f,.95f);
                UiFactory.Place(view.label.transform,.20f,.40f,.96f,.98f);
                UiFactory.Place(view.button.transform,.03f,.04f,.97f,.35f);
            }
        }

        static void FormatPhonePrice(TextMeshProUGUI label, string verb, PurchaseQuote quote, bool roster)
        {
            // Applying UI scale resets the font floor. Allow long roster totals to fit without wrapping.
            if (roster) label.fontSizeMin = 12;
            if (quote.reason == PurchaseReason.Limit) label.text=verb+"\n上限";
            else if (quote.reason == PurchaseReason.Banned) label.text=verb+"\n縛り中";
            else
            {
                long price=quote.reason == PurchaseReason.Available ? quote.cost : quote.nextCost;
                string title = verb;
                if (quote.count > 1)
                    title += roster ? $"<size=76%> ×{quote.count}</size>" : $" ×{quote.count}";
                label.text=title+"\n"+price.ToString("N0")+"<size=76%>コイン</size>";
            }
        }

        void LayoutPortraitMatch(bool tacticVisible)
        {
            // ApplyScale restores the general text floor, which is too large for the narrow buttons.
            foreach(var label in actionLabels)label.fontSizeMin=10;
            UiFactory.Place(header.transform.parent,.012f,.825f,.988f,.995f);
            UiFactory.Place(scoreCoin,.044f,.625f,.152f,.925f);
            UiFactory.Place(header.transform,.165f,.565f,.625f,.955f);
            UiFactory.Place(metrics.transform,.626f,.56f,.958f,.965f);
            UiFactory.Place(stageInfo.transform,.055f,.890f,.95f,.922f);
            UiFactory.Place(leagueProgressTrack,.058f,.835f,.471f,.846f);
            // Keep the existing field anchors while the sheet covers the match controls.
            // The space for the tactic button is included from the start, so unlocking it does not shrink the field.
            if (!portraitShopOpen) UiFactory.Place(fieldFrame,0,.246f,1,.825f);
            // Notices overlay the stands and the empty turf above the top lane, so the field never resizes.
            UiFactory.Place(guidancePanel.transform,.018f,.742f,.982f,.824f);
            if (tacticVisible)
            {
                UiFactory.Place(tacticButton.transform,.033f,.196f,.967f,.242f);
                UiFactory.Place(quickHire.transform,.033f,.124f,.967f,.191f);
            }
            else
            {
                UiFactory.Place(quickHire.transform,.033f,.128f,.967f,.238f);
            }
            UiFactory.Place(openTeamShop.transform,.018f,.035f,.252f,.119f);
            UiFactory.Place(cheerButton.transform,.26f,.035f,.498f,.119f);
            UiFactory.Place(boostButton.transform,.506f,.035f,.744f,.119f);
            UiFactory.Place(pauseButton.transform,.752f,.035f,.982f,.119f);
            UiFactory.Place(saveStatus.transform,.035f,.002f,.963f,.036f);
            if (!portraitShopOpen) return;

            UiFactory.Place(phoneShopSheet,.008f,0,.992f,.573f);
            bool quantities = selectedTab != 2;
            float listTop = quantities ? .745f : .86f;
            UiFactory.Place(phonePurchaseBar,.023f,listTop+.01f,.977f,.976f);
            for (int i=0; i<3; i++)
            {
                float left = i*.25f;
                UiFactory.Place(tabButtons[i].transform,left,quantities ? .51f : 0,left+.24f,1);
                amountButtons[i].gameObject.SetActive(quantities);
                float amountLeft=.37f+i*.205f;
                UiFactory.Place(amountButtons[i].transform,amountLeft,.025f,amountLeft+.19f,.405f);
            }
            UiFactory.Place(closeTeamShop.transform,.773f,.882f,.964f,.966f);
            LayoutPhoneShopPages(.018f,.018f,.982f,listTop);
            AnimatePhoneShop();
        }

        void LayoutLandscapeMatch(bool tacticVisible)
        {
            UiFactory.Place(header.transform.parent,.01f,.90f,.99f,.995f);
            UiFactory.Place(scoreCoin,.01f,.20f,.035f,.80f);
            UiFactory.Place(header.transform,.045f,0,.56f,1);
            UiFactory.Place(metrics.transform,.56f,0,.99f,1);
            UiFactory.Place(stageInfo.transform,.015f,.78f,.545f,.895f);
            UiFactory.Place(fieldFrame,.012f,.21f,.548f,.775f);
            UiFactory.Place(saveStatus.transform,.012f,0,.55f,.07f);
            if (tacticVisible)
            {
                UiFactory.Place(cheerButton.transform,.015f,.075f,.165f,.203f);
                UiFactory.Place(boostButton.transform,.172f,.075f,.315f,.203f);
                UiFactory.Place(tacticButton.transform,.322f,.075f,.442f,.203f);
                UiFactory.Place(pauseButton.transform,.449f,.075f,.546f,.203f);
            }
            else
            {
                UiFactory.Place(cheerButton.transform,.015f,.075f,.210f,.203f);
                UiFactory.Place(boostButton.transform,.218f,.075f,.390f,.203f);
                UiFactory.Place(pauseButton.transform,.398f,.075f,.546f,.203f);
            }
            UiFactory.Place(phonePurchaseBar,.56f,.664f,.988f,.895f);
            for (int i=0; i<3; i++)
            {
                float left = i/3f, right = (i+1)/3f-.006f;
                UiFactory.Place(tabButtons[i].transform,left,.52f,right,1);
                amountButtons[i].gameObject.SetActive(selectedTab != 2);
                UiFactory.Place(amountButtons[i].transform,left,0,right,.48f);
            }
            const float listTop = .49f;
            LayoutPhoneShopPages(.56f,.015f,.988f,listTop);
            UiFactory.Place(guidancePanel.transform,.56f,listTop+.003f,.988f,.66f);
        }

        void LayoutPhoneShopPages(float left, float bottom, float right, float top)
        {
            UiFactory.Place(teamPage.transform,left,bottom,right,top);
            UiFactory.Place(equipmentPage.transform,left,bottom,right,top);
            UiFactory.Place(leaguePage.transform,left,bottom,right,top);
        }

        void RefreshPhoneRoster()
        {
            var state=Session.State;
            for(int i=0;i<phoneRoleInfo.Length;i++)
            {
                var role=Simulation.Config.roles[i];
                string name=$"<b>{role.name}</b> ›";
                if(!state.roleUnlocked[i])
                {
                    phoneRoleInfo[i].text=name;
                    continue;
                }
                int count=role.freeCount+state.paidHires[i];
                string detail=ReceiptVisible(i)
                    ? $"<color=#70EEB7>✓ {shopReceipt}</color>"
                    : "<color=#BDD4E1>"+NextMilestoneLine("roleCount",role.id,true)+"</color>";
                phoneRoleInfo[i].text=$"{name}\n<size=82%>{count}人　Lv{state.levels[i]}</size>\n<size=70%>{detail}</size>";
            }
        }

        void RefreshPhoneMatch()
        {
            if(portraitShopOpen && selectedTab==0)RefreshPhoneRoster();
            var state = Session.State;
            var league = Simulation.Config.leagues[state.currentLeague-1];
            var progress = state.leagues[state.currentLeague-1];
            header.text = MoneyText.Compact(state.coins)+" <size=52%>コイン</size>";
            metrics.text = MoneyText.Rate(Simulation.Recent.CoinsPerSecond)+" コイン/秒\n"+Simulation.Recent.TouchdownsPerMinute+" TD/分";
            int maxLeague = Math.Min(Simulation.Config.availableLeagues, Simulation.Config.leagues.Length);
            string nextLeague=state.currentLeague<maxLeague
                ? (state.highestLeague>state.currentLeague ? $"L{state.currentLeague+1}へ移動可" : $"→ L{state.currentLeague+1}")
                : (state.champion ? "優勝" : "優勝まで");
            stageInfo.text = $"<color=#F9CA65>L{state.currentLeague}</color>　{league.name}　<size=78%><color=#BDD4E1>{nextLeague}</color></size>"
                + (state.seasonRule == SeasonRules.None ? "" : $"　<size=78%><color=#FF9C7A>{SeasonRules.Name(state.seasonRule)} 目標L{SeasonRules.GoalLeague(state.seasonRule,SeasonRules.ActiveLevel(state,state.seasonRule))}</color></size>");
            long requiredTD = Session.RequiredTD(state.currentLeague);
            long requiredCoins = Session.RequiredCoins(state.currentLeague);
            tdGoalText.text = $"TD　<b>{MoneyText.Compact(progress.td)} / {MoneyText.Compact(requiredTD)}</b>";
            incomeGoalText.text = $"収益　<b>{MoneyText.Compact(progress.earnedCoins)} / {MoneyText.Compact(requiredCoins)}</b>";
            leagueProgressFill.anchorMax = new Vector2(Mathf.Clamp01((float)progress.td/requiredTD),1);
            incomeProgressFill.anchorMax = new Vector2(Mathf.Clamp01((float)progress.earnedCoins/requiredCoins),1);

            var quote = Session.Economy.Quote(state,PurchaseKind.Hire,0,PurchaseAmount.One);
            int runners=Simulation.Config.roles[0].freeCount+state.paidHires[0];
            quickHireTitle.text=quote.reason==PurchaseReason.Limit || quote.reason==PurchaseReason.Banned ? $"走者\n<size=74%>{runners}人</size>" :
                $"走者を増員\n<size=74%>{runners}人 → {runners+1}人</size>";
            quickHire.interactable = quickHireTick != Simulation.Tick && !Blocked && !ProgressionModalOpen && quote.reason == PurchaseReason.Available;
            if (quote.reason == PurchaseReason.Limit)
                quickHireText.text = "人数上限";
            else if (quote.reason == PurchaseReason.Banned)
                quickHireText.text = "縛り中";
            else if (quote.reason == PurchaseReason.Available)
                quickHireText.text = $"{quote.cost:N0}";
            else if (quote.reason == PurchaseReason.Insufficient)
                quickHireText.text = $"{quote.nextCost:N0}\n<size=69%>あと {quote.nextCost-state.coins:N0}</size>";
            else quickHireText.text = "未解放";
        }
    }
}
