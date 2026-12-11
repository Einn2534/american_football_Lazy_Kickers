using System;
using LazyKickers.Core;

namespace LazyKickers.Economy
{
    public enum PurchaseKind { Hire, Upgrade }
    public enum PurchaseAmount { Max = 0, One = 1, Ten = 10 }
    public enum PurchaseReason { Available, Locked, Limit, Insufficient, Invalid }
    public readonly struct PurchaseQuote
    {
        public readonly int count;
        public readonly long cost, nextCost;
        public readonly PurchaseReason reason;
        public PurchaseQuote(int count, long cost, long nextCost, PurchaseReason reason)
        {
            this.count = count;
            this.cost = cost;
            this.nextCost = nextCost;
            this.reason = reason;
        }
    }
    public sealed class EconomyService
    {
        readonly GameConfig config;
        public EconomyService(GameConfig config) { this.config = config; }

        static int MetaTier(GameState state, int slot)
            => state?.metaTiers != null && slot >= 0 && slot < state.metaTiers.Length ? state.metaTiers[slot] : 0;

        public static long GetUpgradePrice(GameConfig config, int index, int level, int discountTier)
        {
            if (config?.upgrades == null || index < 0 || index >= config.upgrades.Length || level < 0) return 0;
            long[] prices = config.upgrades[index].prices;
            if (prices == null || prices.Length == 0) return 0;
            if (discountTier <= 0 && level < prices.Length) return prices[level];
            double raw = level < prices.Length
                ? prices[level]
                : prices[prices.Length - 1] * Math.Pow(1.25, level - prices.Length + 1);
            double discounted = raw * PrestigePreview.CostDiscountFactor(discountTier);
            long cap = config.rules != null && config.rules.moneyCap > 0 ? config.rules.moneyCap : long.MaxValue;
            if (double.IsNaN(discounted) || double.IsInfinity(discounted) || discounted >= cap) return cap;
            return Math.Max(1L, (long)Math.Round(discounted));
        }

        public static long GetRolePrice(GameConfig config, int index, int count, int discountTier)
        {
            if (config?.roles == null || index < 0 || index >= config.roles.Length || count < 0) return 0;
            long[] prices = config.roles[index].prices;
            if (prices == null || count >= prices.Length) return 0;
            if (discountTier <= 0) return prices[count];
            double discounted = prices[count] * PrestigePreview.CostDiscountFactor(discountTier);
            long cap = config.rules != null && config.rules.moneyCap > 0 ? config.rules.moneyCap : long.MaxValue;
            if (double.IsNaN(discounted) || double.IsInfinity(discounted) || discounted >= cap) return cap;
            return Math.Max(1L, (long)Math.Round(discounted));
        }

        public PurchaseQuote Quote(GameState state, PurchaseKind kind, int index, PurchaseAmount amount)
        {
            if (state == null || (kind != PurchaseKind.Hire && kind != PurchaseKind.Upgrade)
                || index < 0 || index >= (kind == PurchaseKind.Hire ? 4 : 6)
                || (amount != PurchaseAmount.One && amount != PurchaseAmount.Ten && amount != PurchaseAmount.Max))
                return new PurchaseQuote(0, 0, 0, PurchaseReason.Invalid);

            bool hire = kind == PurchaseKind.Hire;
            int discountTier = MetaTier(state, 0);
            int maxLevelTier = MetaTier(state, 7);
            int maxCount = hire
                ? config.roles[index].prices.Length
                : PrestigePreview.MaxUpgradeLevel(config.upgrades[index].maxLevel, maxLevelTier);
            int purchased = hire ? state.paidHires[index] : state.levels[index];
            if (purchased < 0 || purchased > maxCount) return new PurchaseQuote(0, 0, 0, PurchaseReason.Invalid);

            long nextPrice = purchased < maxCount
                ? (hire ? GetRolePrice(config, index, purchased, discountTier) : GetUpgradePrice(config, index, purchased, discountTier))
                : 0;
            if ((hire || index < 4) && !state.roleUnlocked[index])
                return new PurchaseQuote(0, 0, nextPrice, PurchaseReason.Locked);
            if (purchased == maxCount)
                return new PurchaseQuote(0, 0, 0, PurchaseReason.Limit);

            int limit = amount == PurchaseAmount.Max ? maxCount - purchased : Math.Min((int)amount, maxCount - purchased);
            long cost = 0;
            int count = 0;
            while (count < limit)
            {
                long stepPrice = hire
                    ? GetRolePrice(config, index, purchased + count, discountTier)
                    : GetUpgradePrice(config, index, purchased + count, discountTier);
                if (stepPrice <= 0 || stepPrice > state.coins - cost) break;
                cost += stepPrice;
                count++;
            }
            return new PurchaseQuote(count, cost, nextPrice, count > 0 ? PurchaseReason.Available : PurchaseReason.Insufficient);
        }

        public bool TryPurchase(GameState state, PurchaseKind kind, int index, PurchaseAmount amount, out PurchaseQuote receipt)
        {
            receipt = Quote(state, kind, index, amount);
            if (receipt.reason != PurchaseReason.Available) return false;
            state.coins -= receipt.cost;
            if (kind == PurchaseKind.Hire) state.paidHires[index] += receipt.count;
            else state.levels[index] += receipt.count;
            state.offline.ResetSamples();
            return true;
        }

        public PurchaseQuote QuoteMilestone(GameState state, int index)
        {
            if (state == null || config?.milestones == null || state.milestonesPurchased == null
                || index < 0 || index >= config.milestones.Length || index >= state.milestonesPurchased.Length)
                return new PurchaseQuote(0, 0, 0, PurchaseReason.Invalid);

            var definition = config.milestones[index];
            if (definition == null || definition.price <= 0)
                return new PurchaseQuote(0, 0, 0, PurchaseReason.Invalid);
            if (state.milestonesPurchased[index])
                return new PurchaseQuote(0, 0, 0, PurchaseReason.Limit);
            if (!MilestoneTracker.IsMilestoneUnlocked(config, state, index))
                return new PurchaseQuote(0, 0, definition.price, PurchaseReason.Locked);
            if (state.coins < definition.price)
                return new PurchaseQuote(0, 0, definition.price, PurchaseReason.Insufficient);
            return new PurchaseQuote(1, definition.price, definition.price, PurchaseReason.Available);
        }

        public bool TryPurchaseMilestone(GameState state, int index)
            => TryPurchaseMilestone(state, index, out _);

        public bool TryPurchaseMilestone(GameState state, int index, out PurchaseQuote receipt)
        {
            receipt = QuoteMilestone(state, index);
            if (receipt.reason != PurchaseReason.Available) return false;
            state.coins -= receipt.cost;
            state.milestonesPurchased[index] = true;
            state.offline.ResetSamples();
            return true;
        }
    }
}
