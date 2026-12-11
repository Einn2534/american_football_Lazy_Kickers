using System;
using LazyKickers.Core;
using LazyKickers.Simulation;
using NUnit.Framework;
namespace LazyKickers.Tests
{
    // Selected boundary contracts, not a replacement for real Player/time/performance evidence.
    public sealed class CoreBoundaryTests
    {
        FootballSimulation Fresh()=>new FootballSimulation(GameConfig.Load(),new GameState());
        GameState L2(int blockers=0)=>new GameState{currentLeague=2,highestLeague=2,roleUnlocked=new[]{true,true,false,false},paidHires=new[]{0,blockers,0,0}};
        GameState Team(int qb=1,int wr=1)=>new GameState{currentLeague=3,highestLeague=3,roleUnlocked=new[]{true,true,true,true},paidHires=new[]{0,0,qb,wr}};
        void Advance(FootballSimulation sim,int ticks){for(int i=0;i<ticks;i++)sim.Step();}
        int Agent(FootballSimulation sim,int role,int ordinal=0){for(int i=0;i<sim.AgentCount;i++)if(sim.Agents[i].id==role*1000+ordinal+1)return i;throw new Exception("Agent not found");}
        FootballSimulation Ready(GameConfig config=null,int qb=1,int wr=1,uint seed=1,int league=3)
        {
            var state=Team(qb,wr);state.currentLeague=league;var sim=new FootballSimulation(config??GameConfig.Load(),state,seed);
            int rb=Agent(sim,0);sim.Agents[rb].state=AgentState.Recovering;sim.Agents[rb].stateRemaining=1000;
            for(int i=0;i<wr;i++){int a=Agent(sim,3,i);sim.Agents[a].x=sim.Agents[a].previousX=45;sim.Agents[a].state=AgentState.AwaitPass;}
            sim.Supply.Step(100,.5);return sim;
        }
        int Flying(FootballSimulation sim){for(int n=0;n<1000;n++){for(int i=0;i<sim.Balls.Length;i++)if(sim.Balls[i].active&&sim.Balls[i].state==BallState.Flying)return i;sim.Step();}throw new Exception("No flying pass");}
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

        [Test] public void QA05_QbWithoutWrNeverOccupiesBallsAndRbKeepsScoring()
        {
            var state=Team(20,0);state.currentLeague=1;
            var sim=new FootballSimulation(GameConfig.Load(),state);Advance(sim,12000);
            Assert.That(state.roleTD[0],Is.EqualTo(57));Assert.That(state.passAttempts,Is.Zero);
            for(int i=0;i<20;i++)Assert.That(sim.Agents[Agent(sim,2,i)].ballSlot,Is.EqualTo(-1));
            Assert.That(sim.Supply.Inventory,Is.EqualTo(50));
        }

        [Test] public void QA06_TwoSameLaneQbsReserveOnlyOneWrAndOneBall()
        {
            var sim=Ready(qb:4);sim.Step();
            int first=Agent(sim,2),second=Agent(sim,2,3),wr=Agent(sim,3);
            Assert.That(sim.Agents[first].state,Is.EqualTo(AgentState.Preparing));
            Assert.That(sim.Agents[wr].reservedBallSlot,Is.EqualTo(sim.Agents[first].ballSlot));
            Assert.That(sim.Agents[second].ballSlot,Is.EqualTo(-1));Assert.That(sim.ActiveAttackCount,Is.EqualTo(1));
            Assert.That(sim.Supply.Inventory,Is.EqualTo(49));Advance(sim,3);
            Assert.That(sim.ActiveAttackCount,Is.EqualTo(1));Assert.That(sim.Supply.Inventory,Is.EqualTo(49));
        }

        [Test] public void QA05_AllWrReservedStillAllowsRbToTakeAndScore()
        {
            var c=GameConfig.Load();c.rules.passSpeed=1;var sim=Ready(c,qb:4,league:1);
            int rb=Agent(sim,0);sim.Agents[rb].state=AgentState.Waiting;sim.Agents[rb].stateRemaining=0;
            Advance(sim,600);
            Assert.That(sim.State.roleTD[0],Is.GreaterThanOrEqualTo(2));Assert.That(sim.State.passAttempts,Is.EqualTo(1));
            int reserved=sim.Agents[Agent(sim,3)].reservedBallSlot;
            Assert.That(reserved,Is.GreaterThanOrEqualTo(0));Assert.That(sim.Balls[reserved].state,Is.EqualTo(BallState.Flying));
            Assert.That(sim.Agents[Agent(sim,2,3)].ballSlot,Is.EqualTo(-1));
        }

        [Test] public void M3_QA08_BlockStartsBeforeTackleAndLocksBothParticipants()
        {
            var sim=new FootballSimulation(GameConfig.Load(),L2(1));Advance(sim,40);
            sim.Agents[0].x=54.4;sim.Agents[1].x=55;sim.Defenders[0].x=55;
            sim.Step();Assert.That(sim.Agents[1].state,Is.EqualTo(AgentState.Blocking));
            Assert.That(sim.Defenders[0].blockRemaining,Is.EqualTo(1.45).Within(1e-9));
            Assert.That(sim.State.blocks,Is.EqualTo(1));Assert.That(sim.TackleAttempts,Is.Zero);
            double olX=sim.Agents[1].x,defenseX=sim.Defenders[0].x;
            sim.State.levels[1]=30;sim.Step();
            Assert.That(sim.Defenders[0].blockRemaining,Is.EqualTo(1.4).Within(1e-9));
            Assert.That(sim.Agents[1].x,Is.EqualTo(olX));Assert.That(sim.Defenders[0].x,Is.EqualTo(defenseX));
        }

        [TestCase(3, 0, 1.45)]
        [TestCase(6, 1, 2.05)]
        [TestCase(9, 2, 2.35)]
        [TestCase(40, 13, 3.01)]
        public void ExtraBlockersInTheSameLaneExtendOneBlock(int count, int supporters, double expected)
        {
            var sim = new FootballSimulation(GameConfig.Load(), L2(count));
            for (int i = 1; i < sim.AgentCount; i++) sim.Agents[i].x = sim.Agents[i].previousX = 54;
            sim.Step();

            Assert.That(sim.Defenders[0].blockRemaining, Is.EqualTo(expected).Within(.001));
            Assert.That(sim.Defenders[0].blockSupporters, Is.EqualTo(supporters));
            Assert.That(sim.State.blocks, Is.EqualTo(3), "One block per defender");
            if (supporters > 0)
            {
                int helper = Agent(sim, 1, 3);
                sim.Step();
                Assert.That(sim.Agents[helper].supportingBlock, Is.True);
                Assert.That(sim.Defenders[0].blockRemaining, Is.EqualTo(expected - .05).Within(.001));
                while (sim.Defenders[0].blockRemaining > 0) sim.Step();
                Assert.That(sim.Defenders[0].resistanceRemaining, Is.EqualTo(.8).Within(.001));
                Assert.That(sim.Defenders[0].blockSupporters, Is.Zero);
            }
        }

        [Test] public void LiveHireJoinsAnExistingBlockAndRebuildClearsItsSupport()
        {
            var sim = new FootballSimulation(GameConfig.Load(), L2(3));
            for (int i = 1; i < sim.AgentCount; i++) sim.Agents[i].x = 54;
            sim.Step();
            Assert.That(sim.Defenders[0].blockRemaining, Is.EqualTo(1.45).Within(.001));

            sim.State.paidHires[1]++;
            sim.SyncRoster();
            sim.Agents[Agent(sim, 1, 3)].x = 52;
            sim.Step();
            Assert.That(sim.Defenders[0].blockRemaining, Is.EqualTo(2.00).Within(.001));
            Assert.That(sim.Defenders[1].blockRemaining, Is.EqualTo(1.40).Within(.001));
            sim.RebuildField();
            Assert.That(sim.Defenders[0].blockSupporters, Is.Zero);
            Assert.That(sim.Agents[Agent(sim, 1, 3)].supportingBlock, Is.False);
        }

        [Test] public void QA09_SameAttackCannotRerollSameDefenderAfterCooldown()
        {
            var sim=new FootballSimulation(GameConfig.Load(),L2());Advance(sim,40);
            sim.Agents[0].x=54.4;sim.Step();
            Assert.That(sim.TackleAttempts,Is.EqualTo(1));Assert.That(sim.Breakthroughs,Is.EqualTo(1));
            Assert.That(sim.Agents[0].immunitySeconds,Is.EqualTo(.4));Assert.That(sim.Defenders[0].tackleCooldown,Is.EqualTo(1.5));
            for(int n=0;n<80;n++){sim.Agents[0].x=sim.Defenders[0].x-.6;sim.Step();}
            Assert.That(sim.RandomDrawCount,Is.EqualTo(1));Assert.That(sim.TackleAttempts,Is.EqualTo(1));
            Assert.That(sim.Defenders[0].tackleCooldown,Is.Zero);
        }

        [Test] public void FieldRebuildCancelsFlyingPassWithoutRewardOrStaleReservation()
        {
            var sim=Ready();int slot=Flying(sim);var ball=sim.Balls[slot];long coins=sim.State.coins,td=sim.State.lifetimeTD;
            sim.State.currentLeague=1;sim.RebuildField();
            Assert.That(sim.ActiveAttackCount,Is.Zero);
            Assert.That(sim.ResolveAttack(ball.attackId,ball.ballId,AttackResult.Touchdown),Is.False);
            for(int i=0;i<sim.AgentCount;i++){var a=sim.Agents[i];Assert.That(a.linkedAttack.sequence,Is.Zero);Assert.That(a.reservedBallSlot,Is.EqualTo(-1));}
            Assert.That(sim.State.coins,Is.EqualTo(coins));Assert.That(sim.State.lifetimeTD,Is.EqualTo(td));
        }
        [Test] public void WalletCapCreditsOnlyActualMoneyButKeepsSpecifiedBaseRewardSample()
        {
            var sim=Fresh();long cap=sim.Config.rules.moneyCap;sim.State.coins=sim.State.lifetimeIncome=cap-1;
            Advance(sim,200);
            Assert.That(sim.State.coins,Is.EqualTo(cap));Assert.That(sim.State.lifetimeIncome,Is.EqualTo(cap));
            Assert.That(sim.State.leagues[0].earnedCoins,Is.EqualTo(1));Assert.That(sim.State.seasonIncome,Is.EqualTo(1));
            Assert.That(sim.State.lifetimeTD,Is.EqualTo(1));long basis=0;foreach(var value in sim.State.offline.baseBuckets)basis+=value;
            Assert.That(basis,Is.EqualTo(10),"Spec10/18 samples pre-cheer baseReward independently from the clipped wallet deposit");
        }
        [Test] public void PermanentPackDoublesMatchIncomeOnlyAndNeverStacksWithAdBoost()
        {
            var sim=Fresh();sim.State.adFreeBoostOwned=true;sim.State.adBoostRemaining=7200;long before=sim.State.coins;
            Advance(sim,200);
            Assert.That(sim.State.lifetimeTD,Is.EqualTo(1));long basis=0;foreach(var value in sim.State.offline.baseBuckets)basis+=value;
            Assert.That(basis,Is.EqualTo(sim.BaseTouchdownReward(0)),"Offline income samples the reward before the pack's 2x");
            Assert.That(sim.State.coins-before,Is.EqualTo(basis*2),"Pack 2x and ad 2x are one multiplier, never 4x");
        }
    }
}
