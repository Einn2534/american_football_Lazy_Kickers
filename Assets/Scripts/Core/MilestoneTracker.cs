namespace LazyKickers.Core
{
    public static class MilestoneTracker
    {
        // Only badges and guide flags: never currency, stats, unlocks or progression.
        public static int Evaluate(GameConfig config,GameState state)
        {
            int count=1;for(int i=0;i<4;i++)count+=state.paidHires[i];
            int unlocked=0;
            for(int i=0;i<15;i++)
            {
                bool met=false;
                switch(i)
                {
                    case 0:met=state.lifetimeTD>=1;break;
                    case 1:met=state.paidHires[0]>=1;break;
                    case 2:met=count>=10;break;
                    case 3:met=count>=50;break;
                    case 4:met=count>=200;break;
                    case 5:met=state.blocks>=100;break;
                    case 6:met=state.catches>=1;break;
                    case 7:met=state.roleTD[3]>=100;break;
                    case 8:met=state.lifetimeTD>=1000;break;
                    case 9:met=state.lifetimeTD>=10000;break;
                    case 10:met=state.lifetimeTD>=100000;break;
                    case 11:met=state.leagues[3].cleared||state.champion||state.prestigeCount>0;break;
                    case 12:met=state.champion||state.prestigeCount>0;break;
                    case 13:met=state.prestigeCount>=1;break;
                    case 14:met=state.prestigeCount>=3;break;
                }
                if(met && !state.achievements[i]){state.achievements[i]=true;unlocked|=1<<i;}
            }
            state.tutorial[0].completed|=state.lifetimeTD>=1;
            state.tutorial[1].completed|=state.paidHires[0]>=1;
            state.tutorial[2].completed|=state.levels[4]>0||state.levels[5]>0;
            state.tutorial[3].completed|=state.leagues[0].cleared||state.champion||state.prestigeCount>0;
            state.tutorial[4].completed|=state.roleUnlocked[1]&&state.paidHires[1]>0;
            // TUT06 is marked only by an actual RB crossing a blocked defender.
            state.tutorial[6].completed|=state.roleUnlocked[2]&&state.roleUnlocked[3]&&state.paidHires[2]>0&&state.paidHires[3]>0;
            state.tutorial[7].completed|=state.roleTD[3]>0;
            return unlocked;
        }
        public static int NextGuide(GameState state)
        {
            if(state.tutorialAllSkipped||state.prestigeCount>0)return -1;
            // Newly unlocked pass play must not wait for an unfinished block lesson.
            if(state.roleUnlocked[2])
                for(int i=6;i<8;i++)if(!state.tutorial[i].completed&&!state.tutorial[i].skipped)return i;
            for(int i=0;i<8;i++)
            {
                if(state.tutorial[i].completed||state.tutorial[i].skipped)continue;
                if(i==4&&!state.roleUnlocked[1] || i==5&&state.paidHires[1]==0 || i>=6&&!state.roleUnlocked[2])continue;
                return i;
            }
            return -1;
        }
    }
}
