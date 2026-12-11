using System;
using LazyKickers.Core;
using LazyKickers.Economy;
using LazyKickers.Save;
using LazyKickers.Progression;

namespace LazyKickers.Simulation
{
    public sealed partial class GameSession
    {
        struct PurchaseCommand { public PurchaseKind kind; public int index, league; public PurchaseAmount amount; public bool isMilestone; }
        readonly PurchaseCommand[] commands = new PurchaseCommand[64];
        readonly GameConfig config;
        readonly SaveStore store;
        readonly Func<DateTime> utcNow;
        int head, count;
        bool saving, transitionQueued;
        GameState pendingTransition;
        enum TransitionKind { League, Prestige, Result, Settings, ClubReward, OfflineDouble }
        TransitionKind pendingKind;
        public GameState State { get; private set; }
        public readonly FootballSimulation Simulation;
        public readonly EconomyService Economy;
        public bool Paused { get; private set; }
        public bool Frozen => IsInBackground || (store?.HasPending ?? false) || OfflinePending;
        public string SaveError { get; private set; }
        public string LastSuccessUtc => store?.LastSuccessUtc;
        public PurchaseQuote LastPurchase { get; private set; }
        public double SimulationSpeed => PrestigePreview.SimulationSpeedFactor(
            State?.metaTiers != null && State.metaTiers.Length > 4 ? State.metaTiers[4] : 0);
        public event Action<PurchaseKind, int, PurchaseQuote> Purchased;
        public event Action<int, PurchaseQuote> MilestonePurchased;
        public event Action<PurchaseReason> PurchaseRejected;
        public event Action<long, string> Saved;
        public event Action<int> LeagueChanged;
        public event Action<int> LeagueCleared;
        public event Action<int> PrestigeChanged;
        public event Action<string> TacticChanged;
        public event Action ResultConfirmed;
        public event Action SaveAttemptFinished;
        public event Action<int> AchievementUnlocked;
        public Func<bool> BeforeExternalCommand;
        public bool PrepareExternalCommand() => !IsInBackground && (BeforeExternalCommand?.Invoke() ?? true);
        public bool TryCheer()
        {
            if (!PrepareExternalCommand() || Paused || Frozen || saving || transitionQueued || OfflineActive) return false;
            return Simulation.TryStartCheer();
        }
        public GameSession(GameConfig config, GameState state, SaveStore store = null, Func<DateTime> utcNow = null)
        {
            this.config = config; State = state; this.store = store; this.utcNow = utcNow ?? (() => DateTime.UtcNow);
            MilestoneTracker.Evaluate(config, State);
            Economy = new EconomyService(config); Simulation = new FootballSimulation(config, state);
        }
        public bool EnqueuePurchase(PurchaseKind kind, int index, PurchaseAmount amount)
        {
            if (!PrepareExternalCommand()) return false;
            if (Paused || Frozen || saving || transitionQueued || count == commands.Length) return false;
            commands[(head + count) % commands.Length] = new PurchaseCommand { kind = kind, index = index, amount = amount }; count++; return true;
        }
        public bool EnqueueMilestone(int index)
        {
            if (!PrepareExternalCommand()) return false;
            if (Paused || Frozen || saving || transitionQueued || count == commands.Length) return false;
            commands[(head + count) % commands.Length] = new PurchaseCommand { index = index, isMilestone = true }; count++; return true;
        }
        public bool TryPurchaseMilestone(int index)
        {
            if (!PrepareExternalCommand() || Frozen || saving || transitionQueued || OfflineActive) return false;
            bool purchased = Economy.TryPurchaseMilestone(State, index, out var receipt);
            LastPurchase = receipt;
            if (purchased)
            {
                Simulation.SyncModifiers();
                EvaluateMilestones();
                MilestonePurchased?.Invoke(index, receipt);
            }
            else PurchaseRejected?.Invoke(receipt.reason);
            return purchased;
        }
        public bool EnqueueLeague(int target)
        {
            if (!PrepareExternalCommand()) return false;
            if (Paused || Frozen || saving || transitionQueued || count == commands.Length || !ProgressionService.CanMove(config, State, target)) return false;
            commands[(head + count) % commands.Length] = new PurchaseCommand { league = target }; count++; transitionQueued = true; return true;
        }
        public void Step()
        {
            if (Paused || Frozen || saving) return;
            ProcessCommands();
            if (Frozen) return;
            Simulation.Step();
            if (ProgressionService.Evaluate(config, State))
            {
                int clearedLeague = State.currentLeague;
                LeagueCleared?.Invoke(clearedLeague);
                int nextLeague = clearedLeague + 1;
                if (State.metaTiers != null && State.metaTiers.Length > 3 && State.metaTiers[3] >= 3
                    && ProgressionService.CanMove(config, State, nextLeague))
                {
                    EnqueueLeague(nextLeague);
                }
            }
            EvaluateMilestones();
        }
        void ProcessCommands()
        {
            while (count > 0)
            {
                var command = commands[head]; head = (head + 1) % commands.Length; count--;
                if (command.league > 0)
                {
                    transitionQueued = false; MoveLeague(command.league);
                    if (Frozen) return;
                    continue;
                }
                if (command.isMilestone)
                {
                    bool purchasedMilestone = Economy.TryPurchaseMilestone(State, command.index, out var milestoneReceipt);
                    LastPurchase = milestoneReceipt;
                    if (purchasedMilestone)
                    {
                        Simulation.SyncModifiers();
                        EvaluateMilestones();
                        MilestonePurchased?.Invoke(command.index, milestoneReceipt);
                    }
                    else PurchaseRejected?.Invoke(milestoneReceipt.reason);
                    continue;
                }
                bool purchased = Economy.TryPurchase(State, command.kind, command.index, command.amount, out var receipt);
                LastPurchase = receipt;
                if (purchased) { Simulation.SyncRoster(); EvaluateMilestones(); Purchased?.Invoke(command.kind, command.index, receipt); }
                else PurchaseRejected?.Invoke(receipt.reason);
            }
        }
        void MoveLeague(int target)
        {
            if (store == null || !ProgressionService.CanMove(config, State, target)) return;
            var candidate = SaveCodec.Clone(State); ProgressionService.ApplyMove(config, candidate, target);
            CommitImportant(candidate, TransitionKind.League);
        }
        public bool CanPrestige(string seasonId) => seasonId == State.seasonId;
        public PrestigePreview PreviewPrestige()
            => PreviewPrestige(State.rewardBonusTier, State.supplyBonusTier, State.cashBonusTier, State.metaTiers);
        public PrestigePreview PreviewPrestige(int rewardTier, int supplyTier, int cashTier)
            => PreviewPrestige(rewardTier, supplyTier, cashTier, State.metaTiers);
        public PrestigePreview PreviewPrestige(int rewardTier, int supplyTier, int cashTier, int[] metaTiers)
            => new PrestigePreview(config, State, rewardTier, supplyTier, cashTier, metaTiers);
        public WriteStatus UpdateSettings(Action<GameSettings> edit)
            => UpdatePresentationState(s => edit(s.settings));
        public WriteStatus SetAdFreeBoostOwned(bool owned)
        {
            if (State.adFreeBoostOwned == owned) return WriteStatus.Saved;
            // Income samples hold pre-boost amounts, so ownership changes keep the offline rate.
            if (store == null)
            {
                State.adFreeBoostOwned = owned;
                return WriteStatus.Saved;
            }
            return UpdatePresentationState(s => s.adFreeBoostOwned = owned);
        }
        public WriteStatus SetTactic(string tacticId)
        {
            if (string.IsNullOrEmpty(tacticId)) return WriteStatus.Failed;
            if (config.tactics != null)
            {
                TacticDefinition found = null;
                for (int i = 0; i < config.tactics.Length; i++)
                    if (config.tactics[i] != null && config.tactics[i].id == tacticId) { found = config.tactics[i]; break; }
                if (found == null) return WriteStatus.Failed;
                if (tacticId != "balanced" && found.unlockLeague > State.highestLeague) return WriteStatus.Failed;
            }
            if (State.activeTactic == tacticId) return WriteStatus.Saved;
            if (store == null)
            {
                State.activeTactic = tacticId;
                State.offline.ResetSamples();
                Simulation.SyncModifiers();
                TacticChanged?.Invoke(tacticId);
                return WriteStatus.Saved;
            }
            return UpdatePresentationState(s =>
            {
                s.activeTactic = tacticId;
                s.offline.ResetSamples();
            });
        }
        public WriteStatus ReceiveClubReward(string seasonId, string receipt, long coins)
        {
            if (seasonId != State.seasonId || !Guid.TryParseExact(receipt, "N", out _) || coins <= 0 || coins > config.rules.moneyCap)
                return WriteStatus.Failed;
            if (State.lastClubRewardId == receipt) return WriteStatus.Saved;
            if (!PrepareExternalCommand() || store == null || saving || Frozen || OfflineActive || transitionQueued || count > 0)
                return WriteStatus.Failed;
            var candidate = SaveCodec.Clone(State);
            candidate.coins = Amount.Add(candidate.coins, coins, config.rules.moneyCap);
            candidate.lifetimeIncome = Amount.Add(candidate.lifetimeIncome, coins, config.rules.moneyCap);
            candidate.lastClubRewardId = receipt;
            candidate.shopRewardCooldownRemaining = ShopRewardCooldownSeconds;
            return CommitImportant(candidate, TransitionKind.ClubReward);
        }
        public const double ShopRewardCooldownSeconds = 600;
        public WriteStatus ReceiveClubBoost(string season, string token, double seconds)
        {
            if (season != State.seasonId || !Guid.TryParseExact(token, "N", out _)
                || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0)
                return WriteStatus.Failed;
            if (State.lastClubRewardId == token) return WriteStatus.Saved;
            if (!PrepareExternalCommand() || store == null || saving || Frozen || OfflineActive || transitionQueued || count > 0)
                return WriteStatus.Failed;
            var candidate = SaveCodec.Clone(State);
            candidate.adBoostRemaining = Math.Min(7200.0, Math.Max(0.0, candidate.adBoostRemaining) + seconds);
            candidate.lastClubRewardId = token;
            return CommitImportant(candidate, TransitionKind.ClubReward);
        }
        public WriteStatus DismissGuide(int index, bool all)
        {
            if (index < 0 || index >= 8) return WriteStatus.Failed;
            return UpdatePresentationState(s =>
            {
                if (all) { s.tutorialAllSkipped = true; foreach (var flag in s.tutorial) flag.skipped = true; }
                else s.tutorial[index].skipped = true;
            });
        }
        WriteStatus UpdatePresentationState(Action<GameState> edit)
        {
            if (!PrepareExternalCommand() || store == null || saving || Frozen || OfflineActive || transitionQueued || count > 0) return WriteStatus.Failed;
            var candidate = SaveCodec.Clone(State); edit(candidate);
            return CommitImportant(candidate, TransitionKind.Settings);
        }
        public WriteStatus ConfirmPrestige(string seasonId)
            => ConfirmPrestige(seasonId, State.rewardBonusTier, State.supplyBonusTier, State.cashBonusTier, State.metaTiers);
        public WriteStatus ConfirmPrestige(string seasonId, int rewardTier, int supplyTier, int cashTier)
            => ConfirmPrestige(seasonId, rewardTier, supplyTier, cashTier, State.metaTiers);
        public WriteStatus ConfirmPrestige(string seasonId, int rewardTier, int supplyTier, int cashTier, int[] metaTiers)
        {
            if (!PrepareExternalCommand()) return WriteStatus.Failed;
            if (store == null || saving || Frozen || OfflineActive || transitionQueued || count > 0 || !CanPrestige(seasonId)) return WriteStatus.Failed;
            var opening = PreviewPrestige(rewardTier, supplyTier, cashTier, metaTiers);
            if (!opening.Valid) return WriteStatus.Failed;
            var candidate = SaveCodec.Clone(State);
            ProgressionService.ApplyPrestige(config, candidate, opening);
            return CommitImportant(candidate, TransitionKind.Prestige);
        }
        public WriteStatus ConfirmResult(string seasonId)
        {
            if (!PrepareExternalCommand()) return WriteStatus.Failed;
            if (store == null || saving || Frozen || OfflineActive || transitionQueued || count > 0 || seasonId != State.seasonId || !State.champion) return WriteStatus.Failed;
            if (State.seasonResultSeen) return WriteStatus.Saved;
            var candidate = SaveCodec.Clone(State); candidate.firstEndingSeen = candidate.seasonResultSeen = true;
            return CommitImportant(candidate, TransitionKind.Result);
        }
        WriteStatus CommitImportant(GameState candidate, TransitionKind kind)
        {
            MilestoneTracker.Evaluate(config, candidate);
            candidate.savedAtUtc = candidate.accountedThroughUtc = UtcNow().ToString("O");
            candidate.lastSessionState = Paused ? "paused" : "running";
            saving = true;
            try
            {
                var result = store.Save(candidate);
                if (result == WriteStatus.Saved) PublishTransition(kind);
                else { SaveError = store.Error; if (result == WriteStatus.Uncertain) { pendingTransition = candidate; pendingKind = kind; } }
                return result;
            }
            finally { saving = false; SaveAttemptFinished?.Invoke(); }
        }
        void PublishTransition(TransitionKind kind)
        {
            var committed = store.ReadCommittedState();
            int newly = 0; for (int i = 0; i < 15; i++) if (committed.achievements[i] && !State.achievements[i]) newly |= 1 << i;
            bool tacticUpdated = false;
            if (kind == TransitionKind.ClubReward)
            {
                // A wallet receipt must not reset the players currently crossing the field.
                State.coins = committed.coins; State.lifetimeIncome = committed.lifetimeIncome;
                State.lastClubRewardId = committed.lastClubRewardId;
                State.adBoostRemaining = committed.adBoostRemaining;
                State.shopRewardCooldownRemaining = committed.shopRewardCooldownRemaining;
                State.achievements = committed.achievements; State.tutorial = committed.tutorial;
                ApplySaveMetadata();
            }
            else if (kind == TransitionKind.OfflineDouble)
            {
                State.coins = committed.coins; State.lifetimeIncome = committed.lifetimeIncome;
                State.lifetimeOfflineIncome = committed.lifetimeOfflineIncome;
                State.lastOfflineDoubledSequence = committed.lastOfflineDoubledSequence;
                State.lastClubRewardId = committed.lastClubRewardId;
                State.achievements = committed.achievements; State.tutorial = committed.tutorial;
                ApplySaveMetadata();
            }
            else if (kind == TransitionKind.Result || kind == TransitionKind.Settings)
            {
                tacticUpdated = State.activeTactic != committed.activeTactic;
                State.firstEndingSeen = committed.firstEndingSeen; State.seasonResultSeen = committed.seasonResultSeen;
                State.adFreeBoostOwned = committed.adFreeBoostOwned;
                State.activeTactic = committed.activeTactic;
                ApplySaveMetadata();
                State.achievements = committed.achievements; State.tutorial = committed.tutorial;
                State.settings = committed.settings;
                State.tutorialAllSkipped = committed.tutorialAllSkipped;
                if (tacticUpdated) Simulation.SyncModifiers();
            }
            else
            {
                State = committed;
                Simulation.ReplaceState(State);
                if (kind == TransitionKind.Prestige)
                {
                    Simulation.Recent.Clear();
                    Simulation.EndCheer();
                }
                head = count = 0;
                transitionQueued = false;
            }
            pendingTransition = null; SaveError = null; Saved?.Invoke(store.Revision, State.lastSessionState);
            AnnounceAchievements(newly);
            if (tacticUpdated) TacticChanged?.Invoke(State.activeTactic);
            if (kind == TransitionKind.League) LeagueChanged?.Invoke(State.currentLeague);
            else if (kind == TransitionKind.Prestige) PrestigeChanged?.Invoke(State.prestigeCount);
            else if (kind == TransitionKind.Result) ResultConfirmed?.Invoke();
        }
        void EvaluateMilestones() => AnnounceAchievements(MilestoneTracker.Evaluate(config, State));
        void AnnounceAchievements(int bits) { for (int i = 0; i < 15; i++) if ((bits & (1 << i)) != 0) AchievementUnlocked?.Invoke(i); }
        bool pausing;
        public void SetPaused(bool value)
        {
            if (pausing) return;
            if (!value && OfflineActive) return;
            if (!PrepareExternalCommand()) return;
            pausing = true;
            try
            {
                bool shouldDrain = value && !Paused && !Frozen && !saving;
                Paused = value;
                if (shouldDrain) ProcessCommands();
            }
            finally { pausing = false; }
        }
        public WriteStatus SaveSnapshot(string sessionState, GameSettings preferences = null)
        {
            if (OfflinePending) { SaveError = "不在精算の保存を再試行してください。進行と通常保存を停止しています。"; return WriteStatus.Failed; }
            if (OfflineClosing) { SaveError = "結果を閉じる保存の確定を再試行してください。"; return WriteStatus.Failed; }
            if (OfflineActive && sessionState == "running") { SaveError = "不在精算の結果を閉じてから再開してください。"; return WriteStatus.Failed; }
            if (store == null) { SaveError = "保存先が接続されていません。"; return WriteStatus.Failed; }
            if (saving) return WriteStatus.Failed;
            if (!PrepareExternalCommand()) return WriteStatus.Failed;
            saving = true;
            try
            {
                WriteStatus result;
                if (store.HasPending)
                {
                    bool hadTransition = pendingTransition != null;
                    result = ResolvePendingSnapshot();
                    if (result != WriteStatus.Saved) return result;
                    if (hadTransition && preferences == null && State.lastSessionState == sessionState) return WriteStatus.Saved;
                }
                IncomeSamples.FreezeRate(State.offline);
                var snapshot = SaveCodec.Clone(State);
                if (preferences != null) snapshot.settings = UnityEngine.JsonUtility.FromJson<GameSettings>(UnityEngine.JsonUtility.ToJson(preferences));
                if (OfflineSamplesInvalidated) snapshot.offline.ResetSamples();
                snapshot.lastSessionState = sessionState;
                var stamp = UtcNow(); bool reversed = stamp < StateValidation.ParseUtc(State.accountedThroughUtc);
                if (reversed) snapshot.offline.ResetSamples();
                snapshot.savedAtUtc = snapshot.accountedThroughUtc = stamp.ToString("O");
                result = store.Save(snapshot);
                if (result == WriteStatus.Saved)
                {
                    ApplySaveMetadata(); if (OfflineSamplesInvalidated || reversed) State.offline.ResetSamples();
                    if (preferences != null) State.settings = store.ReadCommittedState().settings;
                    SaveError = null; Saved?.Invoke(store.Revision, sessionState);
                }
                else SaveError = store.Error;
                return result;
            }
            finally { saving = false; SaveAttemptFinished?.Invoke(); }
        }
        WriteStatus ResolvePendingSnapshot()
        {
            var result = store.ResolvePending();
            if (result == WriteStatus.Saved)
            {
                if (pendingTransition != null) PublishTransition(pendingKind); else ApplySaveMetadata();
            }
            else
            {
                if (result == WriteStatus.Failed) pendingTransition = null;
                SaveError = store.Error;
            }
            return result;
        }
        void ApplySaveMetadata()
        {
            var committed = store.ReadCommittedState();
            State.savedAtUtc = committed.savedAtUtc; State.accountedThroughUtc = committed.accountedThroughUtc; State.lastSessionState = committed.lastSessionState;
            // A resolved ordinary snapshot can contain a rollback reset or title preferences.
            // Simulation is frozen while the write is uncertain; publish those confirmed fields too.
            State.offline = committed.offline; State.settings = committed.settings;
        }
        DateTime UtcNow()
        {
            var now = utcNow(); if (now.Kind != DateTimeKind.Utc) throw new InvalidOperationException("UTC clock required"); return now;
        }
    }
}
