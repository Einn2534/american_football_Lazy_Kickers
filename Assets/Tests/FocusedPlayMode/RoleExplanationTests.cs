using System.Collections;
using System.Collections.Generic;
using LazyKickers.Core;
using LazyKickers.Simulation;
using LazyKickers.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LazyKickers.Tests
{
    public sealed class RoleExplanationTests
    {
        GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(owner!=null)Object.Destroy(owner);
            var canvas=Object.FindAnyObjectByType<UiNavigation>();if(canvas!=null)Object.Destroy(canvas.gameObject);
            if(EventSystem.current!=null)Object.Destroy(EventSystem.current.gameObject);
            yield return null;
        }
        [UnityTest] public IEnumerator FocusingAndClosingEachRoleKeepsThePurchaseGridAndFocusUsable()
        {
            var state=new GameState{tutorialAllSkipped=true};state.settings.masterVolume=0;
            var session=new GameSession(GameConfig.Load(),state);
            owner=new GameObject("Role explanation interaction test");owner.AddComponent<GamePresentation>().Initialize(GameConfig.Load(),session);
            yield return null;Canvas.ForceUpdateCanvases();
            var grid=GameObject.Find("TeamScroll").GetComponentInChildren<GridLayoutGroup>();
            float initialHeight=grid.cellSize.y;
            for(int role=0;role<4;role++)
            {
                var info=GameObject.Find("RoleInfo"+role);
                EventSystem.current.SetSelectedGameObject(info);
                yield return null;yield return null;
                var back=GameObject.Find("CloseRoleDetails").GetComponent<Button>();
                Assert.That(EventSystem.current.currentSelectedGameObject,Is.EqualTo(back.gameObject),"Opening from focus must transfer focus after the selection event");
                Assert.That(info.GetComponent<Outline>().enabled,Is.False,"Hiding a selected control must clear its focus outline");
                back.onClick.Invoke();yield return null;Canvas.ForceUpdateCanvases();
                Assert.That(GameObject.Find("TeamScroll"),Is.Not.Null,"Returning must restore the purchase list");
                Assert.That(grid.cellSize.y,Is.EqualTo(initialHeight),"Explanations must not enlarge every purchase card");
                Assert.That(EventSystem.current.currentSelectedGameObject,Is.EqualTo(info),"Returning must not re-open the explanation");
                Assert.That(info.GetComponent<Outline>().enabled,Is.True);
                Assert.That(back.GetComponent<Outline>().enabled,Is.False,"The hidden Back button must clear its focus outline");
                var scroll=info.GetComponentInParent<ScrollRect>();var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,info.transform);
                Assert.That(bounds.min.y,Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin-2));
                Assert.That(bounds.max.y,Is.LessThanOrEqualTo(scroll.viewport.rect.yMax+2));
                // Submitting the returned button is the actual Enter path, not another focus change.
                ExecuteEvents.Execute(info,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
                yield return null;
                GameObject.Find("CloseRoleDetails").GetComponent<Button>().onClick.Invoke();yield return null;
            }
            Assert.That(state.coins,Is.Zero);Assert.That(state.paidHires,Is.EqualTo(new[]{0,0,0,0}));
        }
#if UNITY_EDITOR
        [UnityTest] public IEnumerator ReturningFromAClubAdClosesThePersistedZeroSettlementOnlyForThatAbsence()
        {
            var directory=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),"LazyKickersFocusedTests",System.Guid.NewGuid().ToString("N")));
            try
            {
                var config=GameConfig.Load();
                using(var store=new LazyKickers.Save.SaveStore(directory.FullName,config))
                {
                    store.Load();
                    var state=new GameState{coins=20,lifetimeIncome=20,tutorialAllSkipped=true};
                    Assert.That(store.NewProfile(state),Is.EqualTo(LazyKickers.Save.WriteStatus.Saved));
                    var now=System.DateTime.UtcNow;
                    var game=new GameSession(config,store.ReadCommittedState(),store,()=>now);
                    owner=new GameObject("Club shop activity return test");
                    var view=owner.AddComponent<GamePresentation>();view.UtcNowProvider=()=>now;
                    view.Initialize(config,game,true);
                    yield return WaitForPhoneLayout();
                    view.SetPaused(true);Tap("OpenClubStore");
                    var mobile=typeof(GamePresentation).GetMethod("HandleMobilePause",
                        System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                    void Pause(bool leaving,bool withAd)=>mobile.Invoke(view,new object[]{leaving,withAd});

                    Pause(true,true);Assert.That(game.IsInBackground,Is.True);
                    now=now.AddMinutes(2);Pause(false,false);
                    yield return WaitForPhoneLayout();
                    Assert.That(game.OfflineActive,Is.False);Assert.That(game.Paused,Is.True);
                    Assert.That(GameObject.Find("OfflinePanel"),Is.Null);
                    Assert.That(GameObject.Find("ClubStorePanel"),Is.Not.Null);
                    var saved=store.ReadCommittedState();
                    Assert.That(saved.offline.claimSequence,Is.EqualTo(1));
                    Assert.That(saved.coins,Is.EqualTo(20));Assert.That(saved.lastSessionState,Is.EqualTo("paused"));
                    Assert.That(game.ReceiveClubReward(saved.seasonId,System.Guid.NewGuid().ToString("N"),10),
                        Is.EqualTo(LazyKickers.Save.WriteStatus.Saved));
                    Assert.That(store.ReadCommittedState().coins,Is.EqualTo(30));

                    // Going home from the same shop without an external ad still presents the ordinary receipt.
                    Pause(true,false);now=now.AddMinutes(2);Pause(false,false);
                    yield return WaitForPhoneLayout();
                    Assert.That(game.OfflineResultReady,Is.True);
                    Assert.That(GameObject.Find("OfflinePanel"),Is.Not.Null);
                }
            }
            finally
            {
                if(owner!=null)owner.SetActive(false);
                foreach(var file in directory.GetFiles())file.Delete();
                directory.Delete();
            }
        }
        [UnityTest] public IEnumerator UnavailableClubStoreReturnsToPausedGameWithoutGrantingCoins()
        {
            var config=GameConfig.Load();var state=new GameState{tutorialAllSkipped=true};
            var game=new GameSession(config,state);
            owner=new GameObject("Unavailable club store test");
            var presentation=owner.AddComponent<GamePresentation>();presentation.Initialize(config,game,true);
            yield return null;
            presentation.SetPaused(true);
            long original=state.coins;
            Tap("OpenClubStore");
            Assert.That(GameObject.Find("ClubStorePanel"),Is.Not.Null);
            Assert.That(VisibleButton("WatchClubAd").interactable,Is.False);
            Assert.That(VisibleButton("BuyClubColors").interactable,Is.False);
            Tap("RestoreClubColors");
            Assert.That(VisibleButton("BuyClubColors").interactable,Is.False);
            Tap("CloseClubStore");
            Assert.That(GameObject.Find("ClubStorePanel"),Is.Null);
            Assert.That(GameObject.Find("OpenClubStore"),Is.Not.Null);
            Assert.That(game.Paused,Is.True);Assert.That(state.coins,Is.EqualTo(original));
        }

        [UnityTest] public IEnumerator VerifiedOwnershipResponseChangesTheRenderedFieldAndPersistsOnlyTheCosmetic()
        {
            // Feed the bridge's already-verified response in the Editor. This test never opens billing.
            var type=typeof(GamePresentation).Assembly.GetType("LazyKickers.UI.ClubStore",true);
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            object store=type.GetField("Shared",flags).GetValue(null);
            var instance=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var callback=type.GetMethod("ReadEvent",instance);
            var owned=type.GetProperty("OwnsColors");var night=type.GetProperty("NightColors");
            object Reload()=>System.Activator.CreateInstance(type,instance,null,new object[]{"clubReward"},null);
            const string ownedKey="clubColors.playOwned",themeKey="clubColors.night";
            bool originalOwned=(bool)owned.GetValue(store),hadOwned=PlayerPrefs.HasKey(ownedKey),hadTheme=PlayerPrefs.HasKey(themeKey);
            int priorOwned=PlayerPrefs.GetInt(ownedKey),priorTheme=PlayerPrefs.GetInt(themeKey);
            try
            {
                PlayerPrefs.DeleteKey(themeKey);
                callback.Invoke(store,new object[]{"owned|0"});
                var state=new GameState{coins=60,lifetimeIncome=70,lifetimeTD=7,seasonTD=7,seasonIncome=70,tutorialAllSkipped=true};
                state.leagues[0].td=7;state.leagues[0].earnedCoins=70;state.roleTD[0]=state.seasonRoleTD[0]=7;
                var game=CreatePortraitSession(GameConfig.Load(),state);
                yield return WaitForPhoneLayout();
                var field=GameObject.Find("Field").GetComponent<FieldGraphic>();
                var markings=field.transform.Find("NightEndZones").gameObject;
                var standard=field.canvasRenderer.GetMesh().colors32[0];
                Assert.That(markings.activeInHierarchy,Is.False);
                Tap("Pause");Tap("OpenClubStore");
                Assert.That(VisibleButton("BuyClubColors").IsInteractable(),Is.False);
                callback.Invoke(store,new object[]{"owned|1"});
                yield return WaitForPhoneLayout();
                Assert.That(VisibleButton("BuyClubColors").GetComponentInChildren<TextMeshProUGUI>().text,Does.Contain("通常"));
                Assert.That(markings.activeInHierarchy,Is.True);
                foreach(Transform zone in markings.transform)
                {
                    var blue=zone.GetComponent<Image>().color;var gold=zone.Find("GoldLine").GetComponent<Image>().color;
                    Assert.That(blue.b,Is.GreaterThan(blue.r));Assert.That(gold.r,Is.GreaterThan(gold.b));
                }
                Assert.That(field.canvasRenderer.GetMesh().colors32[0],Is.Not.EqualTo(standard));
                Assert.That((bool)night.GetValue(Reload()),Is.True);
                Tap("BuyClubColors");Tap("CloseClubStore");Tap("Resume");
                yield return WaitForPhoneLayout();
                Assert.That(markings.activeInHierarchy,Is.False);
                Assert.That(field.canvasRenderer.GetMesh().colors32[0],Is.EqualTo(standard));
                object restored=Reload();
                Assert.That((bool)owned.GetValue(restored),Is.True);
                Assert.That((bool)night.GetValue(restored),Is.False);
                Assert.That(game.State.coins,Is.EqualTo(60));Assert.That(game.State.lifetimeTD,Is.EqualTo(7));
                Assert.That(game.State.leagues[0].earnedCoins,Is.EqualTo(70));
            }
            finally
            {
                callback.Invoke(store,new object[]{originalOwned?"owned|1":"owned|0"});
                if(hadOwned)PlayerPrefs.SetInt(ownedKey,priorOwned);else PlayerPrefs.DeleteKey(ownedKey);
                if(hadTheme)PlayerPrefs.SetInt(themeKey,priorTheme);else PlayerPrefs.DeleteKey(themeKey);
                PlayerPrefs.Save();
            }
        }
#endif

        [UnityTest] public IEnumerator GuidanceKeepsTheFieldAndPurchaseViewportSeparate()
        {
            var state=new GameState();state.settings.masterVolume=0;state.settings.uiScale=150;
            var session=new GameSession(GameConfig.Load(),state);
            owner=new GameObject("Guidance layout test");owner.AddComponent<GamePresentation>().Initialize(GameConfig.Load(),session);
            yield return null;Canvas.ForceUpdateCanvases();
            var guide=GameObject.Find("Guidance").GetComponent<RectTransform>();
            var field=GameObject.Find("FieldArea").GetComponent<RectTransform>();
            var purchase=GameObject.Find("TeamPage").GetComponent<RectTransform>();
            var cards=GameObject.Find("TeamScroll").GetComponentInChildren<GridLayoutGroup>();
            Assert.That(guide.anchorMax.y,Is.LessThan(field.anchorMin.y));
            Assert.That(guide.anchorMin.y,Is.GreaterThan(purchase.anchorMax.y));
            var purchaseButton=GameObject.Find("Hire0").GetComponent<RectTransform>();
            Assert.That(purchaseButton.rect.height,Is.LessThan(purchase.rect.height),"A purchase control must fit within the guided scroll viewport");
            float cardHeight=cards.cellSize.y;
            float guidedHeight=purchase.rect.height;
            // Model the saved tutorial preference in this store-less layout test.
            state.tutorialAllSkipped=true;
            yield return new WaitForSecondsRealtime(.25f);Canvas.ForceUpdateCanvases();
            Assert.That(guide.gameObject.activeSelf,Is.True);
            Assert.That(guide.GetComponentInChildren<TextMeshProUGUI>().text,Is.Empty);
            Assert.That(purchase.rect.height,Is.EqualTo(guidedHeight));
            Assert.That(cards.cellSize.y,Is.EqualTo(cardHeight),"Showing a notice must not resize the price labels");
        }

        GameSession CreatePortraitSession(GameConfig config, GameState state)
        {
            state.settings.masterVolume=0;
            state.settings.uiScale=150;
            var session=new GameSession(config,state);
            owner=new GameObject("Portrait shop test");
            owner.AddComponent<GamePresentation>().Initialize(config,session,true);
            var safe=GameObject.Find("SafeArea").GetComponent<RectTransform>();
            safe.GetComponentInParent<UiNavigation>().SetSafeArea(null);
            safe.anchorMin=safe.anchorMax=new Vector2(.5f,.5f);
            safe.sizeDelta=new Vector2(480,1000);
            return session;
        }

        static IEnumerator WaitForPhoneLayout()
        {
            yield return new WaitForSecondsRealtime(.3f);
            Canvas.ForceUpdateCanvases();
        }

        static Button VisibleButton(string name)
        {
            var control=GameObject.Find(name);
            Assert.That(control,Is.Not.Null,name+" must be visible");
            return control.GetComponent<Button>();
        }

        static void Tap(string name)
        {
            var button=VisibleButton(name);
            Assert.That(button.IsInteractable(),Is.True,name+" must accept a tap");
            ExecuteEvents.Execute(button.gameObject,new PointerEventData(EventSystem.current){pointerId=0},ExecuteEvents.pointerClickHandler);
        }

        static void PlayUntilCoins(GameSession session,long amount)
        {
            for(int tick=0;tick<6000 && session.State.coins<amount;tick++)session.Step();
            Assert.That(session.State.coins,Is.GreaterThanOrEqualTo(amount),"The target must be reachable through ordinary scoring.");
        }

        [UnityTest] public IEnumerator FirstSupplyFallsBeforeTheRunnerDisplaysAHeldBall()
        {
            var session = CreatePortraitSession(GameConfig.Load(), new GameState());
            yield return WaitForPhoneLayout();
            owner.GetComponent<GamePresentation>().enabled = false;
            var field = Object.FindAnyObjectByType<FieldGraphic>();
            var flying = field.transform.Find("Footballs").GetComponent<CanvasRenderer>();
            var holding = field.transform.Find("Actors0Holding").GetComponent<CanvasRenderer>();
            var sim = session.Simulation;
            void Render()
            {
                field.Interpolation = 0;
                field.SetVerticesDirty();
                Canvas.ForceUpdateCanvases();
            }
            int Count(CanvasRenderer layer) => layer.GetMesh() == null ? 0 : layer.GetMesh().vertexCount;
            while (sim.Tick < 40) session.Step();
            Render();
            Assert.That(Count(flying), Is.EqualTo(4));
            Assert.That(Count(holding), Is.Zero);
            float startY = flying.GetMesh().bounds.center.y;
            for (int i = 0; i < 14; i++) session.Step();
            Render();
            Assert.That(flying.GetMesh().bounds.center.y, Is.LessThan(startY - 80));
            Assert.That(Count(holding), Is.Zero);
            for (int i = 0; i < 3; i++) session.Step();
            Render();
            Assert.That(Count(flying), Is.Zero);
            Assert.That(Count(holding), Is.EqualTo(4));
        }

        [UnityTest] public IEnumerator EmptyLeagueNoticeAndDismissalKeepPortraitControlsInPlace()
        {
            var config = GameConfig.Load();
            var state = new GameState { tutorialAllSkipped = true };
            for (int i = 0; i < state.achievements.Length; i++) state.achievements[i] = true;
            var session = CreatePortraitSession(config, state);
            yield return WaitForPhoneLayout();
            var slot = GameObject.Find("Guidance").GetComponent<RectTransform>();
            var label = slot.GetComponentInChildren<TextMeshProUGUI>();
            var field = GameObject.Find("FieldArea").GetComponent<RectTransform>();
            var hire = VisibleButton("QuickHireRB").GetComponent<RectTransform>();
            var safe = GameObject.Find("SafeArea").transform;
            Bounds BoundsOf(RectTransform element) => RectTransformUtility.CalculateRelativeRectTransformBounds(safe, element);
            // Count only the panel rectangle itself; showing action buttons changes its descendants.
            var fieldRect = field.rect;
            var hireBounds = BoundsOf(hire);
            var slotRect = slot.rect;
            var fieldOrigin = field.position;
            Assert.That(label.text, Is.Empty);
            Assert.That(GameObject.Find("CloseGuidance"), Is.Null);
            state.leagues[0].td = config.leagues[0].requiredTD;
            state.leagues[0].earnedCoins = config.leagues[0].requiredCoins;
            session.Step();
            yield return WaitForPhoneLayout();
            Assert.That(label.text, Does.Contain("解放"));
            Assert.That(label.text, Does.Contain("リーグ"));
            label.ForceMeshUpdate();
            Assert.That(label.isTextOverflowing, Is.False,
                $"Notice has {label.textInfo.lineCount} lines at {label.fontSize} in {label.rectTransform.rect.size}");
            var stay = VisibleButton("CloseGuidance").GetComponentInChildren<TextMeshProUGUI>();
            stay.ForceMeshUpdate();
            Assert.That(stay.textInfo.lineCount, Is.EqualTo(1), stay.text);
            Assert.That(field.position, Is.EqualTo(fieldOrigin));
            Assert.That(field.rect, Is.EqualTo(fieldRect));
            Assert.That(slot.rect, Is.EqualTo(slotRect));
            Assert.That(BoundsOf(hire), Is.EqualTo(hireBounds));
            Tap("CloseGuidance");
            yield return WaitForPhoneLayout();
            Assert.That(label.text, Is.Empty);
            Assert.That(GameObject.Find("GuidanceAction"), Is.Null);
            Assert.That(field.position, Is.EqualTo(fieldOrigin));
            Assert.That(field.rect, Is.EqualTo(fieldRect));
            Assert.That(slot.rect, Is.EqualTo(slotRect));
            Assert.That(BoundsOf(hire), Is.EqualTo(hireBounds));
        }

        [UnityTest] public IEnumerator UnchangedDisabledButtonsKeepTheirTintAcrossMatchRefreshes()
        {
            var config=GameConfig.Load();
            var state=new GameState{tutorialAllSkipped=true};
            var session=CreatePortraitSession(config,state);
            yield return WaitForPhoneLayout();
            var hire=VisibleButton("QuickHireRB");
            var cheer=VisibleButton("Cheer");
            Tap("Cheer");
            owner.SendMessage("Refresh");
            Assert.That(state.coins,Is.Zero);
            Assert.That(state.cheerCooldownRemaining,Is.GreaterThan(0));

            // With a zero-duration tween any ColorTint transition immediately overwrites this marker,
            // even if an enable/disable pair leaves the button's final interactable value unchanged.
            Color marker=Color.magenta;
            foreach(var button in new[]{hire,cheer})
            {
                Assert.That(button.transition,Is.EqualTo(Selectable.Transition.ColorTint));
                Assert.That(button.IsInteractable(),Is.False);
                var colors=button.colors;colors.fadeDuration=0;button.colors=colors;
                button.targetGraphic.canvasRenderer.SetColor(marker);
            }
            for(int i=0;i<3;i++)owner.SendMessage("Refresh");
            Assert.That(hire.targetGraphic.canvasRenderer.GetColor(),Is.EqualTo(marker),"Unaffordable hire restarted its tint");
            Assert.That(cheer.targetGraphic.canvasRenderer.GetColor(),Is.EqualTo(marker),"Cheer on cooldown restarted its tint");

            PlayUntilCoins(session,config.roles[0].prices[0]);
            for(int i=0;i<600 && state.cheerCooldownRemaining>1e-9;i++)session.Step();
            owner.SendMessage("Refresh");
            Assert.That(hire.IsInteractable() && cheer.IsInteractable(),Is.True);
            Assert.That(hire.targetGraphic.canvasRenderer.GetColor(),Is.Not.EqualTo(marker));
            Assert.That(cheer.targetGraphic.canvasRenderer.GetColor(),Is.Not.EqualTo(marker));
            Tap("Pause");
            Assert.That(hire.IsInteractable() || cheer.IsInteractable(),Is.False);
            Tap("Resume");
            Assert.That(session.Paused,Is.False);
            Tap("QuickHireRB");session.Step();
            Assert.That(state.paidHires[0],Is.EqualTo(1));
            Tap("Cheer");
            Assert.That(state.cheerCooldownRemaining,Is.GreaterThan(0));
        }

        [UnityTest] public IEnumerator FirstScorePaysForASecondRunnerAndGuidesTheNextUpgrade()
        {
            var config=GameConfig.Load();
            var state=new GameState();
            var session=CreatePortraitSession(config,state);
            yield return WaitForPhoneLayout();
            var guidance=GameObject.Find("Guidance").GetComponentInChildren<TextMeshProUGUI>();
            Assert.That(guidance.text,Does.Contain("右端"));
            Assert.That(VisibleButton("QuickHireRB").interactable,Is.False);

            // Start cheering shortly before the first score. The guide must use the amount actually credited.
            while(session.Simulation.Seconds<8.5)session.Step();
            Tap("Cheer");
            PlayUntilCoins(session,1);
            long credited=state.coins;
            Assert.That(credited,Is.GreaterThan(config.rules.baseReward));
            yield return WaitForPhoneLayout();
            Assert.That(guidance.text,Does.Contain("＋"+credited+"コイン"));
            long price=config.roles[0].prices[0];
            Assert.That(guidance.text,Does.Not.Contain(price+"コイン"));
            var hirePrice=VisibleButton("QuickHireRB").GetComponentInChildren<TextMeshProUGUI>();
            Assert.That(hirePrice.text, Does.Contain(price.ToString()));
            Assert.That(hirePrice.text, Does.Contain("あと "+(price-state.coins)));

            PlayUntilCoins(session,price);
            yield return WaitForPhoneLayout();
            var labels=VisibleButton("QuickHireRB").GetComponentsInChildren<TextMeshProUGUI>();
            Assert.That(System.Array.Exists(labels,label=>label.text.Contains("1人 → 2人")),Is.True);
            Tap("QuickHireRB");
            session.Step();
            yield return WaitForPhoneLayout();
            Assert.That(session.Simulation.AgentCount,Is.EqualTo(2));
            Assert.That(guidance.text, Does.Contain("同時にボールを運べます"));
            Tap("GuidanceAction");
            Assert.That(GameObject.Find("EquipmentPage"),Is.Not.Null);
            PlayUntilCoins(session,config.upgrades[5].prices[0]);
            yield return WaitForPhoneLayout();
            Tap("Upgrade5");
            session.Step();
            yield return WaitForPhoneLayout();
            Assert.That(state.levels[5],Is.EqualTo(1));
            var reward=GameObject.Find("Equipment5").GetComponentInChildren<TextMeshProUGUI>();
            Assert.That(reward.text,Does.Contain("✓ 10 → 11 コイン/TD"));
            Assert.That(reward.text,Does.Contain("11 → 12 コイン/TD"));
            reward.ForceMeshUpdate();
            Assert.That(reward.isTextOverflowing,Is.False,reward.text);
            long nextWallet=state.coins;
            PlayUntilCoins(session,nextWallet+1);
            Assert.That(state.coins-nextWallet,Is.EqualTo(11));
        }

        [UnityTest] public IEnumerator PortraitStartsOnTheFieldAndItsShopCanBuyTenRunningBacks()
        {
            var config=GameConfig.Load();
            var state=new GameState{coins=100000,lifetimeIncome=100000};
            var session=CreatePortraitSession(config,state);
            yield return WaitForPhoneLayout();

            Assert.That(GameObject.Find("PhoneShopSheet"),Is.Null);
            Assert.That(GameObject.Find("Hire0"),Is.Null);
            var quickFace=VisibleButton("QuickHireRB").image;
            Assert.That(quickFace.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.PrimaryButton)));
            Assert.That(quickFace.type,Is.EqualTo(Image.Type.Sliced));
            var teamIcon=VisibleButton("OpenTeamShop").transform.Find("TeamIcon").GetComponent<Image>();
            Assert.That(teamIcon.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.Team)));
            Assert.That(teamIcon.raycastTarget,Is.False,"The team icon must let the underlying button receive taps");
            var field=GameObject.Find("FieldArea").GetComponent<RectTransform>();
            var safe=GameObject.Find("SafeArea").GetComponent<RectTransform>();
            Assert.That(field.rect.height / safe.rect.height,Is.GreaterThanOrEqualTo(.48f),"The match should occupy at least about half of the portrait screen, even with guidance visible.");
            foreach(var label in GameObject.Find("Scoreboard").GetComponentsInChildren<TextMeshProUGUI>())
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing,Is.False,label.text);
            }

            Tap("OpenTeamShop");
            Assert.That(GameObject.Find("PhoneShopSheet").GetComponent<Image>().sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.ScorePanel)));
            Assert.That(VisibleButton("TeamTab").image.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.PrimaryButton)));
            Tap("EquipmentTab");
            Assert.That(GameObject.Find("EquipmentPage"),Is.Not.Null);
            Assert.That(GameObject.Find("PurchaseFeedback"), Is.Null);
            Assert.That(VisibleButton("BuyTen").GetComponentInChildren<TextMeshProUGUI>().text, Is.EqualTo("×10"));
            var viewport=VisibleButton("Upgrade5").GetComponentInParent<ScrollRect>().viewport;
            var buttonBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,VisibleButton("Upgrade5").transform);
            Assert.That(buttonBounds.min.y,Is.GreaterThanOrEqualTo(viewport.rect.yMin-1),"TD reward must be reachable without scrolling.");
            Assert.That(VisibleButton("EquipmentTab").image.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.PrimaryButton)));
            Assert.That(VisibleButton("TeamTab").image.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.SecondaryButton)));
            Tap("LeagueTab");
            Assert.That(GameObject.Find("LeaguePage"),Is.Not.Null);
            Tap("TeamTab");
            Tap("BuyTen");
            Tap("Hire0");
            long wallet=state.coins;
            long total=0;
            for(int i=0;i<10;i++)total+=config.roles[0].prices[i];
            session.Step();
            Assert.That(state.paidHires[0],Is.EqualTo(10));
            Assert.That(state.coins,Is.EqualTo(wallet-total));
            Tap("CloseTeamShop");
            Assert.That(GameObject.Find("PhoneShopSheet"),Is.Null);
            Assert.That(VisibleButton("QuickHireRB").IsInteractable(),Is.True);
            Assert.That(quickFace.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.PrimaryButton)));
        }

        [UnityTest] public IEnumerator FirstLeaguePrestigeIsPreviewedCancelableAndCommittedOnce()
        {
            var directory=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),"LazyKickersFocusedTests",System.Guid.NewGuid().ToString("N")));
            try
            {
                var config=GameConfig.Load();
                using(var store=new LazyKickers.Save.SaveStore(directory.FullName,config))
                {
                    store.Load();
                    var state=new GameState { lifetimeTD=10, lifetimeIncome=100, coins=70 };
                    state.paidHires[0]=1;
                    state.settings.masterVolume=0;
                    Assert.That(store.NewProfile(state),Is.EqualTo(LazyKickers.Save.WriteStatus.Saved));
                    var session=new GameSession(config,store.ReadCommittedState(),store);
                    owner=new GameObject("First league prestige");
                    owner.AddComponent<GamePresentation>().Initialize(config,session,true);
                    var safe=GameObject.Find("SafeArea").GetComponent<RectTransform>();
                    safe.GetComponentInParent<UiNavigation>().SetSafeArea(null);
                    safe.anchorMin=safe.anchorMax=new Vector2(.5f,.5f);
                    safe.sizeDelta=new Vector2(480,1000);
                    yield return WaitForPhoneLayout();
                    Tap("Pause");
                    Tap("MenuPrestige");
                    Tap("IncreaseBenefit0");
                    Tap("IncreaseBenefit1");
                    Assert.That(VisibleButton("IncreaseBenefit2").interactable,Is.False);
                    Tap("DecreaseBenefit1");
                    Tap("IncreaseBenefit2");
                    Assert.That(GameObject.Find("ConfirmPrestige"),Is.Null);
                    Tap("ReviewPrestige");
                    Assert.That(EventSystem.current.currentSelectedGameObject.name,Is.EqualTo("CancelPrestige"));
                    Tap("CancelPrestige");
                    Tap("CancelPrestige");
                    Assert.That(session.Paused,Is.True);
                    Assert.That(store.ReadCommittedState().coins,Is.EqualTo(70));
                    Tap("MenuPrestige");
                    Assert.That(VisibleButton("DecreaseBenefit0").interactable,Is.False);
                    Tap("IncreaseBenefit0");
                    Tap("IncreaseBenefit2");
                    Tap("ReviewPrestige");
                    Tap("ConfirmPrestige");
                    string newSeason=store.ReadCommittedState().seasonId;
                    VisibleButton("ConfirmPrestige").onClick.Invoke();
                    yield return WaitForPhoneLayout();
                    Assert.That(session.Paused,Is.False);
                    Assert.That(store.ReadCommittedState().seasonId,Is.EqualTo(newSeason));
                    Assert.That(newSeason,Is.Not.EqualTo(state.seasonId));
                    Assert.That(session.State.coins,Is.EqualTo(100));
                    Assert.That(session.Simulation.BaseTouchdownReward(0),Is.EqualTo(12));
                    Assert.That(session.Simulation.AgentCount,Is.EqualTo(1));
                    Assert.That(session.State.prestigeCount,Is.Zero);
                }
            }
            finally { directory.Delete(true); }
        }

        [UnityTest] public IEnumerator RunnerBatchPricesFitOnTheSecondLineWithBottomPadding()
        {
            var session = CreatePortraitSession(GameConfig.Load(), new GameState { coins = 20000000 });
            yield return WaitForPhoneLayout();
            Tap("OpenTeamShop");
            var safe = GameObject.Find("SafeArea").GetComponent<RectTransform>();
            var label = VisibleButton("Upgrade0").GetComponentInChildren<TextMeshProUGUI>();
            foreach (int width in new[] { 480, 720 })
            {
                safe.sizeDelta = new Vector2(width, 1280);
                yield return WaitForPhoneLayout();
                foreach (string amount in new[] { "BuyTen", "BuyMax" })
                {
                    Tap(amount);
                    Canvas.ForceUpdateCanvases();
                    label.ForceMeshUpdate();
                    Assert.That(label.textInfo.lineCount, Is.EqualTo(2), label.text);
                    if (amount == "BuyTen")
                        Assert.That(label.GetParsedText(), Is.EqualTo("走力強化 ×10\n6,333コイン"));
                    var rect = label.rectTransform.rect;
                    var ink = label.textBounds;
                    Assert.That(ink.min.x, Is.GreaterThanOrEqualTo(rect.xMin));
                    Assert.That(ink.max.x, Is.LessThanOrEqualTo(rect.xMax));
                    Assert.That(ink.min.y - rect.yMin, Is.GreaterThanOrEqualTo(8f), label.text);
                }
            }
            Tap("BuyTen");
            long wallet = session.State.coins;
            Tap("Upgrade0");
            session.Step();
            Assert.That(session.State.coins, Is.EqualTo(wallet - 6333));
            Assert.That(session.State.levels[0], Is.EqualTo(10));
        }

        [UnityTest] public IEnumerator EquipmentShowsExactPricesAcrossTheThousandBoundary()
        {
            var config = GameConfig.Load();
            var state = new GameState();
            state.levels[5] = 7;
            long price = config.upgrades[5].prices[7];
            state.coins = price - 1;
            var session = CreatePortraitSession(config, state);
            yield return WaitForPhoneLayout();
            Tap("OpenTeamShop");
            Tap("EquipmentTab");
            var button = VisibleButton("Upgrade5");
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            Assert.That(label.text, Does.Contain(price.ToString("N0")));
            Assert.That(label.text, Does.Contain("あと 1"));
            Assert.That(button.interactable, Is.False);
            state.coins = price;
            yield return WaitForPhoneLayout();
            Assert.That(button.interactable, Is.True);
            Assert.That(label.text, Does.Contain(price.ToString("N0")));
            Tap("Upgrade5");
            session.Step();
            Assert.That(state.coins, Is.Zero);
            state.coins = 100000000;
            Tap("BuyMax");
            long total = 0;
            for(int level = state.levels[5]; level < config.upgrades[5].maxLevel; level++)
                total += config.upgrades[5].prices[level];
            Assert.That(label.text, Does.Contain(total.ToString("N0")));
            label.ForceMeshUpdate();
            Assert.That(label.isTextOverflowing, Is.False, label.text);
        }

        [UnityTest] public IEnumerator QuickHireChargesTheDisplayedSinglePriceAfterTenOrMaxIsSelected()
        {
            var config=GameConfig.Load();
            var state=new GameState{coins=1000000,lifetimeIncome=1000000};
            var session=CreatePortraitSession(config,state);
            yield return WaitForPhoneLayout();

            foreach(string quantity in new[]{"BuyTen","BuyMax"})
            {
                Tap("OpenTeamShop");
                Tap("TeamTab");
                Tap(quantity);
                Tap("CloseTeamShop");
                int paid=state.paidHires[0];
                long wallet=state.coins;
                long nextPrice=config.roles[0].prices[paid];
                var quick=VisibleButton("QuickHireRB");
                Assert.That(quick.GetComponentInChildren<TextMeshProUGUI>().text,Does.Contain(nextPrice.ToString("N0")));
                Tap("QuickHireRB");
                session.Step();
                Assert.That(state.paidHires[0],Is.EqualTo(paid+1),quantity);
                Assert.That(state.coins,Is.EqualTo(wallet-nextPrice),quantity);
                yield return WaitForPhoneLayout();
            }
        }

        [UnityTest] public IEnumerator QuickHireHonorsInsufficientFundsAndTheRosterLimit()
        {
            var config=GameConfig.Load();
            long[] prices=config.roles[0].prices;
            int finalIndex=prices.Length-1;
            var state=new GameState{coins=prices[finalIndex]-1,lifetimeIncome=prices[finalIndex]*2,tutorialAllSkipped=true};
            state.paidHires[0]=finalIndex;
            var session=CreatePortraitSession(config,state);
            yield return WaitForPhoneLayout();
            var quick=VisibleButton("QuickHireRB");
            Assert.That(quick.IsInteractable(),Is.False);

            state.coins=prices[finalIndex]*2;
            yield return WaitForPhoneLayout();
            long wallet=state.coins;
            Tap("QuickHireRB");
            session.Step();
            Assert.That(state.paidHires[0],Is.EqualTo(prices.Length));
            Assert.That(state.coins,Is.EqualTo(wallet-prices[finalIndex]));
            yield return WaitForPhoneLayout();
            Assert.That(quick.IsInteractable(),Is.False,"A full roster must disable the button even with coins remaining");
        }

        [UnityTest] public IEnumerator PhoneShopLeavesTheFieldVisibleAndRespondsToTaps()
        {
            var config = GameConfig.Load();
            var state = new GameState {coins=100, lifetimeIncome=100};
            state.settings.masterVolume = 0;
            var session = new GameSession(config,state);
            owner = new GameObject("Phone shop test");
            owner.AddComponent<GamePresentation>().Initialize(config,session,true);
            var safe = GameObject.Find("SafeArea").GetComponent<RectTransform>();
            safe.GetComponentInParent<UiNavigation>().SetSafeArea(null);
            safe.anchorMin = safe.anchorMax = new Vector2(.5f,.5f);
            safe.sizeDelta = new Vector2(1500,720);
            yield return new WaitForSecondsRealtime(.3f);
            Canvas.ForceUpdateCanvases();

            var field = GameObject.Find("FieldArea").GetComponent<RectTransform>();
            var shop = GameObject.Find("TeamPage").GetComponent<RectTransform>();
            var boardFace = GameObject.Find("Scoreboard").GetComponent<Image>();
            var originalBoard = boardFace.sprite;
            var originalTab = VisibleButton("TeamTab").image.sprite;
            Assert.That(field.anchorMax.x,Is.LessThan(shop.anchorMin.x));
            var scroll = GameObject.Find("TeamScroll").GetComponent<ScrollRect>();
            Assert.That(scroll.content.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(scroll.inertia,Is.True);
            Assert.That(scroll.verticalScrollbar,Is.Null);

            var touch = new PointerEventData(EventSystem.current) {pointerId=0};
            var info = GameObject.Find("RoleInfo0");
            ExecuteEvents.Execute(info,touch,ExecuteEvents.pointerDownHandler);
            Assert.That(scroll.isActiveAndEnabled,Is.True,"Starting a swipe on the explanation must keep the shop open");
            ExecuteEvents.Execute(info,touch,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(info,touch,ExecuteEvents.pointerClickHandler);
            Assert.That(GameObject.Find("CloseRoleDetails"),Is.Not.Null);
            ExecuteEvents.Execute(GameObject.Find("CloseRoleDetails"),touch,ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(GameObject.Find("Hire0"),touch,ExecuteEvents.pointerClickHandler);
            session.Step();
            Assert.That(state.paidHires[0],Is.EqualTo(1));
            Assert.That(state.coins,Is.EqualTo(70));

            safe.sizeDelta = new Vector2(720,1500);
            yield return WaitForPhoneLayout();
            Assert.That(GameObject.Find("PhoneShopSheet"),Is.Null);
            Assert.That(boardFace.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.ScorePanel)));
            Tap("OpenTeamShop");
            Assert.That(GameObject.Find("PhoneShopSheet"),Is.Not.Null);
            safe.sizeDelta = new Vector2(1500,720);
            yield return WaitForPhoneLayout();
            Assert.That(GameObject.Find("PhoneShopSheet"),Is.Null);
            Assert.That(GameObject.Find("QuickHireRB"),Is.Null);
            Assert.That(GameObject.Find("Hire0"),Is.Not.Null);
            Assert.That(boardFace.sprite,Is.SameAs(originalBoard));
            Assert.That(VisibleButton("TeamTab").image.sprite,Is.SameAs(originalTab));
            Assert.That(field.anchorMax.x,Is.LessThan(shop.anchorMin.x));

            safe.sizeDelta = new Vector2(720,1500);
            yield return WaitForPhoneLayout();
            Assert.That(GameObject.Find("PhoneShopSheet"),Is.Null);
            Assert.That(boardFace.sprite,Is.SameAs(PhoneArt.Get(PhoneSprite.ScorePanel)));
            Tap("Pause");
            Tap("OpenSettings");
            Assert.That(GameObject.Find("CloseSettings"),Is.Not.Null);
            Assert.That(GameObject.Find("ToggleFullscreen"),Is.Null);
            Assert.That(GameObject.Find("CycleResolution"),Is.Null);
            Tap("OpenPrivacy");
            Assert.That(GameObject.Find("PrivacyScroll"),Is.Not.Null);
            Tap("CloseSettings");
            Assert.That(GameObject.Find("PrivacyScroll"),Is.Null);
            Assert.That(GameObject.Find("SettingsScroll"),Is.Not.Null);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var hits=new List<RaycastResult>();
            touch.position=RectTransformUtility.WorldToScreenPoint(null,safe.position);
            EventSystem.current.RaycastAll(touch,hits);
            Assert.That(hits,Is.Not.Empty);
            Assert.That(hits[0].gameObject.transform.IsChildOf(GameObject.Find("SettingsPanel").transform),Is.True,
                "A tap while settings is open must hit the modal before any playing-field control");
            Assert.That(state.paidHires[0],Is.EqualTo(1));
        }
    }
}
