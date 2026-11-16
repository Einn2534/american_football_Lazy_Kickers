using LazyKickers.Core;
using LazyKickers.Simulation;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class MilestoneTests
    {
        [TestCase(1,0)] [TestCase(999,0)] [TestCase(1000,8)] [TestCase(10000,9)] [TestCase(100000,10)]
        public void TdBadgesUseOnlineTdInsteadOfIncome(long td,int lastBadge)
        {
            var c=GameConfig.Load();var s=new GameState {lifetimeTD=td,lifetimeIncome=9000000000000000,lifetimeOfflineIncome=9000000000000000};
            MilestoneTracker.Evaluate(c,s);Assert.That(s.achievements[lastBadge],Is.True);
            if(td<1000)Assert.That(s.achievements[8],Is.False);
            if(td<10000)Assert.That(s.achievements[9],Is.False);
            if(td<100000)Assert.That(s.achievements[10],Is.False);
            Assert.That(s.achievements[1],Is.False);Assert.That(s.tutorial[1].completed,Is.False);
            Assert.That(MilestoneTracker.Evaluate(c,s),Is.Zero,"Achievements are issued only once");
        }
        [Test] public void FifteenBadgesDoNotPayCoinsOrUnlockRoles()
        {
            var c=GameConfig.Load();var s=new GameState {coins=123,lifetimeIncome=123,lifetimeTD=100000,blocks=100,catches=1,prestigeCount=3,
                paidHires=new[]{79,40,40,40}};s.roleTD[3]=100;
            int issued=MilestoneTracker.Evaluate(c,s);Assert.That(issued,Is.EqualTo((1<<15)-1));
            Assert.That(s.coins,Is.EqualTo(123));Assert.That(s.lifetimeIncome,Is.EqualTo(123));
            Assert.That(s.currentLeague,Is.EqualTo(1));Assert.That(s.roleUnlocked,Is.EqualTo(new[]{true,false,false,false}));
            Assert.That(MilestoneTracker.Evaluate(c,s),Is.Zero);
        }
        [Test] public void SkippingAllGuidesHasNoEffectOnEconomyOrProgression()
        {
            var c=GameConfig.Load();var a=new GameSession(c,new GameState());var b=new GameSession(c,new GameState{tutorialAllSkipped=true});
            for(int tick=0;tick<12000;tick++){a.Step();b.Step();}
            Assert.That(a.State.coins,Is.EqualTo(b.State.coins));Assert.That(a.State.lifetimeTD,Is.EqualTo(b.State.lifetimeTD));
            Assert.That(a.State.highestLeague,Is.EqualTo(b.State.highestLeague));Assert.That(MilestoneTracker.NextGuide(b.State),Is.EqualTo(-1));
        }
        [Test] public void PassGuideIsAvailableEvenWithUnfinishedOlLessons()
        {
            var s=new GameState{roleUnlocked=new[]{true,true,true,true}};
            Assert.That(MilestoneTracker.NextGuide(s),Is.EqualTo(6));
            s.paidHires[2]=s.paidHires[3]=1;MilestoneTracker.Evaluate(GameConfig.Load(),s);
            Assert.That(s.tutorial[6].completed,Is.True);Assert.That(s.tutorial[5].completed,Is.False);
            Assert.That(MilestoneTracker.NextGuide(s),Is.EqualTo(7));
        }
    }
}
