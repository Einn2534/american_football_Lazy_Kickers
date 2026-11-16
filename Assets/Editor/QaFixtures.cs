using System;
using System.IO;
using LazyKickers.Core;
using LazyKickers.Save;
using UnityEngine;

namespace LazyKickers.Editor
{
    public static class QaFixtures
    {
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
