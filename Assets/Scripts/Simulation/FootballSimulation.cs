using System;
using LazyKickers.Core;

namespace LazyKickers.Simulation
{
    public enum AgentState { Waiting, Carrying, Celebrating, Recovering, Seeking, Blocking }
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
        public int targetDefense;
        public double reservationSeconds, immunitySeconds;
    }
    public struct BallRuntime
    {
        public bool active;
        public long ballId;
        public AttackId attackId;
        public int ownerIndex;
        public uint tackledDefenses;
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

    public sealed partial class FootballSimulation
    {
        public readonly GameConfig Config;
        public GameState State { get; private set; }
        public readonly AgentRuntime[] Agents;
        public readonly BallRuntime[] Balls;
        public SupplyAccumulator Supply { get; private set; }
        public int AgentCount { get; private set; }
        public int ActiveAttackCount { get; private set; }
        public long Tick { get; private set; }
        public double Seconds => Tick * Config.rules.tickSeconds;
        public double FirstTDSeconds { get; private set; } = -1;
        public event Action<long> Touchdown;
        Guid generation;
        long attackSequence, ballSequence;

        public FootballSimulation(GameConfig config, GameState state, uint seed=1)
        {
            Config = config; State = state;
            Agents = new AgentRuntime[config.rules.allyCap];
            Balls = new BallRuntime[config.rules.ballPoolCap];
            randomState=seed==0?1:seed;
            Defenders=new DefenseRuntime[config.rules.defenseCap];
            RebuildField();
        }
        public void RebuildField()
        {
            generation = Guid.NewGuid(); attackSequence = 0;
            Array.Clear(Balls, 0, Balls.Length); ActiveAttackCount = 0;
            Array.Clear(Agents, 0, Agents.Length);
            Supply=new SupplyAccumulator(Config.rules.inventoryCap);
            AgentCount=0; SyncRoster(); BuildDefense();
        }
        public void ReplaceState(GameState state) { State=state; RebuildField(); }
        public void Step()
        {
            Tick++;
            double dt = Config.rules.tickSeconds;
            State.onlineSeconds += dt;
            State.seasonSeconds += dt;
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i]; a.previousX = a.x;
                a.immunitySeconds=Math.Max(0,a.immunitySeconds-dt);
                if (a.state == AgentState.Celebrating || a.state == AgentState.Recovering)
                {
                    a.stateRemaining -= dt;
                    if (a.stateRemaining <= 1e-9)
                    {
                        if (a.state == AgentState.Celebrating) { a.state = AgentState.Recovering; a.stateRemaining = Config.rules.recoverySeconds; }
                        else if(a.role==1) {a.state=AgentState.Seeking; a.targetDefense=-1;}
                        else { a.state = AgentState.Waiting; a.x = a.previousX = Config.rules.startX; a.waitingSince = Tick; }
                    }
                }
            }
            UpdateDefenseTimers(dt);
            Supply.Step(dt, Config.rules.baseSupply * Math.Pow(Config.rules.supplyGrowth, State.levels[4]));
            AssignBalls();
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                if (a.state == AgentState.Carrying) a.x += Config.roles[a.role].baseSpeed * (1 + Config.rules.rbSpeedPerLevel * State.levels[a.role]) * dt;
            }
            MoveDefenseAndBlockers(dt);
            // ゴール候補をタックルなど他の解決候補より先に確定する。
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                if (a.state == AgentState.Carrying && a.x + 1e-9 >= Config.rules.fieldWidth)
                {
                    var ball = Balls[a.ballSlot]; ResolveAttack(ball.attackId, ball.ballId, AttackResult.Touchdown);
                }
            }
            BeginBlocks(); ResolveTackles();
        }
        void AssignBalls()
        {
            while (Supply.Inventory > 0 && ActiveAttackCount < Balls.Length)
            {
                int candidate = -1;
                for (int i = 0; i < AgentCount; i++)
                {
                    ref var a = ref Agents[i];
                    if (a.state != AgentState.Waiting || a.role!=0) continue;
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
                reward=Math.Min(reward,cap-State.coins);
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
            for(int role=0;role<4;role++)
            {
                int existing=0;for(int i=0;i<AgentCount;i++)if(Agents[i].role==role)existing++;
                int wanted=Config.roles[role].freeCount+State.paidHires[role];
                for(int ordinal=existing;ordinal<wanted;ordinal++)
                {
                    int i=AgentCount++; double x=role==1?Config.rules.olStartX:Config.rules.startX;
                    Agents[i]=new AgentRuntime { id=role*1000+ordinal+1,role=role,lane=ordinal%Config.rules.lanes.Length,x=x,previousX=x,
                        state=role==1?AgentState.Seeking:AgentState.Waiting,waitingSince=Tick,ballSlot=-1,targetDefense=-1 };
                }
            }
        }
    }
}
