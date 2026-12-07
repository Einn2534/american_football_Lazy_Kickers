using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        GameObject clubStorePanel,nightMarkings;
        Button clubBack,clubBuy,clubWatch,clubPrivacy;
        TextMeshProUGUI adOffer,adMessage,colorDetails,storeMessage,buyCaption;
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
            ui.Label(panel,"クラブショップ",46,new Vector2(.07f,.935f),new Vector2(.93f,.995f)).fontStyle=FontStyles.Bold;
            adOffer=ui.Label(panel,"",32,new Vector2(.065f,.815f),new Vector2(.935f,.928f));
            clubWatch=ui.Button(panel,"WatchClubAd","動画広告を見る",new Vector2(.085f,.725f),new Vector2(.915f,.813f),()=>{
                if(PrepareExternalAction() && !Session.Frozen && !OfflineModalOpen)ClubStore.Shared.Watch(Session);
                RefreshClubStore();
            });
            adMessage=ui.Label(panel,"",25,new Vector2(.065f,.602f),new Vector2(.935f,.72f));
            colorDetails=ui.Label(panel,"",32,new Vector2(.065f,.483f),new Vector2(.935f,.599f));
            clubBuy=ui.Button(panel,"BuyClubColors","",new Vector2(.085f,.385f),new Vector2(.915f,.476f),()=>{
                var store=ClubStore.Shared;
                if(store.OwnsColors)store.ToggleTheme();else store.Buy();
                RefreshClubStore();
            });
            buyCaption=clubBuy.GetComponentInChildren<TextMeshProUGUI>();
            storeMessage=ui.Label(panel,"",25,new Vector2(.065f,.29f),new Vector2(.935f,.38f));
            ui.Button(panel,"RestoreClubColors","購入を復元・価格を更新",new Vector2(.085f,.207f),new Vector2(.915f,.286f),()=>{
                ClubStore.Shared.Refresh();RefreshClubStore();
            });
            clubPrivacy=ui.Button(panel,"ClubAdPrivacy","広告のプライバシー設定",new Vector2(.085f,.124f),new Vector2(.915f,.199f),()=>{
                ClubStore.Shared.PrivacyOptions();RefreshClubStore();
            });
            clubBack=ui.Button(panel,"CloseClubStore","戻る",new Vector2(.085f,.025f),new Vector2(.915f,.115f),CloseClubStore);
            ui.StylePhoneDialog(clubStorePanel);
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
            if(ClubStoreOpen)RefreshClubStore();
        }
        void RefreshClubStore()
        {
            var store=ClubStore.Shared;
            long quote=ClubStore.Quote(Session);
            adOffer.text=$"応援ボーナス　＋{quote:N0} コイン\n動画を最後まで見ると財布に加算";
            clubWatch.interactable=store.Available && !store.AdBusy && quote>0 && !Session.Frozen && !Session.OfflineActive;
            adMessage.text=store.AdStatus+(store.RewardStatus.Length==0?"":"\n"+store.RewardStatus);
            colorDetails.text="クラブカラー「宵の芝」\n紺と金に着せ替え。試合と育成は無料";
            buyCaption.text=store.OwnsColors?(store.NightColors?"通常の芝に戻す":"宵の芝に替える"):
                string.IsNullOrEmpty(store.Price)?"価格を確認できていません":$"買い切り　{store.Price}";
            clubBuy.interactable=store.OwnsColors || store.CanBuy;
            storeMessage.text=(store.OwnsColors?"購入済み　":"")+store.StoreStatus;
            clubPrivacy.interactable=store.Available;
            ApplyClubColors();
        }
    }
}
