using System;
using LazyKickers.Core;
using LazyKickers.Save;
using LazyKickers.Simulation;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class OfflineTests
    {
        static readonly DateTime Origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);
        void Advance(OfflineData data,int ticks){for(int i=0;i<ticks;i++)IncomeSamples.AdvanceTick(data);}
        GameState Rate(long coins,int denominator=1200)
        {
            var s=new GameState();s.offline.observed=true;s.offline.baseCoinsNumerator=coins;s.offline.baseRateDenominatorTicks=denominator;
            s.offline.baseCoinsPerSecond=(double)((decimal)coins*20/denominator);return s;
        }
        [Test] public void UnobservedAndUnderSixtySecondSamplesUseZeroAndSixtySecondFloor()
        {
            var data=new OfflineData();Advance(data,198);IncomeSamples.FreezeRate(data);Assert.That(data.baseCoinsPerSecond,Is.Zero);
            IncomeSamples.RecordBaseReward(data,10,9000000000000000);IncomeSamples.FreezeRate(data);
            Assert.That(data.baseCoinsNumerator,Is.EqualTo(10));Assert.That(data.baseRateDenominatorTicks,Is.EqualTo(1200));
            Assert.That(data.baseCoinsPerSecond,Is.EqualTo(10.0/60).Within(1e-12));
        }
        [Test] public void RateIsMinimumOfLongWindowAndLastSixtySecondsWithBoundedStorage()
        {
            var data=new OfflineData();
            for(int second=0;second<300;second++)
            {Advance(data,20);IncomeSamples.RecordBaseReward(data,second<240?100:10,9000000000000000);}
            IncomeSamples.FreezeRate(data);Assert.That(data.baseCoinsPerSecond,Is.EqualTo(10));
            Assert.That(data.baseCoinsNumerator,Is.EqualTo(600));Assert.That(data.baseRateDenominatorTicks,Is.EqualTo(1200));
            for(int second=0;second<3600;second++){Advance(data,20);IncomeSamples.RecordBaseReward(data,20,9000000000000000);}
            IncomeSamples.FreezeRate(data);Assert.That(data.sampleSeconds,Is.EqualTo(300));Assert.That(data.baseBuckets.Length,Is.EqualTo(300));
            Assert.That(data.baseCoinsPerSecond,Is.EqualTo(20));Assert.That(data.sampleSecond,Is.InRange(0,299));
        }
        [Test] public void IncomeIncreaseUsesLowerLongWindowInsteadOfInstantlyPayingFullNewRate()
        {
            var data=new OfflineData();
            for(int second=0;second<300;second++){Advance(data,20);IncomeSamples.RecordBaseReward(data,second<240?10:100,9000000000000000);}
            IncomeSamples.FreezeRate(data);Assert.That(data.baseCoinsPerSecond,Is.EqualTo(28));
            Assert.That(data.baseRateDenominatorTicks,Is.EqualTo(6000));
        }
        [Test] public void WindowBoundariesDoNotDropAWholeSecondAtFractionalTimes()
        {
            var data=new OfflineData();
            for(int second=0;second<300;second++){Advance(data,20);IncomeSamples.RecordBaseReward(data,1,9000000000000000);}
            Advance(data,10);IncomeSamples.FreezeRate(data);
            Assert.That(data.baseCoinsPerSecond,Is.EqualTo(1));
            Assert.That(data.baseCoinsNumerator,Is.EqualTo(300));Assert.That(data.baseRateDenominatorTicks,Is.EqualTo(6000));
            Advance(data,10);IncomeSamples.FreezeRate(data);
            Assert.That(data.baseCoinsPerSecond,Is.LessThan(1),"The oldest recorded income expires at exactly 300 seconds of age");
        }
        [Test] public void ResetErasesAllCachedAndRationalIncomeWithoutChangingWallet()
        {
            var s=Rate(60);s.coins=s.lifetimeIncome=100;Advance(s.offline,1500);IncomeSamples.RecordBaseReward(s.offline,10,9000000000000000);
            s.offline.ResetSamples();IncomeSamples.FreezeRate(s.offline);
            Assert.That(s.offline.baseCoinsPerSecond,Is.Zero);Assert.That(s.offline.baseRateDenominatorTicks,Is.Zero);
            Assert.That(s.offline.baseCoinsNumerator,Is.Zero);Assert.That(s.offline.sampleTicks,Is.Zero);Assert.That(s.offline.baseBuckets,Is.All.EqualTo(0));
            Assert.That(s.coins,Is.EqualTo(100));
        }
        [Test] public void QA16_TenHoursAreCappedAtEightHoursAndHalfRateWithExactRationalRounding()
        {
            var c=GameConfig.Load();var s=Rate(20); // 20 coins / 60 seconds = exactly one third.
            var q=OfflineCalculator.Quote(c,s,Origin,Origin.AddHours(10),false);
            Assert.That(q.eligibleSeconds,Is.EqualTo(28800));Assert.That(q.coins,Is.EqualTo(4800));
            var legacy=new GameState();legacy.offline.baseCoinsPerSecond=3.5;
            Assert.That(OfflineCalculator.Quote(c,legacy,Origin,Origin.AddHours(10),false).coins,Is.EqualTo(50400));
        }
        [TestCase(0.1,0)] [TestCase(0.5,1)] [TestCase(1.9,3)]
        public void FractionalSecondsAndFinalFloorAreAppliedOnce(double seconds,long expected)
        {
            var q=OfflineCalculator.Quote(GameConfig.Load(),Rate(240),Origin,Origin.AddTicks((long)(seconds*TimeSpan.TicksPerSecond)),false);
            Assert.That(q.coins,Is.EqualTo(expected));
        }
        [Test] public void QA18_ClockRollbackAndManualPauseCannotSubtractOrPay()
        {
            var s=Rate(600);s.coins=s.lifetimeIncome=200;
            string before=Newtonsoft.Json.JsonConvert.SerializeObject(s);
            var backwards=OfflineCalculator.Quote(GameConfig.Load(),s,Origin,Origin.AddDays(-1),false);
            var paused=OfflineCalculator.Quote(GameConfig.Load(),s,Origin,Origin.AddHours(8),true);
            Assert.That(backwards.coins,Is.Zero);Assert.That(backwards.clockReversed,Is.True);Assert.That(paused.coins,Is.Zero);Assert.That(paused.paused,Is.True);
            Assert.That(Newtonsoft.Json.JsonConvert.SerializeObject(s),Is.EqualTo(before),"Quote is pure; publish only after persistence");
        }
        [Test] public void OfflineQuoteSaturatesActualCreditWithoutOverflow()
        {
            var s=Rate(9000000000000000);s.coins=s.lifetimeIncome=9000000000000000-3;
            Assert.That(OfflineCalculator.Quote(GameConfig.Load(),s,Origin,Origin.AddHours(10),false).coins,Is.EqualTo(3));
        }
        [Test] public void NormalScoresPopulateSamplesAndPauseDoesNotAdvanceThem()
        {
            var c=GameConfig.Load();var session=new GameSession(c,new GameState());
            for(int n=0;n<1200;n++)session.Step();IncomeSamples.FreezeRate(session.State.offline);
            Assert.That(session.State.lifetimeTD,Is.EqualTo(5));Assert.That(session.State.offline.baseCoinsNumerator,Is.EqualTo(50));
            Assert.That(session.State.offline.baseCoinsPerSecond,Is.EqualTo(50.0/60).Within(1e-12));
            int ticks=session.State.offline.sampleTicks;session.SetPaused(true);for(int n=0;n<1200;n++)session.Step();
            Assert.That(session.State.offline.sampleTicks,Is.EqualTo(ticks));
        }
    }
}
