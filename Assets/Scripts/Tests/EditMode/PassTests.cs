using System;
using LazyKickers.Core;
using LazyKickers.Simulation;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class PassTests
    {
        GameState Team(int qb=1,int wr=1)=>new GameState {currentLeague=3,highestLeague=3,roleUnlocked=new[]{true,true,true,true},paidHires=new[]{0,0,qb,wr}};
        int Agent(FootballSimulation sim,int role,int ordinal=0)
        {for(int i=0;i<sim.AgentCount;i++)if(sim.Agents[i].id==role*1000+ordinal+1)return i;throw new Exception("Agent not found");}
        void Advance(FootballSimulation sim,int ticks){for(int i=0;i<ticks;i++)sim.Step();}
        FootballSimulation Ready(GameConfig config=null,int qb=1,int wr=1,uint seed=1,int league=3)
        {
            var state=Team(qb,wr);state.currentLeague=league;
            var sim=new FootballSimulation(config??GameConfig.Load(),state,seed);
            int rb=Agent(sim,0);sim.Agents[rb].state=AgentState.Recovering;sim.Agents[rb].stateRemaining=1000;
            for(int i=0;i<wr;i++)
            {int a=Agent(sim,3,i);sim.Agents[a].x=sim.Agents[a].previousX=45;sim.Agents[a].state=AgentState.AwaitPass;}
            sim.Supply.Step(100,.5);return sim;
        }
        int Flying(FootballSimulation sim)
        {
            for(int n=0;n<1000;n++)
            {for(int i=0;i<sim.Balls.Length;i++)if(sim.Balls[i].active && sim.Balls[i].state==BallState.Flying)return i;sim.Step();}
            throw new Exception("No flying pass");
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
        [Test] public void PreparationLastsFiveTicksAndFlightHasNoOwnerOrTackleTarget()
        {
            var sim=Ready();sim.Step();int qb=Agent(sim,2);int slot=sim.Agents[qb].ballSlot;
            Advance(sim,4);Assert.That(sim.Balls[slot].state,Is.EqualTo(BallState.Preparing));
            sim.Step();Assert.That(sim.Balls[slot].state,Is.EqualTo(BallState.Flying));
            Assert.That(sim.Balls[slot].ownerIndex,Is.EqualTo(-1));Assert.That(sim.State.passAttempts,Is.EqualTo(1));
            Assert.That(sim.TackleAttempts,Is.Zero);
        }
        [Test] public void QbWithLongFlightCannotReserveAgainAfterCooldownFinishes()
        {
            var config=GameConfig.Load();config.rules.passSpeed=1;var sim=Ready(config);
            int slot=Flying(sim);Advance(sim,50);int qb=Agent(sim,2);
            Assert.That(sim.Agents[qb].state,Is.EqualTo(AgentState.Waiting));
            Assert.That(sim.Agents[qb].ballSlot,Is.EqualTo(slot));Assert.That(sim.ActiveAttackCount,Is.EqualTo(1));
            Assert.That(sim.State.passAttempts,Is.EqualTo(1));Assert.That(sim.Supply.Inventory,Is.EqualTo(50));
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
        [Test] public void OlderEligibleQbTakesBeforeNewlyReadyRbFromSharedQueue()
        {
            var sim=Ready();while(sim.Supply.TryTake()){}sim.Step();
            int rb=Agent(sim,0);sim.Agents[rb].state=AgentState.Waiting;sim.Agents[rb].stateRemaining=0;
            sim.Supply.Step(2,.5);sim.Step();
            Assert.That(sim.Agents[Agent(sim,2)].state,Is.EqualTo(AgentState.Preparing));
            Assert.That(sim.Agents[rb].ballSlot,Is.EqualTo(-1));Assert.That(sim.Supply.Inventory,Is.Zero);
        }
        [Test] public void FlyingDestinationAndReservedWrStayFixedAfterQbUpgrade()
        {
            var sim=Ready();int slot=Flying(sim);double duration=sim.Balls[slot].flightSeconds;
            sim.State.levels[2]=30;sim.Step();
            Assert.That(sim.Balls[slot].destinationX,Is.EqualTo(45));Assert.That(sim.Balls[slot].flightSeconds,Is.EqualTo(duration));
            Assert.That(sim.Agents[Agent(sim,3)].x,Is.EqualTo(45));
        }
        [Test] public void CatchMissReleasesBothLinksAndReturnsAfterPointFourSeconds()
        {
            var config=GameConfig.Load();config.rules.catchBase=config.rules.catchPerLevel=0;
            var sim=Ready(config);int slot=Flying(sim);
            while(sim.Balls[slot].active)sim.Step();int wr=Agent(sim,3),qb=Agent(sim,2);
            Assert.That(sim.Agents[wr].state,Is.EqualTo(AgentState.Missed));
            Assert.That(sim.Agents[wr].reservedBallSlot,Is.EqualTo(-1));Assert.That(sim.Agents[qb].ballSlot,Is.EqualTo(-1));
            Assert.That(sim.State.coins,Is.Zero);Assert.That(sim.State.catches,Is.Zero);
            Advance(sim,7);Assert.That(sim.Agents[wr].state,Is.EqualTo(AgentState.Missed));
            sim.Step();Assert.That(sim.Agents[wr].state,Is.EqualTo(AgentState.AwaitPass));
        }
        [Test] public void LateOldScoreCannotClearNewQbFlightOrNewWrReservation()
        {
            var c=GameConfig.Load();c.rules.catchBase=1;c.rules.catchPerLevel=0;
            var sim=Ready(c,qb:1,wr:4);int slot=Flying(sim);var old=sim.Balls[slot];
            while(sim.Balls[slot].state==BallState.Flying)sim.Step();int oldOwner=sim.Balls[slot].ownerIndex;
            int newSlot=-1;
            for(int n=0;n<100;n++)
            {sim.Step();newSlot=sim.Agents[Agent(sim,2)].ballSlot;if(newSlot>=0 && newSlot!=slot)break;}
            Assert.That(newSlot,Is.GreaterThanOrEqualTo(0));Assert.That(newSlot,Is.Not.EqualTo(slot));
            var current=sim.Balls[newSlot];sim.Agents[oldOwner].x=100;
            Assert.That(sim.ResolveAttack(old.attackId,old.ballId,AttackResult.Touchdown),Is.True);
            Assert.That(sim.ResolveAttack(old.attackId,old.ballId,AttackResult.Cancelled),Is.False);
            Assert.That(sim.Agents[Agent(sim,2)].ballSlot,Is.EqualTo(newSlot));
            Assert.That(sim.Agents[current.targetWRIndex].reservedBallSlot,Is.EqualTo(newSlot));
        }
        [Test] public void CancelledOrInvalidReceiverPassPaysNothingAndNeverReturnsStock()
        {
            var sim=Ready();int slot=Flying(sim);var ball=sim.Balls[slot];int wr=Agent(sim,3);
            int stock=sim.Supply.Inventory;sim.Agents[wr].state=AgentState.Recovering;sim.Agents[wr].stateRemaining=10;
            sim.Step();Assert.That(sim.ActiveAttackCount,Is.Zero);Assert.That(sim.State.coins,Is.Zero);
            Assert.That(sim.Supply.Inventory,Is.EqualTo(stock));Assert.That(sim.Agents[wr].reservedBallSlot,Is.EqualTo(-1));
            Assert.That(sim.ResolveAttack(ball.attackId,ball.ballId,AttackResult.Touchdown),Is.False);
        }
        void PutGuard(FootballSimulation sim,int index,double x,bool blocked=false,bool cooldown=false)
        {
            sim.Defenders[index].type=2;sim.Defenders[index].lane=0;sim.Defenders[index].x=sim.Defenders[index].homeX=x;
            sim.Defenders[index].blockRemaining=blocked?10:0;sim.Defenders[index].interceptCooldown=cooldown?10:0;
        }
        [TestCase(true,false)] [TestCase(false,true)]
        public void QA08_InvalidGuardDoesNotRollButLaterValidGuardDoes(bool blocked,bool cooldown)
        {
            var sim=Ready();PutGuard(sim,0,15,blocked,cooldown);PutGuard(sim,1,30);
            int slot=Flying(sim);var old=sim.Balls[slot];
            for(int n=0;n<30 && sim.Balls[slot].active;n++)sim.Step();
            Assert.That(sim.InterceptAttempts,Is.EqualTo(1));Assert.That(sim.Interceptions,Is.EqualTo(1));
            Assert.That(sim.Defenders[0].interceptCooldown,blocked?Is.EqualTo(0):Is.GreaterThan(0));
            Assert.That(sim.Defenders[1].interceptCooldown,Is.GreaterThan(0));Assert.That(sim.State.catches,Is.Zero);
            Assert.That(sim.State.coins,Is.Zero);Assert.That(sim.ResolveAttack(old.attackId,old.ballId,AttackResult.Touchdown),Is.False);
        }
        [Test] public void FirstValidGuardAlongSweptSegmentWinsAndOnlyOneRollPerPass()
        {
            var c=GameConfig.Load();c.rules.interceptBase=c.rules.interceptPerDefense=c.rules.interceptPerWRLevel=0;c.rules.interceptMin=c.rules.interceptMax=0;
            c.rules.passSpeed=600;var sim=Ready(c);PutGuard(sim,0,30);PutGuard(sim,1,15);
            int slot=Flying(sim);sim.Step();
            Assert.That(sim.InterceptAttempts,Is.EqualTo(1));Assert.That(sim.Interceptions,Is.Zero);
            Assert.That(sim.Defenders[1].interceptCooldown,Is.GreaterThan(0));Assert.That(sim.Defenders[0].interceptCooldown,Is.Zero);
        }
        [Test] public void CatchAndRbScoreTogetherUsingNormalValues()
        {
            var state=Team(3,3);state.paidHires[0]=2;state.paidHires[1]=3;state.levels[4]=10;
            var sim=new FootballSimulation(GameConfig.Load(),state,12345);Advance(sim,12000);
            Assert.That(state.roleTD[0],Is.GreaterThan(0));Assert.That(state.roleTD[3],Is.GreaterThan(0));
            Assert.That(state.catches,Is.GreaterThan(state.roleTD[3]));Assert.That(state.coins,Is.EqualTo(state.lifetimeTD*30));
            UnityEngine.Debug.Log($"M4_MIXED_SIM seed=12345 seconds=600 RB_TD={state.roleTD[0]} WR_TD={state.roleTD[3]} catches={state.catches} attempts={state.passAttempts}");
        }
    }
}
