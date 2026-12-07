using System;
using LazyKickers.Core;

namespace LazyKickers.Simulation
{
    public enum AgentState { Waiting, Carrying, Celebrating, Recovering, Seeking, Blocking, RouteToWait, AwaitPass, Preparing, QbCooldown, Missed }
    public enum AttackResult { Failed, Touchdown, Cancelled, CatchMiss, Intercepted }
    public enum BallState { Held, Preparing, Flying }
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
        public int reservedBallSlot;
        public AttackId linkedAttack;
        public bool inBallQueue;
        public bool lastAttackFailed;
        public bool supportingBlock;
    }
    public struct BallRuntime
    {
        public bool active;
        public long ballId, suppliedAtTick;
        public AttackId attackId;
        public int ownerIndex;
        public uint tackledDefenses;
        public BallState state;
        public int sourceQBIndex, targetWRIndex, lane;
        public double x, previousX, destinationX, flightSeconds, flightElapsed;
        public bool interceptRolled;
        public uint contactedGuards;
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
        public event Action<SimulationFeedback> Feedback;
        public readonly OnlineWindow Recent=new OnlineWindow();
        public double CheerRemaining { get; private set; }
        public double SupplyPerSecond(int level)
            => Config.rules.baseSupply * Math.Pow(Config.rules.supplyGrowth, level) * PrestigePreview.SupplyFactor(State.supplyBonusTier);
        public long BaseTouchdownReward(int level)
            => PrestigePreview.TouchdownReward(Config, State.currentLeague, level, State.prestigeCount, State.rewardBonusTier);
        internal bool TryStartCheer()
        {
            if(State.cheerCooldownRemaining>1e-9)return false;
            State.cheerCooldownRemaining=20;CheerRemaining=3;
            Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Cheer,1,50));return true;
        }
        public void EndCheer()=>CheerRemaining=0;
        Guid generation;
        long attackSequence, ballSequence;

        public FootballSimulation(GameConfig config, GameState state, uint seed=1)
        {
            Config = config; State = state;
            Agents = new AgentRuntime[config.rules.allyCap];
            Balls = new BallRuntime[config.rules.ballPoolCap];
            randomState=seed==0?1:seed;
            Defenders=new DefenseRuntime[config.rules.defenseCap];
            blockSupport=new int[Defenders.Length];
            RebuildField();
        }
        public void RebuildField()
        {
            for(int slot=0;slot<Balls.Length;slot++)if(Balls[slot].active)ResolveAttack(Balls[slot].attackId,Balls[slot].ballId,AttackResult.Cancelled);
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
            Recent.Advance();
            double dt = Config.rules.tickSeconds;
            CheerRemaining=Math.Max(0,CheerRemaining-dt);
            State.cheerCooldownRemaining=Math.Max(0,State.cheerCooldownRemaining-dt);
            State.onlineSeconds += dt;
            State.seasonSeconds += dt;
            IncomeSamples.AdvanceTick(State.offline);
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
                        else { a.state = a.role==3?AgentState.RouteToWait:AgentState.Waiting; a.x = a.previousX = Config.rules.startX; a.waitingSince = Tick; }
                    }
                }
            }
            UpdatePassTimers(dt);
            UpdateDefenseTimers(dt);
            int stockBefore=Supply.Inventory;
            Supply.Step(dt, SupplyPerSecond(State.levels[4]));
            if(Supply.Inventory>stockBefore)Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Supply,0,5));
            MoveReceivers(dt);AssignBalls();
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
            BeginBlocks();ObserveBlockPassage();ResolveFlyingPasses(dt);ResolveTackles();
        }
        void ObserveBlockPassage()
        {
            if(State.tutorial[5].completed)return;
            for(int i=0;i<AgentCount;i++)
            {
                var a=Agents[i];if(a.role!=0 || a.state!=AgentState.Carrying)continue;
                for(int j=0;j<DefenseCount;j++)
                {
                    var d=Defenders[j];
                    if(d.lane==a.lane&&d.blockRemaining>0&&a.previousX<d.x&&a.x>=d.x){State.tutorial[5].completed=true;return;}
                }
            }
        }
        void AssignBalls()
        {
            UpdateBallQueue();
            while (Supply.Inventory > 0 && ActiveAttackCount < Balls.Length)
            {
                int candidate = -1;
                for (int i = 0; i < AgentCount; i++)
                {
                    ref var a = ref Agents[i];
                    if(!a.inBallQueue)continue;
                    if(a.role==2 && FindReceiver(i)<0){a.inBallQueue=false;continue;}
                    if (candidate < 0 || a.waitingSince < Agents[candidate].waitingSince ||
                        (a.waitingSince == Agents[candidate].waitingSince && a.id < Agents[candidate].id)) candidate = i;
                }
                if (candidate < 0) return;
                int slot = 0; while (Balls[slot].active) slot++;
                int receiver=Agents[candidate].role==2?FindReceiver(candidate):-1;
                if(Agents[candidate].role==2 && receiver<0){Agents[candidate].inBallQueue=false;continue;}
                if (!Supply.TryTake()) return;
                Balls[slot] = new BallRuntime { active = true, ballId = ++ballSequence, suppliedAtTick = Tick,
                    attackId = new AttackId(generation, ++attackSequence), ownerIndex = candidate,
                    state=BallState.Held,sourceQBIndex=-1,targetWRIndex=-1,lane=Agents[candidate].lane };
                Agents[candidate].ballSlot = slot;Agents[candidate].linkedAttack=Balls[slot].attackId;Agents[candidate].inBallQueue=false;
                if(receiver>=0)PreparePass(candidate,receiver,slot);else Agents[candidate].state = AgentState.Carrying;
                ActiveAttackCount++;
            }
        }
        public bool ResolveAttack(AttackId attackId, long ballId, AttackResult result)
        {
            int slot = -1;
            for (int i = 0; i < Balls.Length; i++) if (Balls[i].active && Balls[i].ballId == ballId && Balls[i].attackId.Equals(attackId)) { slot = i; break; }
            if (slot < 0) return false;
            ref var ball = ref Balls[slot];
            int ownerIndex=ball.ownerIndex;
            bool hasOwner=ownerIndex>=0 && ownerIndex<AgentCount && Agents[ownerIndex].ballSlot==slot && Agents[ownerIndex].state==AgentState.Carrying;
            bool atGoal = hasOwner && Agents[ownerIndex].x + 1e-9 >= Config.rules.fieldWidth;
            if (result == AttackResult.Touchdown && !atGoal) return false;
            // 同一更新の境界上ではTDが優先。ただし場の消去は無報酬。
            bool scored = result != AttackResult.Cancelled && atGoal;
            ReleasePassLinks(slot,result==AttackResult.CatchMiss);
            ball.active = false; ActiveAttackCount--;
            if(hasOwner)
            {
                Agents[ownerIndex].lastAttackFailed=!scored;
                Agents[ownerIndex].ballSlot=-1;Agents[ownerIndex].inBallQueue=false;
                Agents[ownerIndex].state=AgentState.Celebrating;Agents[ownerIndex].stateRemaining=Config.rules.celebrationSeconds;
            }
            if (scored)
            {
                long reward = BaseTouchdownReward(State.levels[5]);
                IncomeSamples.RecordBaseReward(State.offline,reward,Config.rules.moneyCap);
                if(CheerRemaining>1e-9)reward+=reward/4;
                long cap = Config.rules.moneyCap;
                reward=Math.Min(reward,cap-State.coins);
                State.coins = Amount.Add(State.coins, reward, cap);
                Recent.Score(reward);
                State.lifetimeTD = Amount.Add(State.lifetimeTD, 1, cap);
                State.lifetimeIncome = Amount.Add(State.lifetimeIncome, reward, cap);
                int role=Agents[ownerIndex].role;
                State.roleTD[role] = Amount.Add(State.roleTD[role], 1, cap);
                State.seasonRoleTD[role] = Amount.Add(State.seasonRoleTD[role], 1, cap);
                State.seasonTD = Amount.Add(State.seasonTD, 1, cap);
                State.seasonIncome = Amount.Add(State.seasonIncome, reward, cap);
                var progress = State.leagues[State.currentLeague - 1];
                progress.td = Amount.Add(progress.td, 1, cap);
                progress.earnedCoins = Amount.Add(progress.earnedCoins, reward, cap);
                if (FirstTDSeconds < 0) FirstTDSeconds = Seconds;
                Touchdown?.Invoke(reward);
                Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Touchdown,Agents[ownerIndex].lane,100,role,reward));
            }
            else if(result!=AttackResult.Cancelled)Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Fail,ball.lane,hasOwner?Agents[ownerIndex].x:ball.x));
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
                        state=role==1?AgentState.Seeking:role==3?AgentState.RouteToWait:AgentState.Waiting,waitingSince=Tick,ballSlot=-1,targetDefense=-1,reservedBallSlot=-1 };
                }
            }
        }
    }
}
