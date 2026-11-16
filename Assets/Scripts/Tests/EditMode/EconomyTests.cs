using LazyKickers.Core;
using LazyKickers.Economy;
using LazyKickers.Simulation;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class EconomyTests
    {
        GameState Funded() => new GameState { coins=100000000, lifetimeIncome=100000000, roleUnlocked=new[] {true,true,true,true} };
        [TestCase(PurchaseKind.Hire,0)] [TestCase(PurchaseKind.Hire,1)] [TestCase(PurchaseKind.Hire,2)] [TestCase(PurchaseKind.Hire,3)]
        [TestCase(PurchaseKind.Upgrade,0)] [TestCase(PurchaseKind.Upgrade,1)] [TestCase(PurchaseKind.Upgrade,2)]
        [TestCase(PurchaseKind.Upgrade,3)] [TestCase(PurchaseKind.Upgrade,4)] [TestCase(PurchaseKind.Upgrade,5)]
        public void QA10_IndividualTenAndMaxHaveIdenticalCosts(PurchaseKind kind,int index)
        {
            var economy=new EconomyService(GameConfig.Load()); var single=Funded(); var ten=Funded(); var max=Funded();
            while(economy.TryPurchase(single,kind,index,PurchaseAmount.One,out _)) {}
            while(economy.TryPurchase(ten,kind,index,PurchaseAmount.Ten,out _)) {}
            Assert.That(economy.TryPurchase(max,kind,index,PurchaseAmount.Max,out _),Is.True);
            Assert.That(single.coins,Is.EqualTo(ten.coins)); Assert.That(single.coins,Is.EqualTo(max.coins));
            long coins=max.coins;
            Assert.That(economy.TryPurchase(max,kind,index,PurchaseAmount.Max,out var last),Is.False);
            Assert.That(last.reason,Is.EqualTo(PurchaseReason.Limit)); Assert.That(max.coins,Is.EqualTo(coins));
        }
        [Test] public void RepeatedCommandsCannotOverdrawOrClearAnActiveBall()
        {
            var c=GameConfig.Load(); var state=new GameState {coins=100,lifetimeIncome=100};
            var session=new GameSession(c,state); for(int i=0;i<40;i++)session.Step();
            var active=session.Simulation.Balls[session.Simulation.Agents[0].ballSlot];
            for(int i=0;i<30;i++)session.EnqueuePurchase(PurchaseKind.Hire,0,PurchaseAmount.Ten);
            session.Step();
            Assert.That(state.paidHires[0],Is.EqualTo(2)); Assert.That(state.coins,Is.EqualTo(35));
            Assert.That(session.Simulation.AgentCount,Is.EqualTo(3));
            Assert.That(session.Simulation.Balls[session.Simulation.Agents[0].ballSlot].attackId,Is.EqualTo(active.attackId));
            Assert.That(session.Simulation.ActiveAttackCount,Is.EqualTo(1));
        }
        [Test] public void LockedRoleAndUnaffordablePurchaseChangeNothing()
        {
            var economy=new EconomyService(GameConfig.Load()); var state=new GameState {coins=29,lifetimeIncome=29};
            Assert.That(economy.TryPurchase(state,PurchaseKind.Hire,0,PurchaseAmount.Ten,out var quote),Is.False);
            Assert.That(quote.reason,Is.EqualTo(PurchaseReason.Insufficient));
            Assert.That(economy.TryPurchase(state,PurchaseKind.Hire,1,PurchaseAmount.Max,out quote),Is.False);
            Assert.That(quote.reason,Is.EqualTo(PurchaseReason.Locked)); Assert.That(state.coins,Is.EqualTo(29));
        }
        [Test] public void OnlyRosterAndQbUpgradeResetObservedIncome()
        {
            var economy=new EconomyService(GameConfig.Load()); var state=Funded();
            state.offline.baseCoinsPerSecond=10; state.offline.observed=true;
            economy.TryPurchase(state,PurchaseKind.Upgrade,0,PurchaseAmount.One,out _);
            Assert.That(state.offline.observed,Is.True);
            economy.TryPurchase(state,PurchaseKind.Upgrade,2,PurchaseAmount.One,out _);
            Assert.That(state.offline.observed,Is.False); Assert.That(state.offline.baseCoinsPerSecond,Is.Zero);
        }
    }
}
