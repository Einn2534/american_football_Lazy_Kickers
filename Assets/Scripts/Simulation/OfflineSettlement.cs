using System;
using LazyKickers.Core;
using LazyKickers.Save;

namespace LazyKickers.Simulation
{
    public sealed partial class GameSession
    {
        sealed class OfflineWork
        {
            public readonly OfflineQuote quote;
            public readonly GameState candidate;
            public readonly bool resumePaused;
            public bool committed, closing, discardSamples;
            public OfflineWork(OfflineQuote quote, GameState candidate, bool resumePaused)
            { this.quote = quote; this.candidate = candidate; this.resumePaused = resumePaused; }
        }
        OfflineWork offlineWork;
        DateTime? backgroundStartUtc;
        (DateTime start, DateTime end, bool wasPaused)? pendingBackgroundInterval;
        bool discardBackgroundSamples;
        public bool IsInBackground => backgroundStartUtc.HasValue;
        public bool AwaitingBackgroundCheckpoint => pendingBackgroundInterval.HasValue;

        public void SuspendForBackground()
        {
            if (IsInBackground) return;
            var startUtc = UtcNow();
            if (!OfflineActive && !Frozen && PrepareExternalCommand())
            {
                if (!Paused) ProcessCommands();
                if (!Frozen && SaveSnapshot(Paused ? "paused" : "running") == WriteStatus.Saved)
                    startUtc = StateValidation.ParseUtc(State.accountedThroughUtc);
            }
            backgroundStartUtc = startUtc;
        }

        public void ResumeFromBackground()
        {
            if (!backgroundStartUtc.HasValue) return;
            var startUtc = backgroundStartUtc.Value;
            backgroundStartUtc = null;
            var endUtc = UtcNow();
            if (OfflineActive)
            {
                if (endUtc < startUtc) InvalidateOfflineIncomeSamples();
                return;
            }
            if (endUtc >= startUtc && (endUtc - startUtc).TotalSeconds < config.rules.suspendThreshold) return;
            if (store?.HasPending == true)
                pendingBackgroundInterval = (startUtc, endUtc, Paused);
            else if (!BeginOfflineSettlement(startUtc, endUtc, Paused, true)) return;
            RetryOfflineSettlement();
        }

        public bool OfflineActive => AwaitingBackgroundCheckpoint || offlineWork != null;
        public bool OfflinePending => AwaitingBackgroundCheckpoint || (offlineWork != null && !offlineWork.committed);
        public bool OfflineResultReady => offlineWork?.committed ?? false;
        public bool OfflineClosing => offlineWork?.closing ?? false;
        public bool OfflineSamplesInvalidated => offlineWork?.discardSamples ?? false;
        public void InvalidateOfflineIncomeSamples()
        {
            if (AwaitingBackgroundCheckpoint) discardBackgroundSamples = true;
            else if (offlineWork != null) offlineWork.discardSamples = true;
        }
        public OfflineQuote OfflineResult => offlineWork?.quote ?? default;
        public event Action<OfflineQuote> OfflineSettled;
        public bool BeginOfflineSettlement(DateTime originUtc, DateTime endUtc, bool wasPaused, bool useCurrentSamples)
        {
            if (store == null || saving || OfflineActive || (store.HasPending) || pendingTransition != null) return false;
            if (useCurrentSamples) IncomeSamples.FreezeRate(State.offline);
            var quote = OfflineCalculator.Quote(config, State, originUtc, endUtc, wasPaused);
            var candidate = SaveCodec.Clone(State); long cap = config.rules.moneyCap;
            candidate.coins = Amount.Add(candidate.coins, quote.coins, cap);
            candidate.lifetimeIncome = Amount.Add(candidate.lifetimeIncome, quote.coins, cap);
            candidate.lifetimeOfflineIncome = Amount.Add(candidate.lifetimeOfflineIncome, quote.coins, cap);
            CreditOfflineTouchdowns(candidate, quote.touchdowns, cap);
            candidate.offline.claimSequence = Amount.Add(candidate.offline.claimSequence, 1, long.MaxValue);
            if (quote.clockReversed) candidate.offline.ResetSamples();
            if (!wasPaused && !quote.clockReversed)
            {
                double elapsed = (endUtc - originUtc).TotalSeconds;
                candidate.cheerCooldownRemaining = Math.Max(0, candidate.cheerCooldownRemaining - elapsed);
                candidate.shopRewardCooldownRemaining = Math.Max(0, candidate.shopRewardCooldownRemaining - elapsed);
            }
            candidate.lastSessionState = "paused";
            offlineWork = new OfflineWork(quote, candidate, wasPaused); Paused = true;
            return true;
        }
        /// <summary>Counts offline touchdowns toward the current league, the season and the lifetime records.</summary>
        static void CreditOfflineTouchdowns(GameState state, long touchdowns, long cap)
        {
            if (touchdowns <= 0) return;
            state.lifetimeTD = Amount.Add(state.lifetimeTD, touchdowns, cap);
            state.seasonTD = Amount.Add(state.seasonTD, touchdowns, cap);
            var league = state.leagues[state.currentLeague - 1];
            league.td = Amount.Add(league.td, touchdowns, cap);
            // Runners and receivers share them like this season so far, so the role records still add up.
            decimal runners = state.seasonRoleTD[0], receivers = state.seasonRoleTD[3];
            long received = receivers <= 0 ? 0 : (long)decimal.Floor(touchdowns * (receivers / (runners + receivers)));
            CreditRole(state, 3, received, cap);
            CreditRole(state, 0, touchdowns - received, cap);
        }
        static void CreditRole(GameState state, int role, long touchdowns, long cap)
        {
            state.roleTD[role] = Amount.Add(state.roleTD[role], touchdowns, cap);
            state.seasonRoleTD[role] = Amount.Add(state.seasonRoleTD[role], touchdowns, cap);
        }
        public WriteStatus ReceiveOfflineDouble(string season, string token, long sequence, long bonusCoins, long bonusTouchdowns)
        {
            if (season != State.seasonId || !Guid.TryParseExact(token, "N", out _)
                || sequence <= 0 || bonusCoins < 0 || bonusCoins > config.rules.moneyCap
                || bonusTouchdowns < 0 || bonusTouchdowns > config.rules.moneyCap || (bonusCoins == 0 && bonusTouchdowns == 0))
                return WriteStatus.Failed;
            if (State.lastOfflineDoubledSequence == sequence && State.lastClubRewardId == token)
                return WriteStatus.Saved;
            if (sequence != State.offline.claimSequence || State.lastOfflineDoubledSequence >= sequence)
                return WriteStatus.Failed;
            if (!PrepareExternalCommand() || store == null || saving || Frozen || OfflineClosing || transitionQueued || count > 0)
                return WriteStatus.Failed;
            var candidate = SaveCodec.Clone(State);
            long cap = config.rules.moneyCap;
            candidate.coins = Amount.Add(candidate.coins, bonusCoins, cap);
            candidate.lifetimeIncome = Amount.Add(candidate.lifetimeIncome, bonusCoins, cap);
            candidate.lifetimeOfflineIncome = Amount.Add(candidate.lifetimeOfflineIncome, bonusCoins, cap);
            CreditOfflineTouchdowns(candidate, bonusTouchdowns, cap);
            // Time away often finishes the league goal by itself, so the ad also starts a boost. Pack owners already have 2x.
            if (!candidate.adFreeBoostOwned)
                candidate.adBoostRemaining = Math.Min(AdBoostCapSeconds, Math.Max(0.0, candidate.adBoostRemaining) + AdBoostSeconds);
            candidate.lastOfflineDoubledSequence = sequence;
            candidate.lastClubRewardId = token;
            return CommitImportant(candidate, TransitionKind.OfflineDouble);
        }
        public WriteStatus RetryOfflineSettlement()
        {
            if (store == null || saving) return WriteStatus.Failed;
            if (pendingBackgroundInterval.HasValue)
            {
                // Resolve the departure write before choosing the authoritative income and wallet.
                // Retry waits must not extend the absence quoted at the first foreground callback.
                var interval = pendingBackgroundInterval.Value;
                if (store.HasPending)
                {
                    saving = true;
                    try
                    {
                        if (ResolvePendingSnapshot() == WriteStatus.Uncertain) return WriteStatus.Uncertain;
                    }
                    finally { saving = false; SaveAttemptFinished?.Invoke(); }
                }
                pendingBackgroundInterval = null;
                if (!BeginOfflineSettlement(interval.start, interval.end, interval.wasPaused, true))
                {
                    pendingBackgroundInterval = interval;
                    return WriteStatus.Failed;
                }
                if (discardBackgroundSamples) InvalidateOfflineIncomeSamples();
                discardBackgroundSamples = false;
            }
            if (offlineWork == null) return WriteStatus.Failed;
            if (offlineWork.committed) return offlineWork.closing ? CloseOfflineResult() : WriteStatus.Saved;
            saving = true;
            try
            {
                if (store.HasPending)
                {
                    var resolved = store.ResolvePending();
                    if (resolved == WriteStatus.Saved) { PublishOfflineSettlement(); return resolved; }
                    if (resolved == WriteStatus.Uncertain) { SaveError = store.Error; return resolved; }
                    // The previous candidate did not reach disk. Keep its quote and try the same amount.
                }
                var candidate = SaveCodec.Clone(offlineWork.candidate);
                var now = UtcNow();
                if (now < offlineWork.quote.endUtc || now < StateValidation.ParseUtc(State.accountedThroughUtc)) offlineWork.discardSamples = true;
                if (offlineWork.discardSamples) candidate.offline.ResetSamples();
                candidate.savedAtUtc = candidate.accountedThroughUtc = now.ToString("O");
                candidate.lastSessionState = "paused";
                var result = store.Save(candidate);
                if (result == WriteStatus.Saved) PublishOfflineSettlement(); else SaveError = store.Error;
                return result;
            }
            finally { saving = false; SaveAttemptFinished?.Invoke(); }
        }
        void PublishOfflineSettlement()
        {
            State = store.ReadCommittedState(); Simulation.ReplaceState(State); offlineWork.committed = true; SaveError = null; Paused = true;
            if (!offlineWork.quote.paused) Simulation.EndCheer();
            Simulation.Recent.Clear();
            head = count = 0; transitionQueued = false;
            if (offlineWork.discardSamples) State.offline.ResetSamples();
            Saved?.Invoke(store.Revision, "paused"); OfflineSettled?.Invoke(offlineWork.quote);
        }
        public WriteStatus CloseOfflineResult()
        {
            if (!OfflineResultReady || store == null || saving) return WriteStatus.Failed;
            bool resumePaused = offlineWork.resumePaused;
            saving = true;
            try
            {
                if (store.HasPending)
                {
                    bool wasClosing = offlineWork.closing;
                    var resolved = store.ResolvePending();
                    if (resolved == WriteStatus.Uncertain) { SaveError = store.Error; return resolved; }
                    if (resolved == WriteStatus.Saved)
                    {
                        ApplySaveMetadata();
                        if (wasClosing && !offlineWork.discardSamples) { FinishOfflineClose(resumePaused); return WriteStatus.Saved; }
                    }
                }
                var candidate = SaveCodec.Clone(State); candidate.lastSessionState = resumePaused ? "paused" : "running";
                var now = UtcNow();
                if (now < offlineWork.quote.endUtc || now < StateValidation.ParseUtc(State.accountedThroughUtc)) offlineWork.discardSamples = true;
                if (offlineWork.discardSamples) candidate.offline.ResetSamples();
                candidate.savedAtUtc = candidate.accountedThroughUtc = now.ToString("O"); offlineWork.closing = true;
                var result = store.Save(candidate);
                if (result == WriteStatus.Saved) { ApplySaveMetadata(); FinishOfflineClose(resumePaused); }
                else { offlineWork.closing = result == WriteStatus.Uncertain; SaveError = store.Error; }
                return result;
            }
            finally { saving = false; SaveAttemptFinished?.Invoke(); }
        }
        void FinishOfflineClose(bool resumePaused) { if (offlineWork.discardSamples) State.offline.ResetSamples(); offlineWork = null; Paused = resumePaused; SaveError = null; Saved?.Invoke(store.Revision, resumePaused ? "paused" : "running"); }
    }
}
