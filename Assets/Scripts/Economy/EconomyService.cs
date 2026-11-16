using System;
using LazyKickers.Core;

namespace LazyKickers.Economy
{
    public enum PurchaseKind { Hire, Upgrade }
    public enum PurchaseAmount { Max=0, One=1, Ten=10 }
    public enum PurchaseReason { Available, Locked, Limit, Insufficient, Invalid }
    public readonly struct PurchaseQuote
    {
        public readonly int count;
        public readonly long cost, nextCost;
        public readonly PurchaseReason reason;
        public PurchaseQuote(int count,long cost,long nextCost,PurchaseReason reason) { this.count=count; this.cost=cost; this.nextCost=nextCost; this.reason=reason; }
    }
    public sealed class EconomyService
    {
        readonly GameConfig config;
        public EconomyService(GameConfig config) { this.config=config; }
        public PurchaseQuote Quote(GameState state,PurchaseKind kind,int index,PurchaseAmount amount)
        {
            if ((kind!=PurchaseKind.Hire && kind!=PurchaseKind.Upgrade) || index<0 || index>=(kind==PurchaseKind.Hire?4:6) ||
                (amount!=PurchaseAmount.One && amount!=PurchaseAmount.Ten && amount!=PurchaseAmount.Max)) return new PurchaseQuote(0,0,0,PurchaseReason.Invalid);
            bool hire=kind==PurchaseKind.Hire;
            long[] prices=hire?config.roles[index].prices:config.upgrades[index].prices;
            int purchased=hire?state.paidHires[index]:state.levels[index];
            if (purchased<0 || purchased>prices.Length) return new PurchaseQuote(0,0,0,PurchaseReason.Invalid);
            if ((hire || index<4) && !state.roleUnlocked[index]) return new PurchaseQuote(0,0,purchased<prices.Length?prices[purchased]:0,PurchaseReason.Locked);
            if (purchased==prices.Length) return new PurchaseQuote(0,0,0,PurchaseReason.Limit);
            int limit=amount==PurchaseAmount.Max?prices.Length-purchased:Math.Min((int)amount,prices.Length-purchased);
            long cost=0; int count=0;
            while (count<limit && prices[purchased+count]<=state.coins-cost) { cost+=prices[purchased+count]; count++; }
            return new PurchaseQuote(count,cost,prices[purchased],count>0?PurchaseReason.Available:PurchaseReason.Insufficient);
        }
        public bool TryPurchase(GameState state,PurchaseKind kind,int index,PurchaseAmount amount,out PurchaseQuote receipt)
        {
            receipt=Quote(state,kind,index,amount);
            if (receipt.reason!=PurchaseReason.Available) return false;
            state.coins-=receipt.cost;
            if (kind==PurchaseKind.Hire) state.paidHires[index]+=receipt.count;
            else state.levels[index]+=receipt.count;
            if (kind==PurchaseKind.Hire || index==2) state.offline.ResetSamples();
            return true;
        }
    }
}
