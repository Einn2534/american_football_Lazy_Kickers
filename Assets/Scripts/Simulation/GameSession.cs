using System;
using LazyKickers.Core;
using LazyKickers.Economy;
using LazyKickers.Save;

namespace LazyKickers.Simulation
{
    public sealed class GameSession
    {
        struct PurchaseCommand { public PurchaseKind kind; public int index; public PurchaseAmount amount; }
        readonly PurchaseCommand[] commands=new PurchaseCommand[64];
        readonly GameConfig config;
        readonly SaveStore store;
        int head,count;
        bool saving;
        public readonly GameState State;
        public readonly FootballSimulation Simulation;
        public readonly EconomyService Economy;
        public bool Paused { get; private set; }
        public bool Frozen => store?.HasPending ?? false;
        public string SaveError { get; private set; }
        public string LastSuccessUtc => store?.LastSuccessUtc;
        public PurchaseQuote LastPurchase { get; private set; }
        public event Action<PurchaseKind,int,PurchaseQuote> Purchased;
        public event Action<long,string> Saved;
        public GameSession(GameConfig config,GameState state,SaveStore store=null)
        {
            this.config=config; State=state; this.store=store;
            Economy=new EconomyService(config); Simulation=new FootballSimulation(config,state);
        }
        public bool EnqueuePurchase(PurchaseKind kind,int index,PurchaseAmount amount)
        {
            if(Paused || Frozen || count==commands.Length) return false;
            commands[(head+count)%commands.Length]=new PurchaseCommand { kind=kind,index=index,amount=amount }; count++; return true;
        }
        public void Step()
        {
            if(Paused || Frozen || saving) return;
            while(count>0)
            {
                var command=commands[head]; head=(head+1)%commands.Length; count--;
                bool purchased=Economy.TryPurchase(State,command.kind,command.index,command.amount,out var receipt);
                LastPurchase=receipt;
                if(purchased) { Simulation.SyncRoster(); Purchased?.Invoke(command.kind,command.index,receipt); }
            }
            Simulation.Step();
        }
        public void SetPaused(bool value) { Paused=value; }
        public WriteStatus SaveSnapshot(string sessionState)
        {
            if(store==null) { SaveError="保存先が接続されていません。"; return WriteStatus.Failed; }
            if(saving) return WriteStatus.Failed;
            saving=true;
            try
            {
                WriteStatus result;
                if(store.HasPending)
                {
                    result=store.ResolvePending();
                    if(result!=WriteStatus.Saved) { SaveError=store.Error; return result; }
                    ApplySaveMetadata();
                }
                var snapshot=SaveCodec.Clone(State);
                snapshot.lastSessionState=sessionState;
                snapshot.savedAtUtc=snapshot.accountedThroughUtc=DateTime.UtcNow.ToString("O");
                result=store.Save(snapshot);
                if(result==WriteStatus.Saved)
                {
                    ApplySaveMetadata(); SaveError=null; Saved?.Invoke(store.Revision,sessionState);
                }
                else SaveError=store.Error;
                return result;
            }
            finally { saving=false; }
        }
        void ApplySaveMetadata()
        {
            var committed=store.ReadCommittedState();
            State.savedAtUtc=committed.savedAtUtc; State.accountedThroughUtc=committed.accountedThroughUtc; State.lastSessionState=committed.lastSessionState;
        }
    }
}
