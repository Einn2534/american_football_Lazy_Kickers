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

        /// <summary>C3 (scouting discount): -8% per level on every hire and upgrade.</summary>
        public static long DiscountedPrice(GameConfig config, long price, int discountTier)
        {
            if (discountTier <= 0 || price <= 0) return price;
            double discounted = price * PrestigeTree.CostFactor(discountTier);
            long cap = config.rules != null && config.rules.moneyCap > 0 ? config.rules.moneyCap : long.MaxValue;
            if (double.IsNaN(discounted) || double.IsInfinity(discounted) || discounted >= cap) return cap;
            return Math.Max(1L, (long)Math.Round(discounted));
        }

        public static long GetUpgradePrice(GameConfig config, int index, int level, int discountTier)
        {
            if (config?.upgrades == null || index < 0 || index >= config.upgrades.Length || level < 0) return 0;
            long[] prices = config.upgrades[index].prices;
            return prices == null || level >= prices.Length ? 0 : DiscountedPrice(config, prices[level], discountTier);
        }

        public static long GetRolePrice(GameConfig config, int index, int count, int discountTier)
        {
            if (config?.roles == null || index < 0 || index >= config.roles.Length || count < 0) return 0;
            long[] prices = config.roles[index].prices;
            return prices == null || count >= prices.Length ? 0 : DiscountedPrice(config, prices[count], discountTier);
        }

        public PurchaseQuote Quote(GameState state, PurchaseKind kind, int index, PurchaseAmount amount)
        {
            if (state == null || (kind != PurchaseKind.Hire && kind != PurchaseKind.Upgrade)
                || index < 0 || index >= (kind == PurchaseKind.Hire ? 4 : 6)
                || (amount != PurchaseAmount.One && amount != PurchaseAmount.Ten && amount != PurchaseAmount.Max))
                return new PurchaseQuote(0, 0, 0, PurchaseReason.Invalid);

            bool hire = kind == PurchaseKind.Hire;
            int discountTier = state.Node(PrestigeTree.C3);
            int maxCount = hire ? config.roles[index].prices.Length : config.upgrades[index].maxLevel;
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
            => TryPurchase(state, kind, index, amount, true, out receipt);

        /// <summary>
        /// Auto management keeps the income samples: purchases only raise the rate, so the
        /// window under-quotes offline income instead of never finishing a measurement.
        /// </summary>
        public bool TryPurchase(GameState state, PurchaseKind kind, int index, PurchaseAmount amount, bool resetSamples, out PurchaseQuote receipt)
        {
            receipt = Quote(state, kind, index, amount);
            if (receipt.reason != PurchaseReason.Available) return false;
            state.coins -= receipt.cost;
            if (kind == PurchaseKind.Hire) state.paidHires[index] += receipt.count;
            else state.levels[index] += receipt.count;
            if (resetSamples) state.offline.ResetSamples();
            return true;
        }
    }
}
