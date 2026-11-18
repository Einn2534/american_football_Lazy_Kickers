var config=LazyKickers.Core.GameConfig.Load();
var root=System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Verification");
var tracked="Evidence/M8.2-UiNormal-20261118023317/screens/league-3-save.json";
var earned=LazyKickers.Save.SaveCodec.Decode(System.IO.File.ReadAllText(tracked),config).payload;
var max=LazyKickers.Save.SaveCodec.Decode(System.IO.File.ReadAllText(System.IO.Path.Combine(root,"M7Menu-20261118025633","save.json")),config).payload;
var newState=new LazyKickers.Core.GameState();
var fixtures=new[]{("M7Menu-20261118025634",newState),("M7Menu-20261118025635",earned),("M7Menu-20261118025636",max)};
for(int i=6;i<8;i++){earned.tutorial[i].skipped=false;earned.tutorial[i].completed=false;earned.tutorial[i].shown=false;}
earned.tutorialAllSkipped=false;
foreach(var fixture in fixtures){var (tag,state)=fixture;string dir=System.IO.Path.Combine(root,tag);if(System.IO.Directory.Exists(dir))throw new System.IO.IOException("Existing fixture must be preserved");state.lastSessionState="paused";state.settings.width=1280;state.settings.height=720;state.settings.uiScale=150;state.settings.masterVolume=0;using(var store=new LazyKickers.Save.SaveStore(dir,config)){store.Load();if(store.NewProfile(state)!=LazyKickers.Save.WriteStatus.Saved)throw new System.IO.IOException("Fixture could not be written");}}
return new{build=config.buildNumber,source=tracked,fixtures=new[]{"M7Menu-20261118025634: fresh zero state, pause and 720 UI150 only","M7Menu-20261118025635: copy earned L3, pause, 720 UI150, mute and make tutorial 7/8 visible","M7Menu-20261118025636: copy maximum from M7Menu-20261118025633, pause, 720 UI150 and mute"}};