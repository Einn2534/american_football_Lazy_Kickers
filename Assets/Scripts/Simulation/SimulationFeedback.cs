namespace LazyKickers.Simulation
{
    public enum FeedbackKind { Supply, Throw, Catch, Fail, Block, Touchdown, Cheer }
    public readonly struct SimulationFeedback
    {
        public readonly FeedbackKind kind;
        public readonly int lane,role,agentId;
        public readonly double x;
        public readonly long coins;
        public SimulationFeedback(FeedbackKind kind,int lane,double x,int role=-1,long coins=0,int agentId=-1)
        {this.kind=kind;this.lane=lane;this.x=x;this.role=role;this.coins=coins;this.agentId=agentId;}
    }
}
