// Editor script-eval body. Replace __PROFILE_TAG__ with a validated M7Menu-yyyyMMddHHmmss identifier.
var tag="__PROFILE_TAG__";
if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^M7Menu-[0-9]{14}$"))throw new System.ArgumentException("Unsafe fixture identifier");
var config=LazyKickers.Core.GameConfig.Load();
var directory=System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Verification",tag);
if(System.IO.Directory.Exists(directory))throw new System.IO.IOException("Existing profile must be preserved");
var state=new LazyKickers.Core.GameState{currentLeague=8,highestLeague=8,lastSessionState="paused",lifetimeIncome=config.rules.moneyCap-1_000_000_000,seasonIncome=config.rules.moneyCap-1_000_000_000,tutorialAllSkipped=true};
long spent=0;
for(int i=0;i<4;i++){state.roleUnlocked[i]=true;state.paidHires[i]=config.roles[i].prices.Length;foreach(var price in config.roles[i].prices)spent+=price;}
for(int i=0;i<6;i++){state.levels[i]=30;foreach(var price in config.upgrades[i].prices)spent+=price;}
for(int i=0;i<7;i++){state.leagues[i].td=config.leagues[i].requiredTD;state.leagues[i].earnedCoins=config.leagues[i].requiredCoins;state.leagues[i].cleared=true;state.lifetimeTD+=state.leagues[i].td;}
state.seasonTD=state.lifetimeTD;state.roleTD[0]=state.seasonRoleTD[0]=state.lifetimeTD;
state.coins=state.lifetimeIncome-spent;foreach(var flag in state.tutorial)flag.skipped=true;
using(var store=new LazyKickers.Save.SaveStore(directory,config))
{
    store.Load();if(store.NewProfile(state)!=LazyKickers.Save.WriteStatus.Saved)throw new System.IO.IOException("Fixture save failed");
}
System.IO.File.WriteAllText("Evidence/"+tag+"-max-ui-fixture.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{tag,directory,build=config.buildNumber,kind="Explicit synthetic near-cap money/max-roster UI boundary, not earned progression or performance proof",spent,coins=state.coins,paid=state.paidHires,levels=state.levels},Newtonsoft.Json.Formatting.Indented));
