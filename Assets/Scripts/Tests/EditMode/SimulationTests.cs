using LazyKickers.Core;
using LazyKickers.Simulation;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class SimulationTests
    {
        FootballSimulation Fresh() => new FootballSimulation(GameConfig.Load(), new GameState());
        [Test] public void QA01_FirstTDWithinTwelveSecondsAndContinuesForTenSimulatedMinutes()
        {
            var sim = Fresh();
            for (int i = 0; i < 12000; i++) sim.Step();
            Assert.That(sim.FirstTDSeconds, Is.InRange(9.85, 10.05));
            Assert.That(sim.State.lifetimeTD, Is.EqualTo(57));
            Assert.That(sim.State.coins, Is.EqualTo(sim.State.lifetimeTD * 10));
            Assert.That(sim.State.leagues[0].earnedCoins, Is.EqualTo(sim.State.coins));
            Assert.That(sim.Supply.Inventory, Is.InRange(0, 50));
        }
        [Test] public void CelebrationAndRestUseExactlyTwelveAndFortyTicks()
        {
            var sim = Fresh(); var times = new System.Collections.Generic.List<double>();
            sim.Touchdown += _ => times.Add(sim.Seconds);
            for (int i = 0; i < 620; i++) sim.Step();
            Assert.That(times.Count, Is.EqualTo(3));
            Assert.That(times[0], Is.EqualTo(9.9).Within(.000001));
            Assert.That(times[1], Is.EqualTo(20.4).Within(.000001));
            Assert.That(times[2], Is.EqualTo(30.9).Within(.000001));
        }
        [Test] public void QA02_DuplicateScoreAndOldGenerationCannotCredit()
        {
            var sim = Fresh();
            for (int i = 0; i < 40; i++) sim.Step();
            var ball = sim.Balls[sim.Agents[0].ballSlot];
            Assert.That(sim.ResolveAttack(ball.attackId, ball.ballId, AttackResult.Touchdown), Is.False);
            sim.Agents[0].x = 100;
            Assert.That(sim.ResolveAttack(ball.attackId, ball.ballId, AttackResult.Touchdown), Is.True);
            Assert.That(sim.ResolveAttack(ball.attackId, ball.ballId, AttackResult.Touchdown), Is.False);
            Assert.That(sim.State.coins, Is.EqualTo(10));
            Assert.That(sim.State.lifetimeTD, Is.EqualTo(1));
            Assert.That(sim.State.leagues[0].td, Is.EqualTo(1));
            sim.RebuildField();
            Assert.That(sim.ResolveAttack(ball.attackId, ball.ballId, AttackResult.Touchdown), Is.False);
            Assert.That(sim.State.coins, Is.EqualTo(10));
        }
        [Test] public void QA03_GoalWinsEvenWhenFailureNotificationArrivesFirstAtBoundary()
        {
            var sim = Fresh(); for (int i = 0; i < 40; i++) sim.Step();
            var ball = sim.Balls[sim.Agents[0].ballSlot]; sim.Agents[0].x = 100;
            Assert.That(sim.ResolveAttack(ball.attackId, ball.ballId, AttackResult.Failed), Is.True);
            Assert.That(sim.ResolveAttack(ball.attackId, ball.ballId, AttackResult.Touchdown), Is.False);
            Assert.That(sim.State.coins, Is.EqualTo(10));
            Assert.That(sim.State.leagues[0].td, Is.EqualTo(1));
        }
        [Test] public void QA04_FullStockCannotAccumulateBacklog()
        {
            var supply = new SupplyAccumulator(50);
            for (int i = 0; i < 2000; i++) supply.Step(.05, .5);
            Assert.That(supply.Inventory, Is.EqualTo(50)); double gauge = supply.Gauge;
            for (int i = 0; i < 720000; i++) supply.Step(.05, 15);
            Assert.That(supply.Inventory, Is.EqualTo(50)); Assert.That(supply.Gauge, Is.EqualTo(gauge));
            Assert.That(supply.TryTake(), Is.True); supply.Step(.05, .5);
            Assert.That(supply.Inventory, Is.EqualTo(49));
            for (int i = 0; i < 39; i++) supply.Step(.05, .5);
            Assert.That(supply.Inventory, Is.EqualTo(50));
        }
        [Test] public void CancelAtGoalPaysNothing()
        {
            var sim = Fresh(); for (int i = 0; i < 40; i++) sim.Step();
            var ball = sim.Balls[sim.Agents[0].ballSlot]; sim.Agents[0].x = 100;
            Assert.That(sim.ResolveAttack(ball.attackId, ball.ballId, AttackResult.Cancelled), Is.True);
            Assert.That(sim.State.coins, Is.Zero);
        }
        [Test] public void CurrencySaturatesWithoutOverflow()
        {
            const long cap = 9000000000000000;
            Assert.That(Amount.Add(cap - 3, long.MaxValue, cap), Is.EqualTo(cap));
            var sim = Fresh(); sim.State.coins = sim.State.lifetimeIncome = cap - 1;
            for (int i = 0; i < 200; i++) sim.Step();
            Assert.That(sim.State.coins, Is.EqualTo(cap));
            Assert.That(sim.State.leagues[0].earnedCoins, Is.EqualTo(1));
            Assert.That(sim.State.lifetimeIncome, Is.EqualTo(cap));
            Assert.That(sim.State.lifetimeTD, Is.EqualTo(1));
        }
        [Test] public void ClockCarriesRemainderButDiscardsPausedTime()
        {
            var clock = new SimulationClock(GameConfig.Load().rules); int ticks = 0;
            Assert.That(clock.Advance(.4, () => ticks++), Is.EqualTo(5));
            Assert.That(clock.Advance(0, () => ticks++), Is.EqualTo(3));
            clock.SetPaused(true); clock.Advance(600, () => ticks++);
            clock.SetPaused(false); clock.Advance(.049, () => ticks++); Assert.That(ticks, Is.EqualTo(8));
            clock.Advance(.001, () => ticks++); Assert.That(ticks, Is.EqualTo(9));
            clock.Advance(600, () => ticks++); Assert.That(ticks, Is.EqualTo(9));
        }
    }
}
