using System;
using LazyKickers.Core;

namespace LazyKickers.Simulation
{
    public sealed partial class FootballSimulation
    {
        public long InterceptAttempts { get; private set; }
        public long Interceptions { get; private set; }
        int[][] laneReceiverCache;
        readonly int[] laneReceiverCounts = new int[3];
        double ReceiverWaitX => Math.Min(Config.rules.maxWRWaitX + mods.wrWaitAdd, Config.rules.baseWRWaitX + State.levels[2] + mods.wrWaitAdd);
        void RebuildReceiverCache()
        {
            if (laneReceiverCache == null)
            {
                laneReceiverCache = new int[3][];
                for (int l = 0; l < 3; l++) laneReceiverCache[l] = new int[Config.rules.allyCap];
            }
            laneReceiverCounts[0] = laneReceiverCounts[1] = laneReceiverCounts[2] = 0;
            for (int i = 0; i < AgentCount; i++)
            {
                ref var wr = ref Agents[i];
                if (wr.role != 3 || wr.state != AgentState.AwaitPass || wr.reservedBallSlot >= 0 || wr.ballSlot >= 0) continue;
                int lane = wr.lane;
                if ((uint)lane < 3u) laneReceiverCache[lane][laneReceiverCounts[lane]++] = i;
            }
        }
        void UpdateBallQueue()
        {
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                bool eligible = a.state == AgentState.Waiting && a.ballSlot < 0 && (a.role == 0 || (a.role == 2 && FindReceiverCached(i) >= 0));
                if (eligible && !a.inBallQueue && a.waitingSince <= 0) a.waitingSince = Tick;
                a.inBallQueue = eligible;
            }
        }
        int FindReceiverCached(int qb)
        {
            ref var source = ref Agents[qb];
            int lane = source.lane;
            if ((uint)lane >= 3u || laneReceiverCache == null) return FindReceiver(qb);
            int[] list = laneReceiverCache[lane];
            int count = laneReceiverCounts[lane];
            double maxRange = Config.rules.qbBaseRange + State.levels[2] + mods.wrWaitAdd + 1e-9;
            int candidate = -1;
            for (int n = 0; n < count; n++)
            {
                int i = list[n];
                ref var wr = ref Agents[i];
                if (wr.reservedBallSlot >= 0 || wr.ballSlot >= 0 || wr.state != AgentState.AwaitPass || wr.x < source.x || wr.x - source.x > maxRange) continue;
                if (candidate < 0 || wr.x > Agents[candidate].x || (wr.x == Agents[candidate].x && (wr.waitingSince < Agents[candidate].waitingSince || (wr.waitingSince == Agents[candidate].waitingSince && wr.id < Agents[candidate].id)))) candidate = i;
            }
            return candidate;
        }
        int FindReceiver(int qb)
        {
            int candidate = -1; ref var source = ref Agents[qb];
            double maxRange = Config.rules.qbBaseRange + State.levels[2] + mods.wrWaitAdd + 1e-9;
            for (int i = 0; i < AgentCount; i++)
            {
                ref var wr = ref Agents[i];
                if (wr.role != 3 || wr.lane != source.lane || wr.state != AgentState.AwaitPass || wr.reservedBallSlot >= 0 || wr.ballSlot >= 0 || wr.x < source.x || wr.x - source.x > maxRange) continue;
                if (candidate < 0 || wr.x > Agents[candidate].x || (wr.x == Agents[candidate].x && (wr.waitingSince < Agents[candidate].waitingSince || (wr.waitingSince == Agents[candidate].waitingSince && wr.id < Agents[candidate].id)))) candidate = i;
            }
            return candidate;
        }
        void MoveReceivers(double dt)
        {
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i]; if (a.role != 3 || a.ballSlot >= 0 || a.reservedBallSlot >= 0) continue;
                if (a.state == AgentState.AwaitPass && Math.Abs(a.x - ReceiverWaitX) > 1e-9) a.state = AgentState.RouteToWait;
                if (a.state != AgentState.RouteToWait) continue;
                a.x = Toward(a.x, ReceiverWaitX, Config.roles[3].baseSpeed * (1 + Config.rules.rbSpeedPerLevel * State.levels[3]) * mods.wrSpeed * dt);
                if (Math.Abs(a.x - ReceiverWaitX) <= 1e-9) { a.state = AgentState.AwaitPass; a.waitingSince = Tick; }
            }
        }
        void PreparePass(int qb, int receiver, int slot)
        {
            ref var source = ref Agents[qb]; ref var wr = ref Agents[receiver]; ref var ball = ref Balls[slot];
            source.state = AgentState.Preparing; source.stateRemaining = mods.passPrepareSeconds;
            wr.reservedBallSlot = slot; wr.linkedAttack = ball.attackId;
            ball.sourceQBIndex = qb; ball.targetWRIndex = receiver; ball.state = BallState.Preparing;
            ball.x = ball.previousX = source.x; ball.destinationX = wr.x;
            ball.flightSeconds = (ball.destinationX - source.x) / (Config.rules.passSpeed * mods.passSpeedMult);
        }
        void UpdatePassTimers(double dt)
        {
            for (int i = 0; i < AgentCount; i++)
            {
                ref var a = ref Agents[i];
                if (a.state == AgentState.Missed)
                {
                    a.stateRemaining -= dt;
                    if (a.stateRemaining <= 1e-9) { a.state = AgentState.AwaitPass; a.waitingSince = Tick; }
                }
                else if (a.state == AgentState.QbCooldown)
                {
                    a.stateRemaining -= dt;
                    if (a.stateRemaining <= 1e-9) { a.state = AgentState.Waiting; a.waitingSince = Tick; }
                }
                else if (a.state == AgentState.Preparing)
                {
                    a.stateRemaining -= dt; if (a.stateRemaining > 1e-9) continue;
                    int slot = a.ballSlot;
                    if (slot < 0 || !Balls[slot].active || !Balls[slot].attackId.Equals(a.linkedAttack))
                    { a.ballSlot = -1; a.state = AgentState.Waiting; a.waitingSince = Tick; continue; }
                    ref var ball = ref Balls[slot];
                    if (!ValidReceiver(slot)) { ResolveAttack(ball.attackId, ball.ballId, AttackResult.Cancelled); continue; }
                    ball.state = BallState.Flying; ball.ownerIndex = -1; ball.flightElapsed = 0;
                    a.state = AgentState.QbCooldown;
                    a.stateRemaining = (Config.rules.qbCooldown / (1 + Config.rules.qbCooldownPerLevel * State.levels[2])) * mods.qbCooldownMult;
                    State.passAttempts = Amount.Add(State.passAttempts, 1, Config.rules.moneyCap);
                    Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Throw, a.lane, a.x, 2));
                }
            }
        }
        bool ValidReceiver(int slot)
        {
            var ball = Balls[slot]; int target = ball.targetWRIndex;
            return target >= 0 && target < AgentCount && Agents[target].role == 3 && Agents[target].state == AgentState.AwaitPass &&
                Agents[target].ballSlot < 0 && Agents[target].reservedBallSlot == slot && Agents[target].linkedAttack.Equals(ball.attackId);
        }
        void ReleasePassLinks(int slot, bool missed)
        {
            var ball = Balls[slot]; int qb = ball.sourceQBIndex, wr = ball.targetWRIndex;
            if (qb >= 0 && qb < AgentCount && Agents[qb].ballSlot == slot && Agents[qb].linkedAttack.Equals(ball.attackId))
            {
                Agents[qb].ballSlot = -1;
                if (Agents[qb].state == AgentState.Preparing) { Agents[qb].state = AgentState.Waiting; Agents[qb].waitingSince = Tick; }
            }
            if (wr >= 0 && wr < AgentCount && Agents[wr].reservedBallSlot == slot && Agents[wr].linkedAttack.Equals(ball.attackId))
            {
                Agents[wr].reservedBallSlot = -1;
                if (missed) { Agents[wr].state = AgentState.Missed; Agents[wr].stateRemaining = Config.rules.catchMissSeconds; }
            }
        }
        void ResolveFlyingPasses(double dt)
        {
            for (int slot = 0; slot < Balls.Length; slot++)
            {
                ref var ball = ref Balls[slot]; if (!ball.active || ball.state != BallState.Flying) continue;
                if (!ValidReceiver(slot)) { ResolveAttack(ball.attackId, ball.ballId, AttackResult.Cancelled); continue; }
                ball.previousX = ball.x; ball.flightElapsed = Math.Min(ball.flightSeconds, ball.flightElapsed + dt);
                ball.x = ball.flightSeconds <= 0 ? ball.destinationX : Config.rules.startX + (ball.destinationX - Config.rules.startX) * ball.flightElapsed / ball.flightSeconds;
                if (!ball.interceptRolled)
                {
                    int candidate = -1; double entry = double.MaxValue;
                    for (int n = 0; n < DefenseCount; n++)
                    {
                        var d = Defenders[n]; if (d.type != 2 || d.lane != ball.lane || (ball.contactedGuards & (1u << n)) != 0) continue;
                        double near = d.x - Config.rules.interceptRadius, far = d.x + Config.rules.interceptRadius;
                        if (ball.x + 1e-9 < near || ball.previousX - 1e-9 > far) continue;
                        ball.contactedGuards |= 1u << n;
                        if (d.blockRemaining > 0 || d.interceptCooldown > 1e-9) continue;
                        double contact = Math.Max(ball.previousX, near);
                        if (contact < entry || (contact == entry && (candidate < 0 || d.id < Defenders[candidate].id))) { candidate = n; entry = contact; }
                    }
                    if (candidate >= 0)
                    {
                        ball.interceptRolled = true; InterceptAttempts++; Defenders[candidate].interceptCooldown = Config.rules.interceptCooldown;
                        double baseIntercept = Clamp(
                            Config.rules.interceptBase + Config.rules.interceptPerDefense * Config.leagues[State.currentLeague - 1].defenseRating
                            - Config.rules.interceptPerWRLevel * State.levels[3],
                            Config.rules.interceptMin, mods.interceptMax);
                        double probability = Clamp(baseIntercept + mods.interceptAdd, 0.0, mods.interceptMax);
                        if (Draw() < probability) { Interceptions++; ResolveAttack(ball.attackId, ball.ballId, AttackResult.Intercepted); continue; }
                    }
                }
                if (ball.flightElapsed + 1e-9 < ball.flightSeconds) continue;
                double catchProbability = Clamp(Config.rules.catchBase + Config.rules.catchPerLevel * State.levels[3] + mods.catchAdd, 0.0, 1.0);
                if (Draw() >= catchProbability)
                { ResolveAttack(ball.attackId, ball.ballId, AttackResult.CatchMiss); continue; }
                int receiver = ball.targetWRIndex; ReleasePassLinks(slot, false);
                ball.ownerIndex = receiver; ball.state = BallState.Held;
                Agents[receiver].ballSlot = slot; Agents[receiver].linkedAttack = ball.attackId; Agents[receiver].state = AgentState.Carrying;
                State.catches = Amount.Add(State.catches, 1, Config.rules.moneyCap);
                Feedback?.Invoke(new SimulationFeedback(FeedbackKind.Catch, Agents[receiver].lane, Agents[receiver].x, 3));
            }
        }
    }
}
