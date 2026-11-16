using System;
using System.IO;
using LazyKickers.Core;
using LazyKickers.Save;
using UnityEngine;

namespace LazyKickers.Editor
{
    public static class QaFixtures
    {
        public static string CreateOfflineProfile(string tag,string mode)
        {
            if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^M6-[0-9]{14}$"))throw new ArgumentException("Invalid M6 fixture tag");
            if(Array.IndexOf(new[]{"cap","retry","rollback","corrupt","future","both-corrupt"},mode)<0)throw new ArgumentException("Invalid M6 mode");
            string path=Path.Combine(Application.persistentDataPath,"Verification",tag);
            if(Directory.Exists(path))throw new IOException("Existing fixture must be preserved");
            var c=GameConfig.Load();var origin=DateTime.UtcNow.AddSeconds(mode=="rollback"?3600:mode=="retry"?-600:-36000);
            var s=new GameState {coins=1095,lifetimeIncome=1200,lifetimeTD=120,seasonTD=120,seasonIncome=1200,
                paidHires=new[]{3,0,0,0},highestLeague=2,onlineSeconds=400,seasonSeconds=400,lastSessionState="exited",
                savedAtUtc=origin.ToString("O"),accountedThroughUtc=origin.ToString("O")};
            s.roleTD[0]=s.seasonRoleTD[0]=120;s.leagues[0]=new LeagueProgress {td=120,earnedCoins=1200,cleared=true};
            for(int tick=0;tick<1200;tick++){IncomeSamples.AdvanceTick(s.offline);if(tick%50==49)IncomeSamples.RecordBaseReward(s.offline,10,c.rules.moneyCap);}
            using(var store=new SaveStore(path,c))
            {store.Load();if(store.NewProfile(s)!=WriteStatus.Saved || store.Save(s)!=WriteStatus.Saved)throw new IOException(store.Error);}
            string main=Path.Combine(path,"save.json"),backup=Path.Combine(path,"save.bak");
            File.Copy(main,Path.Combine(path,"fixture-valid-save.json"));
            if(mode=="future")File.WriteAllText(main,File.ReadAllText(main).Replace("\"schemaVersion\":1","\"schemaVersion\":2"));
            if(mode=="corrupt" || mode=="both-corrupt")File.WriteAllText(main,"{\"payload\": damaged main");
            if(mode=="both-corrupt")File.WriteAllText(backup,"{\"payload\": damaged backup");
            if(mode=="retry")
            {string temp=Path.Combine(path,"save.tmp");File.WriteAllText(temp,"M6 controlled read-only write-failure fixture");File.SetAttributes(temp,FileAttributes.ReadOnly);}
            File.WriteAllText(Path.Combine(path,"fixture-origin.txt"),"M6 boundary fixture; mode="+mode+"\nHistorical income1200, hire cost105, wallet1095, sampled base4 coins/sec. Not a normal from-new playthrough.\n");
            Debug.Log("M6_FIXTURE_CREATED mode="+mode+" path="+path);return path;
        }
        // Explicit boundary fixture, never used by production startup or normal playthrough evidence.
        public static string CreatePassProfile(string tag)
        {
            if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^M4-[0-9]{14}$"))throw new ArgumentException("Invalid fixture tag");
            string path=Path.Combine(Application.persistentDataPath,"Verification",tag);
            if(Directory.Exists(path))throw new IOException("Existing fixture must be preserved");
            var c=GameConfig.Load();var s=new GameState {currentLeague=3,highestLeague=3,roleUnlocked=new[]{true,true,true,true},paidHires=new[]{2,3,3,3}};
            s.levels[4]=10;s.lifetimeTD=s.seasonTD=s.roleTD[0]=340;
            s.lifetimeIncome=s.seasonIncome=6400;
            s.leagues[0]=new LeagueProgress {td=40,earnedCoins=400,cleared=true};
            s.leagues[1]=new LeagueProgress {td=300,earnedCoins=6000,cleared=true};
            long cost=0;
            for(int role=0;role<4;role++)for(int n=0;n<s.paidHires[role];n++)cost+=c.roles[role].prices[n];
            for(int n=0;n<s.levels[4];n++)cost+=c.upgrades[4].prices[n];
            s.coins=s.lifetimeIncome-cost;s.lastSessionState="exited";
            using(var store=new SaveStore(path,c))
            {store.Load();if(store.NewProfile(s)!=WriteStatus.Saved)throw new IOException(store.Error);}
            File.WriteAllText(Path.Combine(path,"fixture-origin.txt"),"M4 boundary fixture; not a real-time playthrough from new game.\nseed=1; normal gameplay values; predefined roster and L1/L2 history.\n");
            Debug.Log("M4_FIXTURE_CREATED path="+path+" spent="+cost+" coins="+s.coins);return path;
        }
    }
}
