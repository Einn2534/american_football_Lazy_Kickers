// Editor script-eval body. Accelerated design forecast only; never real-time acceptance evidence.
var config=LazyKickers.Core.GameConfig.Load();
var root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"LazyKickersPolicyForecast",System.Guid.NewGuid().ToString("N"));
var output=new Newtonsoft.Json.Linq.JArray();
foreach(var policy in new[]{"run","pass","balanced"})
{
    var directory=System.IO.Path.Combine(root,policy);
    using(var store=new LazyKickers.Save.SaveStore(directory,config))
    {
        store.Load();
        if(store.NewProfile(new LazyKickers.Core.GameState())!=LazyKickers.Save.WriteStatus.Saved)throw new System.Exception("Forecast profile creation failed");
        var game=new LazyKickers.Simulation.GameSession(config,store.ReadCommittedState(),store);
        double[] hires=policy=="run"?new double[]{5,3,1,1}:policy=="pass"?new double[]{1,3,3,5}:new double[]{3,3,2,3};
        double[] upgrades=policy=="run"?new double[]{5,3,1,1,4,4}:policy=="pass"?new double[]{1,3,4,5,4,4}:new double[]{3,3,2,3,4,4};
        var checkpoints=new Newtonsoft.Json.Linq.JArray();int lastLeague=0,purchases=0;long spent=0;double lastPurchase=0,maxWait=0;
        for(int tick=0;tick<12*3600*20&&!game.State.champion;tick++)
        {
            if(tick%600==0)
            {
                if(game.State.highestLeague>game.State.currentLeague)game.EnqueueLeague(game.State.currentLeague+1);
                else for(int batch=0;batch<5;batch++)
                {
                    int selected=-1;double best=double.MaxValue;LazyKickers.Economy.PurchaseQuote chosen=default;
                    for(int item=0;item<10;item++)
                    {
                        bool hire=item<4;int index=hire?item:item-4;
                        var quote=game.Economy.Quote(game.State,hire?LazyKickers.Economy.PurchaseKind.Hire:LazyKickers.Economy.PurchaseKind.Upgrade,index,LazyKickers.Economy.PurchaseAmount.One);
                        if(quote.reason!=LazyKickers.Economy.PurchaseReason.Available)continue;
                        double score=quote.cost/(hire?hires[index]:upgrades[index]);
                        if(score<best){best=score;selected=item;chosen=quote;}
                    }
                    if(selected<0)break;
                    game.EnqueuePurchase(selected<4?LazyKickers.Economy.PurchaseKind.Hire:LazyKickers.Economy.PurchaseKind.Upgrade,selected<4?selected:selected-4,LazyKickers.Economy.PurchaseAmount.One);
                    game.Step();tick++;purchases++;spent+=chosen.cost;
                    maxWait=System.Math.Max(maxWait,game.State.onlineSeconds-lastPurchase);lastPurchase=game.State.onlineSeconds;
                }
            }
            game.Step();
            if(game.State.currentLeague!=lastLeague)
            {
                lastLeague=game.State.currentLeague;
                checkpoints.Add(Newtonsoft.Json.Linq.JObject.FromObject(new{league=lastLeague,seconds=game.State.onlineSeconds,coins=game.State.coins,paid=game.State.paidHires,levels=game.State.levels}));
            }
        }
        var state=game.State;
        if(state.coins!=state.lifetimeIncome-spent||state.lifetimeOfflineIncome!=0)throw new System.Exception("Forecast ledger differs");
        output.Add(Newtonsoft.Json.Linq.JObject.FromObject(new{policy,champion=state.champion,seconds=state.onlineSeconds,hours=state.onlineSeconds/3600,td=state.lifetimeTD,coins=state.coins,income=state.lifetimeIncome,spent,purchases,maxWait,paid=state.paidHires,levels=state.levels,checkpoints}));
    }
}
var report=new Newtonsoft.Json.Linq.JObject();report["build"]=config.buildNumber;report["kind"]="Accelerated model forecast, NOT real elapsed Player acceptance";report["seed"]=1;report["decisionSeconds"]=30;report["maxSinglePurchasesPerVisit"]=5;report["results"]=output;
System.IO.File.WriteAllText("Evidence/policy-forecast-"+config.buildNumber+".json",report.ToString());
// Only this newly allocated GUID directory is eligible for cleanup.
var allowed=System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"LazyKickersPolicyForecast"))+System.IO.Path.DirectorySeparatorChar;
if(!System.IO.Path.GetFullPath(root).StartsWith(allowed,System.StringComparison.OrdinalIgnoreCase)||!System.Guid.TryParse(System.IO.Path.GetFileName(root),out _))throw new System.Exception("Unsafe forecast cleanup");
System.IO.Directory.Delete(root,true);
