using System;
using LazyKickers.Core;

namespace LazyKickers.Simulation
{
    public struct DefenseRuntime
    {
        public int id, type, lane, reservedBy;
        public int blockSupporters;
        public double x, previousX, homeX, blockRemaining, resistanceRemaining, tackleCooldown, interceptCooldown;
        public double blockDuration;
    }
    public sealed partial class FootballSimulation
    {
        public readonly DefenseRuntime[] Defenders;
        readonly int[] blockSupport;
        public int DefenseCount { get; private set; }
        public long TackleAttempts { get; private set; }
        public long Breakthroughs { get; private set; }
        public long RandomDrawCount { get; private set; }
        uint randomState;
        double Draw()
        {
            uint x = randomState; x ^= x << 13; x ^= x >> 17; x ^= x << 5; randomState = x;
            RandomDrawCount++; return x / 4294967296.0;
        }
        static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));
        static double Toward(double value, double target, double step) => value < target ? Math.Min(value + step, target) : Math.Max(value - step, target);
        void BuildDefense()
        {
            Array.Clear(Defenders, 0, Defenders.Length); DefenseCount = 0;
            var counts = Config.leagues[State.currentLeague - 1].defenseCounts;
            // Types that do not divide by three spread their remainder over rotating lanes,
            // so every lane still holds a third of the (multiple-of-three) total.
            var perType = new int[3, 3];
            int offset = 0;
            for (int type = 0; type < 3; type++)
            {
                int remainder = counts[type] % 3;
                for (int lane = 0; lane < 3; lane++) perType[type, lane] = counts[type] / 3;
                for (int k = 0; k < remainder; k++) perType[type, (offset + k) % 3]++;
                offset = (offset + remainder) % 3;
            }
            for (int lane = 0; lane < 3; lane++)
            {
                int ordinal = 0;
                int perLane = perType[0, lane] + perType[1, lane] + perType[2, lane];
                for (int type = 0; type < 3; type++) for (int n = 0; n < perType[type, lane]; n++)
                {
                    double x = perLane == 1 ? Config.rules.defenseSingleX : Config.rules.defenseFirstX + (Config.rules.defenseLastX - Config.rules.defenseFirstX) * ordinal / (perLane - 1);
                    int index = DefenseCount++;
                    Defenders[index] = new DefenseRuntime { id = index + 1, type = type, lane = lane, x = x, previousX = x, homeX = x, reservedBy = -1 }; ordinal++;
                }
            }
        }
        void UpdateDefenseTimers(double dt)
        {
            for (int i = 0; i < DefenseCount; i++)
            {
                ref var d = ref Defenders[i]; d.previousX = d.x;
                d.tackleCooldown = Math.Max(0, d.tackleCooldown - dt); d.interceptCooldown = Math.Max(0, d.interceptCooldown - dt);
                d.resistanceRemaining = Math.Max(0, d.resistanceRemaining - dt);
                if (d.blockRemaining <= 0) continue;
                d.blockRemaining = Math.Max(0, d.blockRemaining - dt);
                if (d.blockRemaining > 1e-9) continue;
                d.blockRemaining = 0; d.resistanceRemaining = Config.rules.blockResistance + mods.blockResistanceAdd; d.blockSupporters = 0;
                int blocker = d.reservedBy; d.reservedBy = -1;
                if (blocker >= 0 && blocker < AgentCount && Agents[blocker].targetDefense == i)
                {
                    Agents[blocker].targetDefense = -1; Agents[blocker].state = AgentState.Recovering;
                    Agents[blocker].stateRemaining = Math.Max(0.1, Config.rules.olRest + mods.olRestAdd);
                }
            }
        }
        bool CanReserve(int defense, int agent)
        {
            ref var d = ref Defenders[defense];
            return d.lane == Agents[agent].lane && d.blockRemaining <= 0 && d.resistanceRemaining <= 1e-9 && (d.reservedBy < 0 || d.reservedBy == agent);
        }
        void ReleaseReservation(int agent)
        {
            int target = Agents[agent].targetDefense;
            if (target >= 0 && target < DefenseCount && Defenders[target].reservedBy == agent) Defenders[target].reservedBy = -1;
            Agents[agent].targetDefense = -1; Agents[agent].reservationSeconds = 0;
        }
        void MoveDefenseAndBlockers(double dt)
        {
            for (int i = 0; i < DefenseCount; i++)
            {
                ref var d = ref Defenders[i]; if (d.blockRemaining > 0) continue;
                var definition = Config.defenses[d.type]; int nearest = -1; double distance = double.MaxValue;
                for (int n = 0; n < AgentCount; n++)
                {
                    var a = Agents[n]; if (a.state != AgentState.Carrying || a.lane != d.lane) continue;
                    double gap = Math.Abs(a.x - d.x);
                    if (gap <= definition.detection && (gap < distance || (gap == distance && (nearest < 0 || a.id < Agents[nearest].id)))) { nearest = n; distance = gap; }
                }
                double target = nearest < 0 ? d.homeX : Agents[nearest].x;
                target = Clamp(target, d.homeX - Config.rules.defenseRoam, Math.Min(Config.rules.defenseLimitX, d.homeX + Config.rules.defenseRoam));
                d.x = Toward(d.x, target, definition.speed * mods.defenseSpeedMult * dt);
            }
            // Stable role IDs also define the order of simultaneous reservation attempts.
            Array.Clear(blockSupport, 0, DefenseCount);
            for (int ordinal = 1; ordinal <= Config.roles[1].maxCount; ordinal++)
            {
                int i = -1; for (int n = 0; n < AgentCount; n++) if (Agents[n].id == 1000 + ordinal) { i = n; break; }
                if (i < 0) break;
                ref var a = ref Agents[i]; a.supportingBlock = false; if (a.state != AgentState.Seeking) continue;
                int excludeDefense = -1;
                if (a.targetDefense >= 0)
                {
                    a.reservationSeconds += dt;
                    bool timedOut = a.reservationSeconds + 1e-9 >= Config.rules.blockTimeout;
                    if (!CanReserve(a.targetDefense, i) || timedOut)
                    {
                        if (timedOut) excludeDefense = a.targetDefense;
                        ReleaseReservation(i);
                    }
                }
                if (a.targetDefense < 0)
                {
                    int candidate = -1; double distance = double.MaxValue;
                    for (int n = 0; n < DefenseCount; n++) if (n != excludeDefense && CanReserve(n, i))
                    {
                        double gap = Math.Abs(Defenders[n].x - a.x);
                        if (gap < distance || (gap == distance && (candidate < 0 || Defenders[n].id < Defenders[candidate].id))) { candidate = n; distance = gap; }
                    }
                    if (candidate >= 0) { a.targetDefense = candidate; a.reservationSeconds = 0; Defenders[candidate].reservedBy = i; }
                }
                double movement = Config.roles[1].baseSpeed * (1 + Config.rules.olSpeedPerLevel * State.levels[1]) * mods.olSpeed * dt;
                if (a.targetDefense >= 0) a.x = Toward(a.x, Defenders[a.targetDefense].x, movement);
                else MoveBlockSupport(ref a, movement);
            }
        }
        void MoveBlockSupport(ref AgentRuntime helper, double movement)
        {
            int target = -1;
            double nearest = double.MaxValue;
            double station = 0;
            for (int i = 0; i < DefenseCount; i++)
            {
                ref var defender = ref Defenders[i];
                if (defender.lane != helper.lane || defender.reservedBy < 0) continue;
                double position = defender.x - Config.rules.blockRadius * 1.5;
                double distance = Math.Abs(helper.x - position);
                if (distance > nearest || (distance == nearest && target >= 0 && defender.id >= Defenders[target].id)) continue;
                nearest = distance;
                station = position;
                target = i;
            }
            if (target < 0) return;
            helper.x = Toward(helper.x, station, movement);
            if (Math.Abs(helper.x - station) > Config.rules.blockRadius) return;
            blockSupport[target]++;
            helper.supportingBlock = Defenders[target].blockRemaining > 0;
        }

        double SupportTime(int helpers) => Config.rules.blockSupportMax * helpers / (helpers + 2.0);

        void BeginBlocks()
        {
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i]; if (a.role != 1 || a.state != AgentState.Seeking || a.targetDefense < 0) continue;
                ref var d = ref Defenders[a.targetDefense];
                if (!CanReserve(a.targetDefense, i) || Math.Abs(d.x - a.x) > Config.rules.blockRadius) continue;
                d.reservedBy = i;
                d.blockDuration = (Clamp(
                    Config.rules.blockBase + Config.rules.blockPerLevel * State.levels[1]
                    - Config.rules.blockPerDefense * Config.leagues[State.currentLeague - 1].defenseRating,
                    Config.rules.blockMin,
                    Config.rules.blockMax) + mods.blockAddSeconds) * mods.blockTimeMult;
                d.blockRemaining = d.blockDuration;
                a.state = AgentState.Blocking; State.blocks = Amount.Add(State.blocks, 1, Config.rules.moneyCap);
                Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Block, a.lane, d.x, 1));
            }
            for (int i = 0; i < DefenseCount; i++)
            {
                ref var defender = ref Defenders[i];
                int helpers = blockSupport[i];
                if (defender.blockRemaining <= 0 || helpers <= defender.blockSupporters) continue;
                // Each block only receives extra time when a larger group joins.
                double added = SupportTime(helpers) - SupportTime(defender.blockSupporters);
                defender.blockSupporters = helpers;
                defender.blockDuration += added;
                defender.blockRemaining += added;
            }
        }
        void ResolveTackles()
        {
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i]; if (a.state != AgentState.Carrying || a.immunitySeconds > 1e-9) continue;
                ref var ball = ref Balls[a.ballSlot]; int candidate = -1; double distance = double.MaxValue;
                for (int n = 0; n < DefenseCount; n++)
                {
                    var d = Defenders[n]; if (d.lane != a.lane || d.blockRemaining > 0 || d.tackleCooldown > 1e-9 || (ball.tackledDefenses & (1u << n)) != 0) continue;
                    double gap = Math.Abs(d.x - a.x);
                    if (gap <= Config.rules.tackleRadius && (gap < distance || (gap == distance && (candidate < 0 || d.id < Defenders[candidate].id)))) { candidate = n; distance = gap; }
                }
                if (candidate < 0) continue;
                ball.tackledDefenses |= 1u << candidate; Defenders[candidate].tackleCooldown = Config.rules.tackleCooldown * mods.tackleCooldownMult; TackleAttempts++;
                double probability = Clamp(
                    Config.rules.breakthroughBase + Config.rules.breakthroughPerLevel * State.levels[a.role]
                    - Config.rules.breakthroughPerDefense * Config.leagues[State.currentLeague - 1].defenseRating
                    + mods.breakthroughAdd,
                    Config.rules.breakthroughMin, Config.rules.breakthroughMax);
                if (Draw() < probability) { a.immunitySeconds = Config.rules.tackleImmunity + mods.tackleImmunityAdd; Breakthroughs++; }
                else ResolveAttack(ball.attackId, ball.ballId, AttackResult.Failed);
            }
        }
    }
}
