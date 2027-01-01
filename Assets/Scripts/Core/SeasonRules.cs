using System;

namespace LazyKickers.Core
{
    /// <summary>
    /// Restricted seasons. From the second championship a player may pick one rule when prestiging.
    /// Clearing the goal league under the rule raises its permanent reward (Lv1-3) and lifts the rule
    /// for the rest of that season. The active level is always the next uncleared one.
    /// Every rule also starts without cash and raises prices with the club's earning power, so buying matters again.
    /// </summary>
    public static class SeasonRules
    {
        public const int None = 0, Ground = 1, Air = 2, FewPlayers = 3, PoorClub = 4, StrongRivals = 5, FewBalls = 6;
        public const int Count = 6, MaxLevel = 3, UnlockChampionships = 2;
        static readonly string[] Names = { "縛りなし", "地上戦", "空中戦", "少数精鋭", "貧乏クラブ", "強敵ぞろい", "ボール不足" };
        static readonly int[][] Goals =
        {
            null, new[] { 11, 14, 17 }, new[] { 10, 14, 17 }, new[] { 9, 12, 14 },
            new[] { 10, 13, 16 }, new[] { 11, 14, 17 }, new[] { 10, 13, 16 }
        };
        static readonly int[] TeamCaps = { 60, 45, 30 };
        const double RulePrice = 50;
        static readonly double[] PoorPrice = { 200, 400, 800 };
        static readonly int[] RatingBonus = { 10, 20, 30 };
        static readonly double[] RivalSpeed = { 1.3, 1.6, 2 };
        static readonly double[] BallSupply = { 0.25, 0.15, 0.1 };
        static readonly double[] DoubleTouchdown = { 0, 0.15, 0.3, 0.5 };
        static readonly double[] AwayBonus = { 0, 0.1, 0.15, 0.2 };
        static readonly int[] RatingCut = { 0, 5, 10, 16 };
        static readonly double[] TacticGain = { 1, 1.5, 2, 3 };
        static readonly double[] FailRest = { 1, 0.6, 0.3, 0 };

        public static bool Valid(int rule) => rule >= None && rule <= Count;
        public static string Name(int rule) => Names[rule];
        public static int Cleared(GameState state, int rule)
            => rule > None && rule <= Count && state?.ruleClears != null && state.ruleClears.Length == Count ? state.ruleClears[rule - 1] : 0;
        /// <summary>1-3 while the rule binds the season, otherwise 0.</summary>
        public static int ActiveLevel(GameState state, int rule)
            => rule != None && state.seasonRule == rule ? Math.Min(MaxLevel, Cleared(state, rule) + 1) : 0;
        public static int GoalLeague(int rule, int level) => Goals[rule][level - 1];
        public static bool Unlocked(int championships) => championships >= UnlockChampionships;
        public static bool CanChoose(GameState state, int rule, int championships)
            => rule == None || (Valid(rule) && Unlocked(championships) && Cleared(state, rule) < MaxLevel);

        // ---- Restrictions ----
        public static bool RoleBanned(GameState state, int role)
            => (state.seasonRule == Ground && (role == 2 || role == 3)) || (state.seasonRule == Air && role == 0);
        /// <summary>The most players a role may have bought this season, at least what it already has.</summary>
        public static int HireLimit(GameConfig config, GameState state, int role)
        {
            int limit = config.roles[role].prices.Length, paid = state.paidHires[role];
            if (RoleBanned(state, role)) return Math.Min(limit, paid);
            int level = ActiveLevel(state, FewPlayers);
            if (level == 0) return limit;
            int team = 0;
            for (int i = 0; i < 4; i++) team += config.roles[i].freeCount + state.paidHires[i];
            return Math.Min(limit, paid + Math.Max(0, TeamCaps[level - 1] - team));
        }
        /// <summary>Scales with the coins the star tree and championships add to every score.</summary>
        public static long PriceFactor(GameState state) => PriceFactor(state, state.seasonRule, state.prestigeCount, state.prestigeNodes);
        public static long PriceFactor(GameState state, int rule, int championships, int[] nodes)
        {
            if (rule == None) return 1;
            double power = (4 + championships) * (5 + PrestigeTree.Level(nodes, PrestigeTree.A1)) / 20.0
                * PrestigeTree.DividendFactor(PrestigeTree.Level(nodes, PrestigeTree.C4));
            double price = rule == PoorClub ? PoorPrice[Math.Min(MaxLevel - 1, Cleared(state, PoorClub))] : RulePrice;
            return (long)Math.Ceiling(power * price);
        }
        public static double SupplyFactor(GameState state)
        {
            int level = ActiveLevel(state, FewBalls);
            return level == 0 ? 1 : BallSupply[level - 1];
        }
        public static double RivalSpeedFactor(GameState state)
        {
            int level = ActiveLevel(state, StrongRivals);
            return level == 0 ? 1 : RivalSpeed[level - 1];
        }
        /// <summary>Added to every league's defense rating: rivals raise it, the scouting reward lowers it.</summary>
        public static int RatingChange(GameState state)
        {
            int level = ActiveLevel(state, StrongRivals);
            return (level == 0 ? 0 : RatingBonus[level - 1]) - RatingCut[Cleared(state, StrongRivals)];
        }

        // ---- Permanent rewards ----
        /// <summary>Chance that a runner's (or receiver's) score counts twice.</summary>
        public static double DoubleTouchdownChance(GameState state, int role)
            => role == 0 ? DoubleTouchdown[Cleared(state, Ground)] : role == 3 ? DoubleTouchdown[Cleared(state, Air)] : 0;
        /// <summary>Strength of a tactic's advantages; its drawbacks stay as designed.</summary>
        public static double TacticBenefit(GameState state) => TacticGain[Cleared(state, FewPlayers)];
        /// <summary>Added to C2's share of the match rate that time away earns (coins and touchdowns).</summary>
        public static double OfflineEfficiency(GameState state)
            => PrestigeTree.OfflineEfficiency(state.Node(PrestigeTree.C2)) + AwayBonus[Cleared(state, PoorClub)];
        /// <summary>Share of the pause after a failed play that remains.</summary>
        public static double FailRestFactor(GameState state) => FailRest[Cleared(state, FewBalls)];

        /// <summary>Call after a league was cleared. Returns the rule whose goal was just met, or 0.</summary>
        public static int Complete(GameState state, int league)
        {
            int rule = state.seasonRule, level = ActiveLevel(state, rule);
            if (level == 0 || league < GoalLeague(rule, level)) return None;
            state.ruleClears[rule - 1] = level;
            state.seasonRule = None;
            return rule;
        }

        public static string DescribeRule(int rule, int level)
        {
            switch (rule)
            {
                case Ground: return "QB・WRを雇えない";
                case Air: return "走者を増やせない";
                case FewPlayers: return $"チームは全員で{TeamCaps[level - 1]}人まで";
                case PoorClub: return $"価格がほかの縛りの{PoorPrice[level - 1] / RulePrice:0}倍";
                case StrongRivals: return $"相手の強さ +{RatingBonus[level - 1]}・速さ +{(RivalSpeed[level - 1] - 1) * 100:0}%";
                case FewBalls: return $"ボールの補給 {BallSupply[level - 1] * 100:0}%";
                default: return "いつもどおりのシーズン";
            }
        }
        public static string DescribeReward(int rule, int level)
        {
            switch (rule)
            {
                case Ground: return $"{DoubleTouchdown[level] * 100:0}%で走者のTDが2倍";
                case Air: return $"{DoubleTouchdown[level] * 100:0}%でパスのTDが2倍";
                case FewPlayers: return $"作戦の長所が{TacticGain[level]:0.#}倍";
                case PoorClub: return $"不在中の効率 +{AwayBonus[level] * 100:0}%";
                case StrongRivals: return $"相手の強さ -{RatingCut[level]}";
                case FewBalls: return level >= 3 ? "失敗しても休まず次へ" : $"失敗後の休み -{(1 - FailRest[level]) * 100:0}%";
                default: return string.Empty;
            }
        }
    }
}
