using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        GameObject clubStorePanel,nightMarkings,clubPrivacyRow;
        Button clubBack,clubBuy,clubBuyAdFree,clubWatch,clubPrivacy;
        TextMeshProUGUI adFreeDetails,adFreeBuyCaption,adOffer,adMessage,colorDetails,storeMessage,buyCaption,watchCaption;
        long lastClubQuote=-1;
        string lastClubKey;
        bool ClubStoreOpen=>clubStorePanel!=null && clubStorePanel.activeSelf;

        void BuildClubStore(Transform parent)
        {
            // Put the night end zones beneath every player and ball.
            var markings=ui.Panel("NightEndZones",field.transform,Color.clear,Vector2.zero,Vector2.one);
            markings.SetAsFirstSibling();
            foreach(float edge in new[]{0f,.951f})
            {
                var endZone=ui.Panel("NightEndZone",markings,new Color(.10f,.17f,.39f,.76f),
                    new Vector2(edge,0),new Vector2(edge+.049f,.94f));
                ui.Panel("GoldLine",endZone,new Color(1f,.80f,.30f,.78f),
                    new Vector2(.39f,0),new Vector2(.61f,1));
            }
            nightMarkings=markings.gameObject;
            var panel=ui.Panel("ClubStorePanel",parent,Color.white,Vector2.zero,Vector2.one);
            panel.GetComponent<Image>().raycastTarget=true;
            clubStorePanel=panel.gameObject;
            ui.Label(panel,"クラブショップ",46,new Vector2(.07f,.93f),new Vector2(.93f,.995f)).fontStyle=FontStyles.Bold;

            var content=ui.ScrollContent("ClubStoreScroll",panel,new Vector2(.05f,.12f),new Vector2(.95f,.925f));

            var adFreeCard=ui.FlowCard("AdFreeBoostCard",content,220);
            adFreeDetails=ui.Label(adFreeCard,"",28,new Vector2(.04f,.48f),new Vector2(.96f,.95f));
            clubBuyAdFree=ui.Button(adFreeCard,"BuyAdFreeBoost","",new Vector2(.06f,.08f),new Vector2(.94f,.44f),()=>{
                ClubStore.Shared.Buy(ClubStore.SkuAdFree);
                RefreshClubStore();
            });
            adFreeBuyCaption=clubBuyAdFree.GetComponentInChildren<TextMeshProUGUI>();

            var colorsCard=ui.FlowCard("ClubColorsCard",content,220);
            colorDetails=ui.Label(colorsCard,"",28,new Vector2(.04f,.48f),new Vector2(.96f,.95f));
            clubBuy=ui.Button(colorsCard,"BuyClubColors","",new Vector2(.06f,.08f),new Vector2(.94f,.44f),()=>{
                var store=ClubStore.Shared;
                if(store.OwnsColors)store.ToggleTheme();else store.Buy(ClubStore.SkuColors);
                RefreshClubStore();
            });
            buyCaption=clubBuy.GetComponentInChildren<TextMeshProUGUI>();

            var adCard=ui.FlowCard("ClubAdCard",content,260);
            adOffer=ui.Label(adCard,"",28,new Vector2(.04f,.60f),new Vector2(.96f,.96f));
            clubWatch=ui.Button(adCard,"WatchClubAd","動画広告を見る",new Vector2(.06f,.30f),new Vector2(.94f,.58f),()=>{
                if(PrepareExternalAction() && !Session.Frozen && !OfflineModalOpen)ClubStore.Shared.Watch(Session);
                RefreshClubStore(true);
            });
            watchCaption=clubWatch.GetComponentInChildren<TextMeshProUGUI>();
            adMessage=ui.Label(adCard,"",22,new Vector2(.04f,.04f),new Vector2(.96f,.28f));

            var statusCard=ui.FlowCard("ClubStoreStatusCard",content,170);
            storeMessage=ui.Label(statusCard,"",22,new Vector2(.04f,.52f),new Vector2(.96f,.95f));
            ui.Button(statusCard,"RestoreClubColors","購入を復元・価格を更新",new Vector2(.06f,.08f),new Vector2(.94f,.48f),()=>{
                ClubStore.Shared.Refresh();RefreshClubStore();
            });

            var privacyCard=ui.FlowCard("ClubAdPrivacyRow",content,90);
            clubPrivacyRow=privacyCard.gameObject;
            clubPrivacy=ui.Button(privacyCard,"ClubAdPrivacy","広告のプライバシー設定",new Vector2(.04f,.08f),new Vector2(.96f,.92f),()=>{
                ClubStore.Shared.PrivacyOptions();RefreshClubStore();
            });

            clubBack=ui.Button(panel,"CloseClubStore","戻る",new Vector2(.085f,.02f),new Vector2(.915f,.105f),CloseClubStore);
            ui.StylePhoneDialog(clubStorePanel,clubBuyAdFree);
            clubStorePanel.SetActive(false);
            ClubStore.Shared.Refresh();
            ApplyClubColors();
        }
        void OpenClubStore()
        {
            if(!PrepareExternalAction() || Session.Frozen || OfflineModalOpen)return;
            pausePanel.SetActive(false);clubStorePanel.SetActive(true);
            ClubStore.Shared.Refresh();RefreshClubStore();
            ui.Navigation.RequestFocus(clubBack.gameObject);
        }
        void CloseClubStore()
        {
            ClubStore.Shared.LeaveShop();
            clubStorePanel.SetActive(false);SetPaused(true);
            ui.Navigation.RequestFocus(pausePanel.transform.Find("OpenClubStore").gameObject);
        }
        void ApplyClubColors()
        {
            bool night=ClubStore.Shared.NightColors;
            if(nightMarkings.activeSelf!=night)nightMarkings.SetActive(night);
            field.color=night?(Color)new Color32(117,136,249,255):Color.white;
        }
        void TickClubStore()
        {
            if(clubStorePanel==null)return;
            ClubStore.Shared.Poll(Session);
            ApplyClubColors();
            if(ClubStoreOpen)RefreshClubStore(false);
        }
        void RefreshClubStore(bool force=true)
        {
            var store=ClubStore.Shared;
            long quote=ClubStore.Quote(Session);
            bool coolingDown=ClubStore.ShopRewardCoolingDown(Session);
            int cooldownSeconds=(int)System.Math.Ceiling(Session.State.shopRewardCooldownRemaining);
            string key=$"{cooldownSeconds}|{store.Available}|{store.AdBusy}|{store.OwnsColors}|{store.OwnsAdFreeBoost}|{store.CanBuyColors}|{store.CanBuyAdFree}|{store.NightColors}|{store.PrivacyRequired}|{store.PriceColors}|{store.PriceAdFree}|{store.StoreStatus}|{store.AdStatus}|{store.RewardStatus}|{Session.Frozen}|{Session.OfflineActive}";
            if(!force && quote==lastClubQuote && key==lastClubKey)return;
            lastClubQuote=quote;lastClubKey=key;

            adFreeDetails.text="広告削除＋恒久2倍パック\n全広告なしで報酬を受け取り、コインとTDが常に2倍";
            adFreeBuyCaption.text=store.OwnsAdFreeBoost?"購入済み（恒久2倍・有効）":
                string.IsNullOrEmpty(store.PriceAdFree)?"価格を確認できていません":$"買い切り　{store.PriceAdFree}";
            clubBuyAdFree.interactable=store.CanBuyAdFree;

            colorDetails.text="クラブカラー「宵の芝」\n紺と金に着せ替え。試合と育成は無料";
            buyCaption.text=store.OwnsColors?(store.NightColors?"通常の芝に戻す":"宵の芝に替える"):
                string.IsNullOrEmpty(store.PriceColors)?"価格を確認できていません":$"買い切り　{store.PriceColors}";
            clubBuy.interactable=store.OwnsColors || store.CanBuyColors;

            if(watchCaption!=null)watchCaption.text=store.AdBusy?(store.OwnsAdFreeBoost?"保存中...":"準備中..."):
                coolingDown?$"次まで {cooldownSeconds/60}:{cooldownSeconds%60:00}":
                (store.OwnsAdFreeBoost?"ボーナスを受け取る":"動画広告を見る");
            adOffer.text=coolingDown
                ? $"応援ボーナス　＋{quote:N0} コイン\n試合を進めると {cooldownSeconds/60}:{cooldownSeconds%60:00} 後に再受取"
                : store.OwnsAdFreeBoost
                ? $"応援ボーナス　＋{quote:N0} コイン\n広告なしで財布に加算（10分ごと）"
                : $"応援ボーナス　＋{quote:N0} コイン\n動画を最後まで見ると財布に加算（10分ごと）";
            clubWatch.interactable=(store.Available || store.OwnsAdFreeBoost) && !store.AdBusy && quote>0 && !coolingDown && !Session.Frozen && !Session.OfflineActive;
            adMessage.text=store.AdStatus+(store.RewardStatus.Length==0?"":"\n"+store.RewardStatus);

            string ownedPrefix=(store.OwnsAdFreeBoost || store.OwnsColors)?"購入済みあり　":"";
            storeMessage.text=ownedPrefix+store.StoreStatus;
            if(clubPrivacyRow!=null)clubPrivacyRow.SetActive(store.PrivacyRequired);
            clubPrivacy.interactable=store.Available;
            ApplyClubColors();
        }
    }
}
