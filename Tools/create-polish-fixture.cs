// Explicit synthetic UI boundary. No clock or master changes; never earned-progression evidence.
var tag="__PROFILE_TAG__";
if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^M7Menu-[0-9]{14}$"))throw new System.ArgumentException("Unsafe fixture identifier");
var config=LazyKickers.Core.GameConfig.Load();
var directory=System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Verification",tag);
if(System.IO.Directory.Exists(directory))throw new System.IO.IOException("Existing profile must be preserved");
var state=new LazyKickers.Core.GameState{currentLeague=3,highestLeague=3,lastSessionState="paused",tutorialAllSkipped=true,coins=1000};
for(int i=0;i<4;i++)state.roleUnlocked[i]=true;
state.paidHires[2]=1;state.levels[4]=30;
long spent=config.roles[2].prices[0];foreach(var price in config.upgrades[4].prices)spent+=price;
state.lifetimeIncome=state.seasonIncome=state.coins+spent;
for(int i=0;i<2;i++){state.leagues[i].td=config.leagues[i].requiredTD;state.leagues[i].earnedCoins=config.leagues[i].requiredCoins;state.leagues[i].cleared=true;state.lifetimeTD+=state.leagues[i].td;}
state.seasonTD=state.lifetimeTD;state.roleTD[0]=state.seasonRoleTD[0]=state.lifetimeTD;
foreach(var flag in state.tutorial)flag.skipped=true;
using(var store=new LazyKickers.Save.SaveStore(directory,config))
{store.Load();if(store.NewProfile(state)!=LazyKickers.Save.WriteStatus.Saved)throw new System.IO.IOException("Fixture save failed");}
System.IO.File.WriteAllText("Evidence/"+tag+"-polish-fixture.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{tag,directory,build=config.buildNumber,kind="Explicit synthetic L3/QB1/WR0/supply30 UI boundary, not earned progression",spent,coins=state.coins},Newtonsoft.Json.Formatting.Indented));
