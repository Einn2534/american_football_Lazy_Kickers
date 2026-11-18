using System.Collections.Generic;
using LazyKickers.Simulation;
using UnityEngine;

namespace LazyKickers.UI
{
    public sealed class FieldGraphic : UnityEngine.UI.MaskableGraphic
    {
        FootballSimulation simulation;
        readonly List<UnityEngine.UI.Graphic> layers=new List<UnityEngine.UI.Graphic>(9);
        Texture2D background;int shownLeague;
        public float Interpolation;
        public FootballSimulation Simulation {get=>simulation;set{simulation=value;if(layers.Count==0)CreateLayers();SetVerticesDirty();}}
        public override Texture mainTexture=>background==null?Texture2D.whiteTexture:background;
        public Rect PlayArea
        {
            get{Rect r=rectTransform.rect;return new Rect(r.xMin,r.yMin,r.width,Mathf.Max(1,r.height-30));}
        }
        public Vector2 Position(double x,int lane,float offset=0)
        {
            Rect r=PlayArea;
            float inset=Mathf.Clamp(r.height*.075f,18,32);
            return new Vector2(r.xMin+inset+(float)x/100*Mathf.Max(1,r.width-2*inset),
                r.yMin+inset+(Simulation.Config.rules.lanes[lane]+offset)/60*Mathf.Max(1,r.height-2*inset));
        }
        void CreateLayers()
        {
            for(int role=0;role<5;role++){AddActors(role,false);if(role==0||role==2||role==3)AddActors(role,true);}
            Layer<FieldBallLayer>("Footballs").Owner=this;Layer<FieldDefenseMarks>("DefenseDecorations").Owner=this;
        }
        void AddActors(int role,bool holding)=>Layer<FieldActorLayer>("Actors"+role+(holding?"Holding":"")).Configure(this,role,holding);
        T Layer<T>(string name) where T:UnityEngine.UI.Graphic
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(T));var r=go.GetComponent<RectTransform>();r.SetParent(transform,false);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            var layer=go.GetComponent<T>();layer.raycastTarget=false;layers.Add(layer);return layer;
        }
        public override void SetVerticesDirty()
        {
            base.SetVerticesDirty();if(layers==null)return;
            foreach(var layer in layers)if(layer!=null)layer.SetVerticesDirty();
            if(Simulation!=null&&shownLeague!=Simulation.State.currentLeague)
            {shownLeague=Simulation.State.currentLeague;background=Resources.Load<Texture2D>("Art/Field"+shownLeague);SetMaterialDirty();}
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();if(Simulation==null)return;Rect r=PlayArea;
            Quad(mesh,r,new Rect(0,0,1,488f/540),Color.white);
            Quad(mesh,new Rect(r.xMin,r.yMax,r.width,30),new Rect(0,488f/540,1,52f/540),Color.white);
        }
        internal static void Quad(UnityEngine.UI.VertexHelper mesh,Rect r,Rect uv,Color tint,bool flip=false)
        {
            int n=mesh.currentVertCount;float l=flip?uv.xMax:uv.xMin,rr=flip?uv.xMin:uv.xMax;
            mesh.AddVert(new Vector3(r.xMin,r.yMin),tint,new Vector2(l,uv.yMin));mesh.AddVert(new Vector3(r.xMin,r.yMax),tint,new Vector2(l,uv.yMax));
            mesh.AddVert(new Vector3(r.xMax,r.yMax),tint,new Vector2(rr,uv.yMax));mesh.AddVert(new Vector3(r.xMax,r.yMin),tint,new Vector2(rr,uv.yMin));
            mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
        }
    }
    public sealed class FieldActorLayer : UnityEngine.UI.MaskableGraphic
    {
        FieldGraphic owner;int role;bool holding;Texture2D sheet;
        public override Texture mainTexture=>sheet==null?Texture2D.whiteTexture:sheet;
        public void Configure(FieldGraphic owner,int role,bool holding)
        {
            this.owner=owner;this.role=role;this.holding=holding;
            string name=role==0?"RB":role==1?"OL":role==2?"QB":role==3?"WR":"Defense";
            sheet=Resources.Load<Texture2D>("Art/"+name+(holding?"Holding":""));SetMaterialDirty();
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();var sim=owner?.Simulation;if(sim==null)return;
            if(role==4)
            {
                for(int i=0;i<sim.DefenseCount;i++)
                {
                    var d=sim.Defenders[i];var p=owner.Position(d.previousX+(d.x-d.previousX)*owner.Interpolation,d.lane);
                    int frame=d.blockRemaining>0?5+(int)(sim.Tick/4%2):System.Math.Abs(d.x-d.previousX)<1e-8?4:(int)(sim.Tick/3%4);
                    Draw(mesh,p,frame,d.x<=d.previousX,Size);
                }
                return;
            }
            for(int i=0;i<sim.AgentCount;i++)
            {
                var a=sim.Agents[i];if(a.role!=role)continue;
                bool carrier=a.state==AgentState.Carrying||a.state==AgentState.Preparing;if((role==0||role==2||role==3)&&carrier!=holding)continue;
                int frame;
                switch(a.state)
                {
                    case AgentState.Recovering:frame=a.lastAttackFailed?7:4;break;
                    case AgentState.Missed:frame=7;break;
                    case AgentState.Celebrating:frame=a.lastAttackFailed?7:5+(int)(sim.Tick/4%2);break;
                    case AgentState.Blocking:case AgentState.Preparing:frame=5+(int)(sim.Tick/4%2);break;
                    case AgentState.AwaitPass:frame=a.reservedBallSlot>=0?5+(int)(sim.Tick/4%2):4;break;
                    case AgentState.Waiting:case AgentState.QbCooldown:frame=4;break;
                    default:frame=(int)((sim.Tick/3+a.id)%4);break;
                }
                Draw(mesh,owner.Position(a.previousX+(a.x-a.previousX)*owner.Interpolation,a.lane,DisplayOffset(a.id)),frame,a.x<a.previousX,Size);
            }
        }
        float Size=>Mathf.Clamp(owner.PlayArea.height*.15f,36,64);
        internal static float DisplayOffset(int id)=>((id-1)%11-5)*1.1f;
        static void Draw(UnityEngine.UI.VertexHelper mesh,Vector2 p,int frame,bool flip,float size)
            =>FieldGraphic.Quad(mesh,new Rect(p.x-size/2,p.y-size*.46f,size,size),new Rect(frame/8f,0,1/8f,1),Color.white,flip);
    }
    public sealed class FieldBallLayer : UnityEngine.UI.MaskableGraphic
    {
        public FieldGraphic Owner;Texture2D sheet;
        public override Texture mainTexture=>sheet==null?Texture2D.whiteTexture:sheet;
        protected override void Awake(){base.Awake();sheet=Resources.Load<Texture2D>("Art/Ball");}
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();var sim=Owner?.Simulation;if(sim==null)return;
            for(int i=0;i<sim.AgentCount;i++)
            {
                var a=sim.Agents[i];if(a.state!=AgentState.Carrying&&a.state!=AgentState.Preparing)continue;
                var p=Owner.Position(a.previousX+(a.x-a.previousX)*Owner.Interpolation,a.lane,FieldActorLayer.DisplayOffset(a.id));
                float size=Mathf.Clamp(Owner.PlayArea.height*.075f,18,32);
                FieldGraphic.Quad(mesh,new Rect(p.x+1,p.y-size*.3f,size,size),new Rect(0,0,.25f,1),Color.white);
            }
            foreach(var b in sim.Balls)
            {
                if(!b.active||b.state!=BallState.Flying)continue;
                var p=Owner.Position(b.previousX+(b.x-b.previousX)*Owner.Interpolation,b.lane);
                p.y+=22*Mathf.Sin((float)(b.flightElapsed/b.flightSeconds)*Mathf.PI);
                FieldGraphic.Quad(mesh,new Rect(p.x-20,p.y-20,40,40),new Rect((sim.Tick/2%4)/4f,0,.25f,1),Color.white);
            }
        }
    }
    public sealed class FieldDefenseMarks : UnityEngine.UI.MaskableGraphic
    {
        public FieldGraphic Owner;
        static readonly Color Gold=new Color(1,.81f,.35f),Ice=new Color(.6f,.97f,1);
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();var sim=Owner?.Simulation;if(sim==null)return;
            for(int i=0;i<sim.DefenseCount;i++)
            {
                var d=sim.Defenders[i];var p=Owner.Position(d.previousX+(d.x-d.previousX)*Owner.Interpolation,d.lane);
                if(d.type==0)Box(mesh,p.x-4,p.y+26,8,5,Gold);
                else if(d.type==1){Box(mesh,p.x-7,p.y+23,4,10,Color.white);Box(mesh,p.x+3,p.y+23,4,10,Color.white);}
                else Box(mesh,p.x-14,p.y+12,10,4,Ice);
                if(d.blockRemaining>0){Box(mesh,p.x-20,p.y+38,40,4,new Color(.08f,.12f,.2f));Box(mesh,p.x-20,p.y+38,40*Mathf.Clamp01((float)(d.blockRemaining/sim.Config.rules.blockMax)),4,Gold);}
            }
        }
        static void Box(UnityEngine.UI.VertexHelper mesh,float x,float y,float w,float h,Color tint)
            =>FieldGraphic.Quad(mesh,new Rect(x,y,w,h),new Rect(0,0,1,1),tint);
    }
}
