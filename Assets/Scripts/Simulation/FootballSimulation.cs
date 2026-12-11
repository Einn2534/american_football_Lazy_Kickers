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
        public int Cap => cap;
        int cap;
        public SupplyAccumulator(int cap) { this.cap = Math.Max(1, cap); }
        public void SetCap(int newCap)
        {
            cap = Math.Max(1, newCap);
            if (Inventory > cap) Inventory = cap;
        }
        public void Step(double seconds, double rate)
        {
            if (Inventory >= cap) return;
            Gauge += seconds * rate;
            while (Gauge + 1e-9 >= 1 && Inventory < cap)
            {
                Inventory++; Gauge -= 1;
                if (Gauge < 0) Gauge = 0;
            }
            if (Inventory >= cap && Gauge >= 1) Gauge = 0;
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
        public readonly OnlineWindow Recent = new OnlineWindow();
        public double CheerRemaining { get; private set; }

        double modRbSpeed = 1.0, modWrSpeed = 1.0, modSupply = 1.0;
        double modRbReward = 1.0, modWrReward = 1.0;
        double modBreakthroughAdd, modBlockAdd;
        double modQbCooldownMult = 1.0, modInterceptMult = 1.0;
        double modCatchAdd, modRecoveryAdd;
        int modInventoryCap;
        double modQbRangeAdd, modBlockSupportMax;

        public double SupplyPerSecond(int level)
            => Config.rules.baseSupply * Math.Pow(Config.rules.supplyGrowth, level)
                * PrestigePreview.SupplyFactor(State.supplyBonusTier) * modSupply;
        public long BaseTouchdownReward(int level)
            => PrestigePreview.TouchdownReward(Config, State.currentLeague, level, State.prestigeCount, State.rewardBonusTier);

        static double ScalePositiveMult(double value, double mastery)
            => value > 1.0 ? 1.0 + (value - 1.0) * mastery : value;
        static double ScaleInverseMult(double value, double mastery)
            => value < 1.0 ? Math.Max(0.1, 1.0 - (1.0 - value) * mastery) : value;

        public void SyncModifiers()
        {
            modRbSpeed = 1.0;
            modWrSpeed = 1.0;
            modSupply = 1.0;
            modRbReward = 1.0;
            modWrReward = 1.0;
            modBreakthroughAdd = 0.0;
            modBlockAdd = 0.0;
            modQbCooldownMult = 1.0;
            modInterceptMult = 1.0;
            modCatchAdd = 0.0;
            modRecoveryAdd = 0.0;
            modInventoryCap = Config.rules.inventoryCap;
            modQbRangeAdd = 0.0;
            modBlockSupportMax = Config.rules.blockSupportMax;

            int masteryTier = State.metaTiers != null && State.metaTiers.Length > 6 ? State.metaTiers[6] : 0;
            double mastery = PrestigePreview.TacticMasteryFactor(masteryTier);

            if (Config.tactics != null && !string.IsNullOrEmpty(State.activeTactic))
            {
                for (int i = 0; i < Config.tactics.Length; i++)
                {
                    var t = Config.tactics[i];
                    if (t == null || t.id != State.activeTactic) continue;
                    if (t.rbSpeedMult > 0) modRbSpeed *= ScalePositiveMult(t.rbSpeedMult, mastery);
                    if (t.wrSpeedMult > 0) modWrSpeed *= ScalePositiveMult(t.wrSpeedMult, mastery);
                    if (t.supplyMult > 0) modSupply *= ScalePositiveMult(t.supplyMult, mastery);
                    if (t.rbRewardMult > 0) modRbReward *= ScalePositiveMult(t.rbRewardMult, mastery);
                    if (t.wrRewardMult > 0) modWrReward *= ScalePositiveMult(t.wrRewardMult, mastery);
                    modBreakthroughAdd += t.breakthroughAdd > 0 ? t.breakthroughAdd * mastery : t.breakthroughAdd;
                    modBlockAdd += t.blockAddSeconds > 0 ? t.blockAddSeconds * mastery : t.blockAddSeconds;
                    if (t.qbCooldownMult > 0) modQbCooldownMult *= ScaleInverseMult(t.qbCooldownMult, mastery);
                    if (t.interceptMult > 0) modInterceptMult *= ScaleInverseMult(t.interceptMult, mastery);
                    modCatchAdd += t.catchAdd > 0 ? t.catchAdd * mastery : t.catchAdd;
                    modRecoveryAdd += t.recoveryAddSeconds < 0 ? t.recoveryAddSeconds * mastery : t.recoveryAddSeconds;
                    break;
                }
            }

            if (Config.milestones != null && State.milestonesPurchased != null)
            {
                int limit = Math.Min(Config.milestones.Length, State.milestonesPurchased.Length);
                for (int i = 0; i < limit; i++)
                {
                    if (!State.milestonesPurchased[i]) continue;
                    var m = Config.milestones[i];
                    if (m == null) continue;
                    ApplyMilestoneEffect(m.effect, m.value);
                }
            }

            Supply?.SetCap(modInventoryCap);
        }

        void ApplyMilestoneEffect(string effect, double value)
        {
            switch (effect)
            {
                case "rbSpeedMult": modRbSpeed *= value; break;
                case "wrSpeedMult": modWrSpeed *= value; break;
                case "allSpeedMult": modRbSpeed *= value; modWrSpeed *= value; break;
                case "supplyMult": modSupply *= value; break;
                case "rbRewardMult": modRbReward *= value; break;
                case "wrRewardMult": modWrReward *= value; break;
                case "allRewardMult": modRbReward *= value; modWrReward *= value; break;
                case "breakthroughAdd": modBreakthroughAdd += value; break;
                case "blockAddSeconds": modBlockAdd += value; break;
                case "qbCooldownMult": modQbCooldownMult *= value; break;
                case "interceptMult": modInterceptMult *= value; break;
                case "catchAdd": modCatchAdd += value; break;
                case "recoveryAddSeconds": modRecoveryAdd += value; break;
                case "inventoryCapAdd": modInventoryCap += (int)Math.Round(value); break;
                case "qbRangeAdd": modQbRangeAdd += value; break;
                case "blockSupportMaxAdd": modBlockSupportMax += value; break;
            }
        }

        internal bool TryStartCheer()
        {
            if (State.cheerCooldownRemaining > 1e-9) return false;
            State.cheerCooldownRemaining = 20; CheerRemaining = 3;
            Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Cheer, 1, 50)); return true;
        }
        public void EndCheer() => CheerRemaining = 0;
        Guid generation;
        long attackSequence, ballSequence;

        public FootballSimulation(GameConfig config, GameState state, uint seed = 1)
        {
            Config = config; State = state;
            Agents = new AgentRuntime[config.rules.allyCap];
            Balls = new BallRuntime[config.rules.ballPoolCap];
            randomState = seed == 0 ? 1 : seed;
            Defenders = new DefenseRuntime[config.rules.defenseCap];
            blockSupport = new int[Defenders.Length];
            RebuildField();
        }
        public void RebuildField()
        {
            for (int slot = 0; slot < Balls.Length; slot++) if (Balls[slot].active) ResolveAttack(Balls[slot].attackId, Balls[slot].ballId, AttackResult.Cancelled);
            generation = Guid.NewGuid(); attackSequence = 0;
            Array.Clear(Balls, 0, Balls.Length); ActiveAttackCount = 0;
            Array.Clear(Agents, 0, Agents.Length);
            SyncModifiers();
            Supply = new SupplyAccumulator(modInventoryCap);
            FirstTDSeconds = -1;
            AgentCount = 0; SyncRoster(); BuildDefense();
        }
        public void ReplaceState(GameState state) { State = state; RebuildField(); }
        public void Step()
        {
            Tick++;
            Recent.Advance();
            double dt = Config.rules.tickSeconds;
            CheerRemaining = Math.Max(0, CheerRemaining - dt);
            State.cheerCooldownRemaining = Math.Max(0, State.cheerCooldownRemaining - dt);
            if (State.adBoostRemaining > 0) State.adBoostRemaining = Math.Max(0, State.adBoostRemaining - dt);
            if (State.shopRewardCooldownRemaining > 0) State.shopRewardCooldownRemaining = Math.Max(0, State.shopRewardCooldownRemaining - dt);
            if (State.metaTiers != null && State.metaTiers.Length > 2 && State.metaTiers[2] > 0 && State.cheerCooldownRemaining <= 1e-9)
                TryStartCheer();
            State.onlineSeconds += dt;
            State.seasonSeconds += dt;
            IncomeSamples.AdvanceTick(State.offline);
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i]; a.previousX = a.x;
                a.immunitySeconds = Math.Max(0, a.immunitySeconds - dt);
                if (a.state == AgentState.Celebrating || a.state == AgentState.Recovering)
                {
                    a.stateRemaining -= dt;
                    if (a.stateRemaining <= 1e-9)
                    {
                        if (a.state == AgentState.Celebrating)
                        {
                            a.state = AgentState.Recovering;
                            a.stateRemaining = Math.Max(0.05, Config.rules.recoverySeconds + modRecoveryAdd);
                        }
                        else if (a.role == 1) { a.state = AgentState.Seeking; a.targetDefense = -1; }
                        else { a.state = a.role == 3 ? AgentState.RouteToWait : AgentState.Waiting; a.x = a.previousX = Config.rules.startX; a.waitingSince = Tick; }
                    }
                }
            }
            UpdatePassTimers(dt);
            UpdateDefenseTimers(dt);
            int stockBefore = Supply.Inventory;
            Supply.Step(dt, SupplyPerSecond(State.levels[4]));
            if (Supply.Inventory > stockBefore) Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Supply, 0, 5));
            MoveReceivers(dt); AssignBalls();
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                if (a.state == AgentState.Carrying)
                {
                    double speedMult = a.role == 0 ? modRbSpeed : a.role == 3 ? modWrSpeed : 1.0;
                    a.x += Config.roles[a.role].baseSpeed * (1 + Config.rules.rbSpeedPerLevel * State.levels[a.role]) * speedMult * dt;
                }
            }
            MoveDefenseAndBlockers(dt);
            // ゴール候補をタックルなど他の解決候補より先に確定する。
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                if (a.state == AgentState.Carrying && a.x + 1e-9 >= Config.rules.fieldWidth)
                {
                    ResolveAttackAtSlot(a.ballSlot, AttackResult.Touchdown);
                }
            }
            BeginBlocks(); ObserveBlockPassage(); ResolveFlyingPasses(dt); ResolveTackles();
        }
        void ObserveBlockPassage()
        {
            if (State.tutorial[5].completed) return;
            for (int i = 0; i < AgentCount; i++)
            {
                var a = Agents[i]; if (a.role != 0 || a.state != AgentState.Carrying) continue;
                for (int j = 0; j < DefenseCount; j++)
                {
                    var d = Defenders[j];
                    if (d.lane == a.lane && d.blockRemaining > 0 && a.previousX < d.x && a.x >= d.x) { State.tutorial[5].completed = true; return; }
                }
            }
        }
        void AssignBalls()
        {
            RebuildReceiverCache();
            UpdateBallQueue();
            int nextSlot = 0;
            while (Supply.Inventory > 0 && ActiveAttackCount < Balls.Length)
            {
                int candidate = -1;
                int candidateReceiver = -1;
                for (int i = 0; i < AgentCount; i++)
                {
                    ref var a = ref Agents[i];
                    if (!a.inBallQueue) continue;
                    int rec = -1;
                    if (a.role == 2)
                    {
                        rec = FindReceiverCached(i);
                        if (rec < 0) { a.inBallQueue = false; continue; }
                    }
                    if (candidate < 0 || a.waitingSince < Agents[candidate].waitingSince ||
                        (a.waitingSince == Agents[candidate].waitingSince && a.id < Agents[candidate].id))
                    {
                        candidate = i;
                        candidateReceiver = rec;
                    }
                }
                if (candidate < 0) return;
                while (nextSlot < Balls.Length && Balls[nextSlot].active) nextSlot++;
                if (nextSlot >= Balls.Length) return;
                int slot = nextSlot++;
                if (!Supply.TryTake()) return;
                Balls[slot] = new BallRuntime
                {
                    active = true,
                    ballId = ++ballSequence,
                    suppliedAtTick = Tick,
                    attackId = new AttackId(generation, ++attackSequence),
                    ownerIndex = candidate,
                    state = BallState.Held,
                    sourceQBIndex = -1,
                    targetWRIndex = -1,
                    lane = Agents[candidate].lane
                };
                Agents[candidate].ballSlot = slot; Agents[candidate].linkedAttack = Balls[slot].attackId; Agents[candidate].inBallQueue = false;
                if (candidateReceiver >= 0) PreparePass(candidate, candidateReceiver, slot); else Agents[candidate].state = AgentState.Carrying;
                ActiveAttackCount++;
            }
        }
        public bool ResolveAttack(AttackId attackId, long ballId, AttackResult result)
        {
            int slot = -1;
            for (int i = 0; i < Balls.Length; i++) if (Balls[i].active && Balls[i].ballId == ballId && Balls[i].attackId.Equals(attackId)) { slot = i; break; }
            if (slot < 0) return false;
            return ResolveAttackAtSlot(slot, result);
        }
        internal bool ResolveAttackAtSlot(int slot, AttackResult result)
        {
            if (slot < 0 || slot >= Balls.Length || !Balls[slot].active) return false;
            ref var ball = ref Balls[slot];
            int ownerIndex = ball.ownerIndex;
            bool hasOwner = ownerIndex >= 0 && ownerIndex < AgentCount && Agents[ownerIndex].ballSlot == slot && Agents[ownerIndex].state == AgentState.Carrying;
            bool atGoal = hasOwner && Agents[ownerIndex].x + 1e-9 >= Config.rules.fieldWidth;
            if (result == AttackResult.Touchdown && !atGoal) return false;
            // 同一更新の境界上ではTDが優先。ただし場の消去は無報酬。
            bool scored = result != AttackResult.Cancelled && atGoal;
            ReleasePassLinks(slot, result == AttackResult.CatchMiss);
            ball.active = false; ActiveAttackCount--;
            if (hasOwner)
            {
                Agents[ownerIndex].lastAttackFailed = !scored;
                Agents[ownerIndex].ballSlot = -1; Agents[ownerIndex].inBallQueue = false;
                Agents[ownerIndex].state = AgentState.Celebrating; Agents[ownerIndex].stateRemaining = Config.rules.celebrationSeconds;
            }
            if (scored)
            {
                int role = Agents[ownerIndex].role;
                long cap = Config.rules.moneyCap;
                double roleRewardMult = role == 0 ? modRbReward : role == 3 ? modWrReward : 1.0;
                double scaledBase = BaseTouchdownReward(State.levels[5]) * roleRewardMult;
                long baseReward = scaledBase >= cap ? cap : Math.Max(1L, (long)Math.Round(scaledBase));
                // Offline income is quoted from this pre-boost amount, so match-only 2x never reaches it.
                IncomeSamples.RecordBaseReward(State.offline, baseReward, cap);

                long reward = baseReward;
                if (CheerRemaining > 1e-9) reward = Amount.Add(reward, reward / 4, cap);
                // The permanent pack and the 20-minute ad boost are the same 2x; they never stack.
                if (State.adFreeBoostOwned || State.adBoostRemaining > 1e-9) reward = Amount.Add(reward, reward, cap);

                long tdCount = 1;
                int superTier = State.metaTiers != null && State.metaTiers.Length > 5 ? State.metaTiers[5] : 0;
                double superChance = PrestigePreview.SuperTdChance(superTier);
                if (superChance > 0 && Draw() < superChance)
                {
                    reward = reward > cap / 5 ? cap : reward * 5;
                    tdCount = 2;
                }

                reward = Math.Min(reward, Math.Max(0, cap - State.coins));
                State.coins = Amount.Add(State.coins, reward, cap);
                Recent.Score(reward);
                State.lifetimeTD = Amount.Add(State.lifetimeTD, tdCount, cap);
                State.lifetimeIncome = Amount.Add(State.lifetimeIncome, reward, cap);
                State.roleTD[role] = Amount.Add(State.roleTD[role], tdCount, cap);
                State.seasonRoleTD[role] = Amount.Add(State.seasonRoleTD[role], tdCount, cap);
                State.seasonTD = Amount.Add(State.seasonTD, tdCount, cap);
                State.seasonIncome = Amount.Add(State.seasonIncome, reward, cap);
                var progress = State.leagues[State.currentLeague - 1];
                progress.td = Amount.Add(progress.td, tdCount, cap);
                progress.earnedCoins = Amount.Add(progress.earnedCoins, reward, cap);
                if (FirstTDSeconds < 0) FirstTDSeconds = Seconds;
                Touchdown?.Invoke(reward);
                Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Touchdown, Agents[ownerIndex].lane, 100, role, reward));
            }
            else if (result != AttackResult.Cancelled) Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Fail, ball.lane, hasOwner ? Agents[ownerIndex].x : ball.x));
            return true;
        }
        public void SyncRoster()
        {
            for (int role = 0; role < 4; role++)
            {
                int existing = 0; for (int i = 0; i < AgentCount; i++) if (Agents[i].role == role) existing++;
                int wanted = Config.roles[role].freeCount + State.paidHires[role];
                for (int ordinal = existing; ordinal < wanted; ordinal++)
                {
                    int i = AgentCount++; double x = role == 1 ? Config.rules.olStartX : Config.rules.startX;
                    Agents[i] = new AgentRuntime
                    {
                        id = role * 1000 + ordinal + 1,
                        role = role,
                        lane = ordinal % Config.rules.lanes.Length,
                        x = x,
                        previousX = x,
                        state = role == 1 ? AgentState.Seeking : role == 3 ? AgentState.RouteToWait : AgentState.Waiting,
                        waitingSince = Tick,
                        ballSlot = -1,
                        targetDefense = -1,
                        reservedBallSlot = -1
                    };
                }
            }
        }
    }
}
