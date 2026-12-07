using System;
using System.Runtime.CompilerServices;
using LazyKickers.Save;
using LazyKickers.Simulation;
using UnityEngine;

[assembly: InternalsVisibleTo("LazyKickers.FocusedEditMode")]

namespace LazyKickers.UI
{
    // Billing and ad activities may outlive the match view. Keep their queue for the process lifetime.
    internal sealed class ClubStore
    {
        internal static readonly ClubStore Shared=new ClubStore();
        const string OwnedKey="clubColors.playOwned", ThemeKey="clubColors.night";
        readonly string requestKey,receiptKey;

        [Serializable] sealed class Receipt
        {
            public string token,season;
            public long amount;
        }
        Receipt request,earned;
        string receiptStatus="";
        float nextPoll,nextSave,nextBuy;
        bool checkedOwnership;
        public string Price { get; private set; }
        public string StoreStatus { get; private set; }="Google Play の商品情報を確認します。";
        public string AdStatus { get; private set; }="希望するときだけ動画広告を再生できます。";
        public string RewardStatus=>receiptStatus;
        public bool OwnsColors { get; private set; }
        public bool NightColors=>OwnsColors && PlayerPrefs.GetInt(ThemeKey,1)==1;
        public bool AdBusy=>request!=null || earned!=null;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject bridge;
#endif
        bool available;
        public bool Available=>available;
        public bool CanBuy=>available && checkedOwnership && !OwnsColors && !string.IsNullOrEmpty(Price) && Time.unscaledTime>=nextBuy;

        internal ClubStore(string receiptNamespace="clubReward")
        {
            requestKey=receiptNamespace+".request";receiptKey=receiptNamespace+".earned";
            OwnsColors=PlayerPrefs.GetInt(OwnedKey,0)==1;
            request=LoadReceipt(requestKey);earned=LoadReceipt(receiptKey);
        }
        static Receipt LoadReceipt(string key)
        {
            string saved=PlayerPrefs.GetString(key,"");
            if(saved.Length==0)return null;
            try
            {
                var value=JsonUtility.FromJson<Receipt>(saved);
                if(value!=null && Guid.TryParseExact(value.token,"N",out _) &&
                    Guid.TryParse(value.season,out _) && value.amount>0)return value;
            }
            catch(ArgumentException){}
            return null;
        }
        public void Refresh()
        {
            Price=null;checkedOwnership=false;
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
            available=false; Price=null;
            StoreStatus="この環境では Google Play の商品を利用できません。";
            AdStatus="この環境では動画広告を利用できません。";
        }
        void Call(string method,params object[] args)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try{bridge.Call(method,args);}
            catch(AndroidJavaException){Unavailable();}
#endif
        }
        public void Buy()
        {
            if(!CanBuy)return;
            nextBuy=Time.unscaledTime+1;
            StoreStatus="Google Play の購入画面を開いています。";
            Call("buy");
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
        public static long Quote(GameSession game)=>Math.Min(game.Simulation.BaseTouchdownReward(game.State.levels[5]),
            game.Simulation.Config.rules.moneyCap-game.State.coins);
        public void Watch(GameSession game)
        {
            long amount=Quote(game);
            if(!available || AdBusy || amount<=0 || game.Frozen || game.OfflineActive || !game.Paused)return;
            string token=BeginReward(game.State.seasonId,amount);
            receiptStatus="";AdStatus="動画広告を準備しています。";
            Call("watchAd",token);
        }
        internal string BeginReward(string season,long amount)
        {
            request=new Receipt{token=Guid.NewGuid().ToString("N"),season=season,amount=amount};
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
        public void LeaveShop()
        {
            if(available && request!=null)Call("cancelAd",request.token);
        }
        public void Poll(GameSession game)
        {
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
            if(earned==null)return;
            if(earned.season!=game.State.seasonId)
            {
                // A newly-created game or new season cannot claim the old season's reward.
                ClearReceipt();return;
            }
            if(game.OfflineActive || game.IsInBackground || now<nextSave)return;
            nextSave=now+5;
            if(game.Frozen && game.SaveSnapshot(game.Paused?"paused":"running")!=WriteStatus.Saved)
            {
                receiptStatus="視聴ボーナスの保存を確認しています。";return;
            }
            var result=game.ReceiveClubReward(earned.season,earned.token,earned.amount);
            if(result==WriteStatus.Saved)
            {
                receiptStatus=$"視聴ボーナス　＋{earned.amount:N0} コインを保存しました。";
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
                case "price": Price=value;break;
                case "owned":
                    if(value!="0" && value!="1")break;
                    checkedOwnership=true;OwnsColors=value=="1";
                    PlayerPrefs.SetInt(OwnedKey,OwnsColors?1:0);PlayerPrefs.Save();break;
                case "storeStatus": StoreStatus=value;break;
                case "adStatus":
                case "privacyStatus": AdStatus=value;break;
                case "reward": RememberReward(value);break;
                case "adDone":
                    if(request!=null && value==request.token)EndRequest();
                    break;
            }
            if(checkedOwnership && !OwnsColors && !string.IsNullOrEmpty(Price) &&
                StoreStatus=="Google Play に価格と購入履歴を問い合わせています。")
                StoreStatus="Google Play の価格を表示しています。";
        }
    }
}
