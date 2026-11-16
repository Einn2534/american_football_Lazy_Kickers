using LazyKickers.Core;
using LazyKickers.Simulation;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class DefenseTests
    {
        GameState L2(int blockers=0)=>new GameState {currentLeague=2,highestLeague=2,roleUnlocked=new[]{true,true,false,false},paidHires=new[]{0,blockers,0,0}};
        void Advance(FootballSimulation sim,int ticks){for(int i=0;i<ticks;i++)sim.Step();}
        [Test] public void DefenseTypesAreEvenlyPlacedInThreeLanesAndRespectHomeLimits()
        {
            var c=GameConfig.Load();var s=L2();s.currentLeague=s.highestLeague=8;
            var sim=new FootballSimulation(c,s);Assert.That(sim.DefenseCount,Is.EqualTo(30));
            for(int lane=0;lane<3;lane++)
            {
                for(int n=0;n<10;n++)
                {
                    var d=sim.Defenders[lane*10+n];
                    Assert.That(d.lane,Is.EqualTo(lane));Assert.That(d.x,Is.EqualTo(25+65.0*n/9).Within(1e-9));
                    Assert.That(d.type,Is.EqualTo(n<4?0:n<8?1:2));
                }
            }
            Advance(sim,40);
            for(int n=0;n<500;n++)
            {
                sim.Agents[0].x=sim.Defenders[0].homeX+7;sim.Agents[0].immunitySeconds=1;sim.Step();
                foreach(var d in sim.Defenders)if(d.id>0)Assert.That(d.x,Is.InRange(d.homeX-c.rules.defenseRoam,System.Math.Min(95,d.homeX+c.rules.defenseRoam)));
            }
        }
        [Test] public void NonCarriersAreNeverTackledAndAbsentHoldersReturnDefenseHome()
        {
            var sim=new FootballSimulation(GameConfig.Load(),L2());sim.Agents[0].x=55;
            Advance(sim,39);Assert.That(sim.TackleAttempts,Is.Zero);Assert.That(sim.RandomDrawCount,Is.Zero);
            sim.Defenders[0].x=49;sim.Agents[0].x=5;Advance(sim,20);
            Assert.That(sim.Defenders[0].x,Is.EqualTo(55).Within(1e-9));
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
        [Test] public void BlockEndsWithResistanceAndOneSecondOlRest()
        {
            var c=GameConfig.Load();var sim=new FootballSimulation(c,L2(1));sim.Agents[1].x=55;sim.Step();
            Assert.That(sim.State.blocks,Is.EqualTo(1));Advance(sim,29);
            Assert.That(sim.Agents[1].state,Is.EqualTo(AgentState.Recovering));
            Assert.That(sim.Agents[1].stateRemaining,Is.EqualTo(1).Within(1e-9));
            Assert.That(sim.Defenders[0].resistanceRemaining,Is.EqualTo(.8).Within(1e-9));
            Advance(sim,19);Assert.That(sim.State.blocks,Is.EqualTo(1));
            Assert.That(sim.Agents[1].state,Is.EqualTo(AgentState.Recovering));
            sim.Step();Assert.That(sim.State.blocks,Is.EqualTo(2));
        }
        [Test] public void SameLaneOlsCannotReserveTheSameDefenseAndTimeoutReleases()
        {
            var c=GameConfig.Load();var sim=new FootballSimulation(c,L2(4));sim.Step();
            Assert.That(sim.Agents[1].targetDefense,Is.EqualTo(0));Assert.That(sim.Agents[4].targetDefense,Is.EqualTo(-1));
            sim.Agents[1].x=-1000;sim.Agents[1].reservationSeconds=7.99;
            sim.Step();Assert.That(sim.Agents[1].reservationSeconds,Is.EqualTo(0));
            sim.RebuildField();foreach(var d in sim.Defenders)if(d.id>0)Assert.That(d.reservedBy,Is.EqualTo(-1));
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
        [Test] public void ReservationTimesOutAtExactlyEightSecondsFromZero()
        {
            var c=GameConfig.Load();c.roles[1].baseSpeed=.01f;
            var sim=new FootballSimulation(c,L2(1));sim.Agents[1].x=-1000;sim.Step();
            Advance(sim,159);Assert.That(sim.Agents[1].reservationSeconds,Is.EqualTo(7.95).Within(1e-9));
            sim.Step();Assert.That(sim.Agents[1].reservationSeconds,Is.Zero);
            Assert.That(sim.Agents[1].targetDefense,Is.EqualTo(0));
        }
        [Test] public void QA03_RealDefenseContactAtGoalStillPaysOneTd()
        {
            var sim=new FootballSimulation(GameConfig.Load(),L2());Advance(sim,40);
            sim.Agents[0].x=99.4;sim.Defenders[0].x=sim.Defenders[0].homeX=100;sim.Step();
            Assert.That(sim.State.lifetimeTD,Is.EqualTo(1));Assert.That(sim.State.coins,Is.EqualTo(20));
            Assert.That(sim.TackleAttempts,Is.Zero);
        }
        [Test] public void FixedSeedReplaysEconomyAndBlockersImproveL2Success()
        {
            var c=GameConfig.Load();var left=L2();left.paidHires[0]=11;
            var right=L2(3);right.paidHires[0]=11;
            var a=new FootballSimulation(c,left,12345);var replay=new FootballSimulation(c,L2(),12345);
            replay.State.paidHires[0]=11;replay.SyncRoster();var b=new FootballSimulation(c,right,12345);
            Advance(a,24000);Advance(replay,24000);Advance(b,24000);
            Assert.That(a.State.coins,Is.EqualTo(replay.State.coins));Assert.That(a.RandomDrawCount,Is.EqualTo(replay.RandomDrawCount));
            Assert.That(b.State.blocks,Is.GreaterThan(0));Assert.That(b.State.lifetimeTD,Is.GreaterThan(a.State.lifetimeTD));
            UnityEngine.Debug.Log($"M3_OL_COMPARISON seed=12345 simulatedSeconds=1200 noOL_TD={a.State.lifetimeTD} OL3_TD={b.State.lifetimeTD} blocks={b.State.blocks}");
        }
    }
}
