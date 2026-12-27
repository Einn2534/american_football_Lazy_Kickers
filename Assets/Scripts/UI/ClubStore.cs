using System;
using System.Runtime.CompilerServices;
using LazyKickers.Save;
using LazyKickers.Simulation;
using UnityEngine;

[assembly: InternalsVisibleTo("LazyKickers.FocusedEditMode")]
[assembly: InternalsVisibleTo("LazyKickers.FocusedPlayMode")]

namespace LazyKickers.UI
{
    // Billing and ad activities may outlive the match view. Keep their queue for the process lifetime.
    internal sealed class ClubStore
    {
        internal static readonly ClubStore Shared=new ClubStore();
        public const string SkuColors="shibamachi_club_colors";
        public const string SkuAdFree="shibamachi_ad_free_boost";
        public const string KindCoins="coins";
        public const string KindBoost20m="boost20m";
        public const string KindOffline2x="offline2x";
        const long BoostDurationSeconds=(long)GameSession.AdBoostSeconds;
        const string OwnedKey="clubColors.playOwned", AdFreeOwnedKey="clubAdFree.playOwned", ThemeKey="clubColors.night";
        readonly string requestKey,receiptKey;

        [Serializable] sealed class Receipt
        {
            public string token,season,kind;
            public long amount,targetSequence,touchdowns;
        }
        Receipt request,earned;
        string receiptStatus="";
        float nextPoll,nextSave,nextBuy;
        bool checkedColorsOwnership,checkedAdFreeOwnership;
        public string PriceColors { get; private set; }
        public string PriceAdFree { get; private set; }
        public string Price=>PriceColors;
        public string StoreStatus { get; private set; }="Google Play の商品情報を確認します。";
        public string AdStatus { get; private set; }="希望するときだけ動画広告を再生できます。";
        public string RewardStatus=>receiptStatus;
        public bool OwnsColors { get; private set; }
        public bool OwnsAdFreeBoost { get; private set; }
        public bool PrivacyRequired { get; private set; }
        public bool NightColors=>OwnsColors && PlayerPrefs.GetInt(ThemeKey,1)==1;
        public bool AdBusy=>request!=null || earned!=null;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject bridge;
#endif
        bool available;
        public bool Available=>available;
        public bool CanBuyColors=>available && checkedColorsOwnership && !OwnsColors && !string.IsNullOrEmpty(PriceColors) && Time.unscaledTime>=nextBuy;
        public bool CanBuyAdFree=>available && checkedAdFreeOwnership && !OwnsAdFreeBoost && !string.IsNullOrEmpty(PriceAdFree) && Time.unscaledTime>=nextBuy;
        public bool CanBuy=>CanBuyColors;

        internal ClubStore(string receiptNamespace="clubReward")
        {
            requestKey=receiptNamespace+".request";receiptKey=receiptNamespace+".earned";
            OwnsColors=PlayerPrefs.GetInt(OwnedKey,0)==1;
            OwnsAdFreeBoost=PlayerPrefs.GetInt(AdFreeOwnedKey,0)==1;
            request=LoadReceipt(requestKey);earned=LoadReceipt(receiptKey);
        }
        static Receipt LoadReceipt(string key)
        {
            string saved=PlayerPrefs.GetString(key,"");
            if(saved.Length==0)return null;
            try
            {
                var value=JsonUtility.FromJson<Receipt>(saved);
                if(value==null)return null;
                if(string.IsNullOrEmpty(value.kind))value.kind=KindCoins;
                bool validKind=value.kind==KindCoins || value.kind==KindBoost20m ||
                    (value.kind==KindOffline2x && value.targetSequence>0);
                if(validKind && Guid.TryParseExact(value.token,"N",out _) &&
                    Guid.TryParse(value.season,out _) && value.touchdowns>=0 &&
                    (value.amount>0 || (value.kind==KindOffline2x && value.amount==0 && value.touchdowns>0)))return value;
            }
            catch(ArgumentException){}
            return null;
        }
        public void Refresh()
        {
            PriceColors=null;PriceAdFree=null;
            checkedColorsOwnership=false;checkedAdFreeOwnership=false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if(bridge==null)
                {
                    using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
                        bridge=new AndroidJavaObject("jp.lazykickers.store.PlayStoreBridge",activity);
                    RecoverReward(bridge.Call<string>("completedReward"));
                }
                else if(request?.kind==KindOffline2x)
                {
                    // On resume the native receipt can arrive before the dismissal event.
                    RememberReward(bridge.Call<string>("completedReward"));
                }
                bridge.Call("refresh");
                available=true;StoreStatus="Google Play に価格と購入履歴を問い合わせています。";
                nextPoll=0;
            }
            catch(AndroidJavaException){Unavailable();}
#else
            Unavailable();
#endif
        }
        void Unavailable()
        {
            available=false; PriceColors=null; PriceAdFree=null;
            StoreStatus="この環境では Google Play の商品を利用できません。";
            AdStatus="この環境では動画広告を利用できません。";
        }
        bool Call(string method,params object[] args)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try{bridge.Call(method,args);return true;}
            catch(AndroidJavaException){Unavailable();return false;}
#else
            return false;
#endif
        }
        public void Buy()=>Buy(SkuColors);
        public void Buy(string productId)
        {
            string sku=string.IsNullOrEmpty(productId)?SkuColors:productId;
            bool canBuy=sku==SkuAdFree?CanBuyAdFree:(sku==SkuColors && CanBuyColors);
            if(!canBuy)return;
            nextBuy=Time.unscaledTime+1;
            StoreStatus="Google Play の購入画面を開いています。";
            Call("buy",sku);
        }
        public void ToggleTheme()
        {
            if(!OwnsColors)return;
            PlayerPrefs.SetInt(ThemeKey,NightColors?0:1);
            PlayerPrefs.Save();
        }
        public void PrivacyOptions()
        {
            if(available)Call("privacyOptions");
        }
        public static long Quote(GameSession game)
        {
            long capRoom=Math.Max(0,game.Simulation.Config.rules.moneyCap-game.State.coins);
            if(capRoom<=0)return 0;
            // 20 base TDs early on; once a rate is measured, five minutes of idle income.
            long baseTd=game.Simulation.BaseTouchdownReward(game.State.levels[5]);
            decimal minOffer=(decimal)baseTd*20m;
            decimal rate=LazyKickers.Core.IncomeSamples.SavedRate(game.State.offline);
            decimal fiveMinOffer=decimal.Floor(rate*300m);
            decimal chosen=fiveMinOffer>minOffer?fiveMinOffer:minOffer;
            return (long)Math.Min(chosen,(decimal)capRoom);
        }
        public static string OfflineGain(long coins,long touchdowns)
            =>coins>0 && touchdowns>0 ? $"＋{MoneyText.Reward(coins)}コイン・＋{MoneyText.Reward(touchdowns)}TD" :
                touchdowns>0 ? $"＋{MoneyText.Reward(touchdowns)}TD" : $"＋{MoneyText.Reward(coins)}コイン";
        public static bool ShopRewardCoolingDown(GameSession game)=>game.State.shopRewardCooldownRemaining>1e-9;
        public void Watch(GameSession game)
        {
            if(game==null)return;
            long amount=Quote(game);
            if((!available && !OwnsAdFreeBoost) || AdBusy || amount<=0 || game.Frozen || game.OfflineActive || !game.Paused ||
                ShopRewardCoolingDown(game))return;
            if(OwnsAdFreeBoost)
            {
                GrantAdFreeReward(game,game.State.seasonId,amount,KindCoins,0,0);
                return;
            }
            string token=BeginReward(game.State.seasonId,amount,KindCoins,0,0);
            receiptStatus="";AdStatus="動画広告を準備しています。";
            if(!Call("watchAd",token)) EndRequest();
        }
        public void WatchBoost(GameSession game)
        {
            if(game==null)return;
            // The permanent pack already doubles every TD; the ad boost would add nothing.
            if(!available || OwnsAdFreeBoost || game.State.adFreeBoostOwned || AdBusy || game.Frozen || game.OfflineActive)return;
            string token=BeginReward(game.State.seasonId,BoostDurationSeconds,KindBoost20m,0,0);
            receiptStatus="";AdStatus="動画広告を準備しています。";
            if(!Call("watchAd",token)) EndRequest();
        }
        public void WatchOfflineDouble(GameSession game,long sequence,long bonusCoins,long bonusTouchdowns)
        {
            if(game==null || sequence<=0 || bonusCoins<0 || bonusTouchdowns<0 || (bonusCoins==0 && bonusTouchdowns==0))return;
            if((!available && !OwnsAdFreeBoost) || AdBusy || game.Frozen || !game.OfflineResultReady ||
                game.State.lastOfflineDoubledSequence>=sequence)return;
            if(OwnsAdFreeBoost)
            {
                GrantAdFreeReward(game,game.State.seasonId,bonusCoins,KindOffline2x,sequence,bonusTouchdowns);
                return;
            }
            string token=BeginReward(game.State.seasonId,bonusCoins,KindOffline2x,sequence,bonusTouchdowns);
            receiptStatus="";AdStatus="動画広告を準備しています。";
            if(!Call("watchAd",token)) EndRequest();
        }
        void GrantAdFreeReward(GameSession game,string season,long amount,string kind,long targetSequence,long touchdowns)
        {
            earned=new Receipt
            {
                token=Guid.NewGuid().ToString("N"),
                season=season,
                kind=kind,
                amount=amount,
                targetSequence=targetSequence,
                touchdowns=touchdowns
            };
            PlayerPrefs.SetString(receiptKey,JsonUtility.ToJson(earned));PlayerPrefs.Save();
            nextSave=0;nextPoll=0;
            receiptStatus="ボーナスを保存します。";
            TryCommitEarned(game,Time.unscaledTime);
        }
        internal string BeginReward(string season,long amount)=>BeginReward(season,amount,KindCoins,0,0);
        internal string BeginReward(string season,long amount,string kind,long targetSequence,long touchdowns)
        {
            request=new Receipt
            {
                token=Guid.NewGuid().ToString("N"),
                season=season,
                kind=string.IsNullOrEmpty(kind)?KindCoins:kind,
                amount=amount,
                targetSequence=targetSequence,
                touchdowns=touchdowns
            };
            PlayerPrefs.SetString(requestKey,JsonUtility.ToJson(request));PlayerPrefs.Save();
            return request.token;
        }
        internal void RecoverReward(string nativeToken)
        {
            // A new bridge has no live ad. Only the SDK's durable earned token can confirm the old request.
            if(!string.IsNullOrEmpty(nativeToken))
            {
                RememberReward(nativeToken);
                if(earned==null || earned.token!=nativeToken)
                {
                    Acknowledge(nativeToken);
                    receiptStatus="以前の視聴記録と現在の試合を照合できませんでした。";
                }
            }
            if(request!=null)EndRequest();
        }
        void RememberReward(string token)
        {
            if(request==null || token!=request.token || earned!=null)return;
            earned=request;
            PlayerPrefs.SetString(receiptKey,JsonUtility.ToJson(earned));PlayerPrefs.Save();
            if(earned.kind==KindOffline2x)EndRequest();
            nextSave=0;receiptStatus="視聴完了。ボーナスを保存します。";
        }
        void EndRequest()
        {
            request=null;
            PlayerPrefs.DeleteKey(requestKey);PlayerPrefs.Save();
        }
        void Acknowledge(string token)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(bridge!=null)bridge.Call("acknowledgeReward",token);
#endif
        }
        public void CancelOfflinePreparation()
        {
            // Keep the token until the bridge confirms cancellation or delivers the reward.
            if(request?.kind==KindOffline2x)LeaveShop();
        }
        public void LeaveShop()
        {
            if(available && request!=null)Call("cancelAd",request.token);
        }
        public void Poll(GameSession game)
        {
            if(game==null)return;
            float now=Time.unscaledTime;
            if(now<nextPoll)return;
            nextPoll=now+.25f;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(available)
            {
                try
                {
                    string next;
                    while(!string.IsNullOrEmpty(next=bridge.Call<string>("poll")))ReadEvent(next);
                }
                catch(AndroidJavaException){Unavailable();}
            }
#endif
            game.SetAdFreeBoostOwned(OwnsAdFreeBoost);
            TryCommitEarned(game,now);
        }
        void TryCommitEarned(GameSession game,float now)
        {
            if(earned==null)return;
            if(earned.season!=game.State.seasonId)
            {
                // A newly-created game or new season cannot claim the old season's reward.
                ClearReceipt();return;
            }
            string kind=string.IsNullOrEmpty(earned.kind)?KindCoins:earned.kind;
            bool isOfflineDouble=kind==KindOffline2x;
            if((!isOfflineDouble && game.OfflineActive) || game.OfflinePending || game.OfflineClosing || game.IsInBackground || now<nextSave)return;
            nextSave=now+5;
            if(game.Frozen && game.SaveSnapshot(game.Paused?"paused":"running")!=WriteStatus.Saved)
            {
                receiptStatus="視聴ボーナスの保存を確認しています。";return;
            }
            WriteStatus result;
            string successMessage;
            switch(kind)
            {
                case KindBoost20m:
                    result=game.ReceiveClubBoost(earned.season,earned.token,(double)earned.amount);
                    successMessage="2倍ブースト（20分）を保存しました。";
                    break;
                case KindOffline2x:
                    result=game.ReceiveOfflineDouble(earned.season,earned.token,earned.targetSequence,earned.amount,earned.touchdowns);
                    successMessage=$"不在報酬2倍　{OfflineGain(earned.amount,earned.touchdowns)}"+(OwnsAdFreeBoost?"":"と20分ブースト")+"を保存しました。";
                    break;
                default:
                    result=game.ReceiveClubReward(earned.season,earned.token,earned.amount);
                    successMessage=$"視聴ボーナス　＋{earned.amount:N0} コインを保存しました。";
                    break;
            }
            if(result==WriteStatus.Saved)
            {
                receiptStatus=successMessage;
                ClearReceipt();
            }
            else if(isOfflineDouble && game.State.lastOfflineDoubledSequence>=earned.targetSequence)
            {
                ClearReceipt();
            }
            else receiptStatus="視聴は完了しました。ボーナスの保存を再試行します。";
        }
        void ClearReceipt()
        {
            // Keep the local receipt until Play's native receipt has also been acknowledged.
            // A crash at either side of this boundary reuses the profile's committed token.
            try{Acknowledge(earned.token);}
            catch(AndroidJavaException){return;}
            PlayerPrefs.DeleteKey(receiptKey);PlayerPrefs.Save();
            earned=null;
        }
        internal void ReadEvent(string entry)
        {
            int split=entry.IndexOf('|');
            if(split<0)return;
            string value=entry.Substring(split+1);
            switch(entry.Substring(0,split))
            {
                case "price":
                {
                    int sub=value.IndexOf('|');
                    if(sub>=0)
                    {
                        string sku=value.Substring(0,sub);
                        string price=value.Substring(sub+1);
                        if(sku==SkuColors)PriceColors=price;
                        else if(sku==SkuAdFree)PriceAdFree=price;
                    }
                    else PriceColors=value;
                    break;
                }
                case "owned":
                {
                    int sub=value.IndexOf('|');
                    string sku=sub>=0?value.Substring(0,sub):SkuColors;
                    string flag=sub>=0?value.Substring(sub+1):value;
                    if(flag!="0" && flag!="1")break;
                    bool owned=flag=="1";
                    if(sku==SkuColors)
                    {
                        checkedColorsOwnership=true;OwnsColors=owned;
                        PlayerPrefs.SetInt(OwnedKey,OwnsColors?1:0);PlayerPrefs.Save();
                    }
                    else if(sku==SkuAdFree)
                    {
                        checkedAdFreeOwnership=true;OwnsAdFreeBoost=owned;
                        PlayerPrefs.SetInt(AdFreeOwnedKey,OwnsAdFreeBoost?1:0);PlayerPrefs.Save();
                    }
                    break;
                }
                case "storeStatus": StoreStatus=value;break;
                case "adStatus":
                case "privacyStatus": AdStatus=value;break;
                case "reward": RememberReward(value);break;
                case "privacyRequired":
                    PrivacyRequired=value=="1";
                    break;
                case "adDone":
                    if(request!=null && value==request.token)EndRequest();
                    break;
            }
            if(((checkedColorsOwnership && !OwnsColors && !string.IsNullOrEmpty(PriceColors)) ||
                (checkedAdFreeOwnership && !OwnsAdFreeBoost && !string.IsNullOrEmpty(PriceAdFree))) &&
                StoreStatus=="Google Play に価格と購入履歴を問い合わせています。")
                StoreStatus="Google Play の価格を表示しています。";
        }
    }
}
