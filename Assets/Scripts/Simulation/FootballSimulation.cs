using System;
using LazyKickers.Core;

namespace LazyKickers.Simulation
{
    public enum AgentState { Waiting, Carrying, Celebrating, Recovering }
    public enum AttackResult { Failed, Touchdown, Cancelled }
    public readonly struct AttackId : IEquatable<AttackId>
    {
        public readonly Guid generation;
        public readonly long sequence;
        public AttackId(Guid generation, long sequence) { this.generation = generation; this.sequence = sequence; }
        public bool Equals(AttackId other) => generation == other.generation && sequence == other.sequence;
        public override bool Equals(object obj) => obj is AttackId other && Equals(other);
        public override int GetHashCode() => generation.GetHashCode() ^ sequence.GetHashCode();
    }
    public struct AgentRuntime
    {
        public int id, role, lane;
        public AgentState state;
        public double x, previousX, stateRemaining;
        public long waitingSince;
        public int ballSlot;
    }
    public struct BallRuntime
    {
        public bool active;
        public long ballId;
        public AttackId attackId;
        public int ownerIndex;
    }
    public sealed class SupplyAccumulator
    {
        public int Inventory { get; private set; }
        public double Gauge { get; private set; }
        readonly int cap;
        public SupplyAccumulator(int cap) { this.cap = cap; }
        public void Step(double seconds, double rate)
        {
            if (Inventory == cap) return;
            Gauge += seconds * rate;
            while (Gauge + 1e-9 >= 1 && Inventory < cap)
            {
                Inventory++; Gauge -= 1;
                if (Gauge < 0) Gauge = 0;
            }
            if (Inventory == cap && Gauge >= 1) Gauge = 0;
        }
        public bool TryTake() { if (Inventory == 0) return false; Inventory--; return true; }
    }

    public sealed class FootballSimulation
    {
        public readonly GameConfig Config;
        public readonly GameState State;
        public readonly AgentRuntime[] Agents;
        public readonly BallRuntime[] Balls;
        public readonly SupplyAccumulator Supply;
        public int AgentCount { get; private set; }
        public int ActiveAttackCount { get; private set; }
        public long Tick { get; private set; }
        public double Seconds => Tick * Config.rules.tickSeconds;
        public double FirstTDSeconds { get; private set; } = -1;
        public event Action<long> Touchdown;
        Guid generation;
        long attackSequence, ballSequence;

        public FootballSimulation(GameConfig config, GameState state)
        {
            Config = config; State = state;
            Agents = new AgentRuntime[config.rules.allyCap];
            Balls = new BallRuntime[config.rules.ballPoolCap];
            Supply = new SupplyAccumulator(config.rules.inventoryCap);
            RebuildField();
        }
        public void RebuildField()
        {
            generation = Guid.NewGuid(); attackSequence = 0;
            Array.Clear(Balls, 0, Balls.Length); ActiveAttackCount = 0;
            Array.Clear(Agents, 0, Agents.Length);
            AgentCount = Config.roles[0].freeCount + State.paidHires[0];
            for (int i = 0; i < AgentCount; i++) Agents[i] = new AgentRuntime {
                id = i + 1, role = 0, lane = i % Config.rules.lanes.Length,
                x = Config.rules.startX, previousX = Config.rules.startX,
                state = AgentState.Waiting, waitingSince = Tick, ballSlot = -1
            };
        }
        public void Step()
        {
            Tick++;
            double dt = Config.rules.tickSeconds;
            State.onlineSeconds += dt;
            State.seasonSeconds += dt;
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i]; a.previousX = a.x;
                if (a.state == AgentState.Celebrating || a.state == AgentState.Recovering)
                {
                    a.stateRemaining -= dt;
                    if (a.stateRemaining <= 1e-9)
                    {
                        if (a.state == AgentState.Celebrating) { a.state = AgentState.Recovering; a.stateRemaining = Config.rules.recoverySeconds; }
                        else { a.state = AgentState.Waiting; a.x = a.previousX = Config.rules.startX; a.waitingSince = Tick; }
                    }
                }
            }
            Supply.Step(dt, Config.rules.baseSupply * Math.Pow(Config.rules.supplyGrowth, State.levels[4]));
            AssignBalls();
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                if (a.state == AgentState.Carrying) a.x += Config.roles[a.role].baseSpeed * (1 + Config.rules.rbSpeedPerLevel * State.levels[a.role]) * dt;
            }
            // ゴール候補をタックルなど他の解決候補より先に確定する。
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                if (a.state == AgentState.Carrying && a.x + 1e-9 >= Config.rules.fieldWidth)
                {
                    var ball = Balls[a.ballSlot]; ResolveAttack(ball.attackId, ball.ballId, AttackResult.Touchdown);
                }
            }
        }
        void AssignBalls()
        {
            while (Supply.Inventory > 0 && ActiveAttackCount < Balls.Length)
            {
                int candidate = -1;
                for (int i = 0; i < AgentCount; i++)
                {
                    ref var a = ref Agents[i];
                    if (a.state != AgentState.Waiting) continue;
                    if (candidate < 0 || a.waitingSince < Agents[candidate].waitingSince ||
                        (a.waitingSince == Agents[candidate].waitingSince && a.id < Agents[candidate].id)) candidate = i;
                }
                if (candidate < 0) return;
                int slot = 0; while (Balls[slot].active) slot++;
                if (!Supply.TryTake()) return;
                Balls[slot] = new BallRuntime { active = true, ballId = ++ballSequence,
                    attackId = new AttackId(generation, ++attackSequence), ownerIndex = candidate };
                Agents[candidate].ballSlot = slot; Agents[candidate].state = AgentState.Carrying;
                ActiveAttackCount++;
            }
        }
        public bool ResolveAttack(AttackId attackId, long ballId, AttackResult result)
        {
            int slot = -1;
            for (int i = 0; i < Balls.Length; i++) if (Balls[i].active && Balls[i].ballId == ballId && Balls[i].attackId.Equals(attackId)) { slot = i; break; }
            if (slot < 0) return false;
            ref var ball = ref Balls[slot];
            ref var owner = ref Agents[ball.ownerIndex];
            if (owner.ballSlot != slot || owner.state != AgentState.Carrying) return false;
            bool atGoal = owner.x + 1e-9 >= Config.rules.fieldWidth;
            if (result == AttackResult.Touchdown && !atGoal) return false;
            // 同一更新の境界上ではTDが優先。ただし場の消去は無報酬。
            bool scored = result != AttackResult.Cancelled && atGoal;
            ball.active = false; ActiveAttackCount--; owner.ballSlot = -1;
            owner.state = AgentState.Celebrating; owner.stateRemaining = Config.rules.celebrationSeconds;
            if (scored)
            {
                var league = Config.leagues[State.currentLeague - 1];
                long reward = league.multiplier * (long)(Config.rules.baseReward + State.levels[5]) * (4 + State.prestigeCount) / 4;
                long cap = Config.rules.moneyCap;
                State.coins = Amount.Add(State.coins, reward, cap);
                State.lifetimeTD = Amount.Add(State.lifetimeTD, 1, cap);
                State.lifetimeIncome = Amount.Add(State.lifetimeIncome, reward, cap);
                State.roleTD[owner.role] = Amount.Add(State.roleTD[owner.role], 1, cap);
                State.seasonTD = Amount.Add(State.seasonTD, 1, cap);
                State.seasonIncome = Amount.Add(State.seasonIncome, reward, cap);
                var progress = State.leagues[State.currentLeague - 1];
                progress.td = Amount.Add(progress.td, 1, cap);
                progress.earnedCoins = Amount.Add(progress.earnedCoins, reward, cap);
                if (FirstTDSeconds < 0) FirstTDSeconds = Seconds;
                Touchdown?.Invoke(reward);
            }
            return true;
        }
        public void SyncRoster()
        {
            int wanted=Config.roles[0].freeCount+State.paidHires[0];
            while(AgentCount<wanted)
            {
                int i=AgentCount++;
                Agents[i]=new AgentRuntime { id=i+1,role=0,lane=i%Config.rules.lanes.Length,x=Config.rules.startX,previousX=Config.rules.startX,
                    state=AgentState.Waiting,waitingSince=Tick,ballSlot=-1 };
            }
        }
    }
}
