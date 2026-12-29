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
        // Rows in the 960×540 field art that contain only repeatable turf and end-zone stripes.
        const int TurfHeight = 488, TextureWidth = 960, TextureHeight = 540, StripePeriod = 24;
        static readonly int[] TurfRepeatRows = { 96, 192, 300, 408 };
        // Calm gold / deep green tints for EX leagues (L9-L20) that stay distinct from the blue night-turf theme.
        static readonly Color[] ExLeagueTints =
        {
            new Color(.96f, .92f, .78f, 1f),
            new Color(.82f, .94f, .84f, 1f),
            new Color(.95f, .86f, .70f, 1f),
            new Color(.80f, .90f, .82f, 1f),
            new Color(.98f, .80f, .74f, 1f),
            new Color(.74f, .92f, .94f, 1f),
            new Color(.90f, .82f, .96f, 1f),
            new Color(1f, .90f, .62f, 1f),
            new Color(.70f, .78f, .96f, 1f),
            new Color(.96f, .74f, .84f, 1f),
            new Color(.72f, .84f, .72f, 1f),
            new Color(1f, .84f, .56f, 1f)
        };
        internal bool UsePortraitTurf { get; set; }
        public float Interpolation;
        public FootballSimulation Simulation {get=>simulation;set{simulation=value;if(layers.Count==0)CreateLayers();SetVerticesDirty();}}
        public override Texture mainTexture=>background==null?Texture2D.whiteTexture:background;
        public Rect PlayArea
        {
            get
            {
                Rect r = rectTransform.rect;
                float stands = Mathf.Min(r.height * .145f, r.width * .115f);
                return new Rect(r.xMin, r.yMin, r.width, Mathf.Max(1, r.height - stands));
            }
        }
        public Vector2 Position(double x,int lane,float offset=0)
        {
            Rect r=PlayArea;
            float inset=Mathf.Clamp(r.height*.095f,18,42);
            return new Vector2(r.xMin+inset+(float)x/100*Mathf.Max(1,r.width-2*inset),
                r.yMin+inset+(Simulation.Config.rules.lanes[lane]+offset)/60*Mathf.Max(1,r.height-2*inset));
        }
        internal float ActorSize => Mathf.Clamp(PlayArea.height * .19f, 36, 84);

        internal Vector2 ActorPosition(AgentRuntime actor)
        {
            double x = actor.previousX + (actor.x - actor.previousX) * Interpolation;
            return Position(x, actor.lane, FieldActorLayer.DisplayOffset(actor.id));
        }

        internal float SupplyDropProgress(BallRuntime ball)
        {
            if (!ball.active || ball.ownerIndex < 0 || ball.state == BallState.Flying) return 1;
            int role = Simulation.Agents[ball.ownerIndex].role;
            if (role != 0 && role != 2) return 1;
            // A passer must have the ball in hand before the existing release tick.
            double duration = role == 2 ? Simulation.Config.rules.passPrepareSeconds * .8 : .78;
            double age = (Simulation.Tick - ball.suppliedAtTick + Interpolation) * Simulation.Config.rules.tickSeconds;
            return Mathf.Clamp01((float)(age / duration));
        }

        internal Vector2 SupplyBallPosition(AgentRuntime receiver, float progress)
        {
            Vector2 hand = ActorPosition(receiver) + new Vector2(.20f, -.14f) * ActorSize;
            float top = PlayArea.yMax - ActorSize * .22f;
            // On a short QB preparation the local drop still reads before the forward pass.
            float height = Mathf.Max(0, top - hand.y);
            if (receiver.role == 2) height = Mathf.Min(height, ActorSize * 2.8f);
            float fall = progress * (.35f + .65f * progress);
            return hand + new Vector2(ActorSize * .35f * (1 - progress), height * (1 - fall));
        }

        internal float PassProgress(BallRuntime ball)
        {
            double x = ball.previousX + (ball.x - ball.previousX) * Interpolation;
            return Mathf.InverseLerp(Simulation.Config.rules.startX, (float)ball.destinationX, (float)x);
        }

        internal Vector2 PassBallPosition(BallRuntime ball, float progress)
        {
            var quarterback = Simulation.Agents[ball.sourceQBIndex];
            var receiver = Simulation.Agents[ball.targetWRIndex];
            Vector2 release = Position(Simulation.Config.rules.startX, quarterback.lane, FieldActorLayer.DisplayOffset(quarterback.id))
                + new Vector2(.29f, -.04f) * ActorSize;
            Vector2 catchPoint = ActorPosition(receiver) + new Vector2(.20f, -.14f) * ActorSize;
            var point = Vector2.Lerp(release, catchPoint, progress);
            float headroom = PlayArea.yMax - Mathf.Max(release.y, catchPoint.y) - ActorSize * .24f;
            float arc = Mathf.Clamp(Mathf.Abs(catchPoint.x - release.x) * .52f, ActorSize, ActorSize * 2.7f);
            point.y += Mathf.Clamp(arc, 0, Mathf.Max(0, headroom)) * (4 * progress * (1 - progress));
            return point;
        }
        void CreateLayers()
        {
            Layer<FieldLandingMarks>("BallLandingMarks").Owner=this;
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
        Color ActiveTurfColor()
        {
            if (shownLeague <= 8) return color;
            Color tint = ExLeagueTints[(shownLeague - 9) % ExLeagueTints.Length];
            return new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a);
        }
        public void SetDynamicLayersDirty()
        {
            if(Simulation!=null&&shownLeague!=Simulation.State.currentLeague)
            {
                var previous=background;
                shownLeague=Simulation.State.currentLeague;
                int artIndex=shownLeague>8 ? ((shownLeague-1)%4)+5 : shownLeague;
                background=Resources.Load<Texture2D>("Art/Field"+artIndex);
                if(previous!=null&&previous!=background)Resources.UnloadAsset(previous);
                base.SetVerticesDirty();
                SetMaterialDirty();
            }
            if(layers==null)return;
            foreach(var layer in layers)if(layer!=null)layer.SetVerticesDirty();
        }
        public override void SetVerticesDirty()
        {
            base.SetVerticesDirty();
            SetDynamicLayersDirty();
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();if(Simulation==null)return;Rect r=PlayArea;
            int repeats = 0;
            if (UsePortraitTurf && r.width > 0)
            {
                float sourceHeight = r.height * TextureWidth / r.width;
                repeats = Mathf.Clamp(Mathf.RoundToInt((sourceHeight - TurfHeight) / (StripePeriod * TurfRepeatRows.Length)), 0, 12);
            }
            Color turfColor = ActiveTurfColor();
            if (repeats == 0) Quad(mesh,r,new Rect(0,0,1,488f/540),turfColor);
            else DrawPortraitTurf(mesh,r,repeats,turfColor);
            var stands = new Rect(r.xMin, r.yMax, r.width, Mathf.Max(0, rectTransform.rect.yMax - r.yMax));
            Color standsColor = shownLeague > 8 ? ExLeagueTints[(shownLeague - 9) % ExLeagueTints.Length] : Color.white;
            // Crop the crowd horizontally to keep spectators proportional on tall displays.
            float span = Mathf.Clamp01(stands.width * 52f / (Mathf.Max(1,stands.height) * TextureWidth));
            Quad(mesh,stands,new Rect((1-span)*.5f,488f/540,span,52f/540),standsColor);
        }
        // Extend the four plain grass bands while keeping yard numbers, goalposts and midfield art proportional.
        static void DrawPortraitTurf(UnityEngine.UI.VertexHelper mesh, Rect field, int repeats, Color turfColor)
        {
            float scaleY = field.height / (TurfHeight + StripePeriod * repeats * TurfRepeatRows.Length);
            int drawn = 0;
            void DrawStrip(int first, int last)
            {
                int height = last - first;
                var destination = new Rect(field.x, field.y + drawn * scaleY, field.width, height * scaleY);
                Quad(mesh, destination, new Rect(0, (float)first / TextureHeight, 1, (float)height / TextureHeight), turfColor);
                drawn += height;
            }
            int previous = 0;
            foreach (int row in TurfRepeatRows)
            {
                DrawStrip(previous, row);
                for (int i = 0; i < repeats; i++) DrawStrip(row - StripePeriod, row);
                previous = row;
            }
            DrawStrip(previous, TurfHeight);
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
                    Draw(mesh,p,frame,d.x<=d.previousX,owner.ActorSize);
                }
                return;
            }
            for(int i=0;i<sim.AgentCount;i++)
            {
                var a=sim.Agents[i];if(a.role!=role)continue;
                bool carrier=a.state==AgentState.Carrying||a.state==AgentState.Preparing;
                float drop = carrier ? owner.SupplyDropProgress(sim.Balls[a.ballSlot]) : 1;
                bool showHeldBall = carrier && drop >= 1;
                if (showHeldBall != holding) continue;
                int frame;
                switch(a.state)
                {
                    case AgentState.Recovering:frame=a.lastAttackFailed?7:4;break;
                    case AgentState.Missed:frame=7;break;
                    case AgentState.Celebrating:frame=a.lastAttackFailed?7:5+(int)(sim.Tick/4%2);break;
                    case AgentState.Blocking:case AgentState.Preparing:frame=5+(int)(sim.Tick/4%2);break;
                    case AgentState.AwaitPass:frame=a.reservedBallSlot>=0?5+(int)(sim.Tick/4%2):4;break;
                    case AgentState.Waiting:case AgentState.QbCooldown:frame=4;break;
                    case AgentState.Seeking when a.supportingBlock:frame=5+(int)((sim.Tick/4+a.id)%2);break;
                    default:frame=(int)((sim.Tick/3+a.id)%4);break;
                }
                if (drop >= .65f && drop < 1) frame = 5;
                Draw(mesh,owner.ActorPosition(a),frame,a.x<a.previousX,owner.ActorSize);
            }
        }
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
            foreach(var b in sim.Balls)
            {
                if(!b.active)continue;
                Vector2 point;
                float size;
                if (b.state == BallState.Flying)
                {
                    float progress = Owner.PassProgress(b);
                    point = Owner.PassBallPosition(b, progress);
                    size = Owner.ActorSize * (.64f + .30f * (4 * progress * (1 - progress)));
                }
                else
                {
                    float progress = Owner.SupplyDropProgress(b);
                    if (progress >= 1) continue; // The tucked ball is part of the holding sprite.
                    point = Owner.SupplyBallPosition(sim.Agents[b.ownerIndex], progress);
                    size = Owner.ActorSize * Mathf.Lerp(1.22f, .64f, progress);
                }
                int spin = sim.State.settings.reducedEffects ? 0 : (int)(sim.Tick / 2 % 4);
                FieldGraphic.Quad(mesh,new Rect(point.x-size/2,point.y-size/2,size,size),new Rect(spin/4f,0,.25f,1),Color.white);
            }
        }
    }
    public sealed class FieldLandingMarks : UnityEngine.UI.MaskableGraphic
    {
        public FieldGraphic Owner;
        static readonly Color LandingColor = new Color(1, .85f, .47f);
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            var sim = Owner?.Simulation;
            if (sim == null) return;
            foreach (var ball in sim.Balls)
            {
                if (!ball.active) continue;
                bool pass = ball.state == BallState.Flying;
                float progress = pass ? Owner.PassProgress(ball) : Owner.SupplyDropProgress(ball);
                if (progress >= 1) continue;
                var receiver = sim.Agents[pass ? ball.targetWRIndex : ball.ownerIndex];
                float size = Owner.ActorSize;
                var feet = Owner.ActorPosition(receiver) + Vector2.down * size * .41f;
                float radius = size * Mathf.Lerp(.54f, .38f, progress);
                // Open brackets flank the feet without covering the player or resembling a coin.
                foreach (int side in Sides)
                {
                    float x = feet.x + side * radius;
                    FieldGraphic.Quad(mesh,new Rect(x - 4,feet.y,8,3),Rect.zero,LandingColor);
                    FieldGraphic.Quad(mesh,new Rect(x + (side < 0 ? -4 : 1),feet.y+3,3,3),Rect.zero,LandingColor);
                }
            }
        }
        static readonly int[] Sides = { -1, 1 };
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
                if(d.blockRemaining>0)
                {
                    Box(mesh,p.x-20,p.y+38,40,4,new Color(.08f,.12f,.2f));
                    Box(mesh,p.x-20,p.y+38,40*Mathf.Clamp01((float)(d.blockRemaining/d.blockDuration)),4,Gold);
                    if(d.blockSupporters>0)
                    {
                        // A plus beside the block timer marks a reinforced block.
                        Box(mesh,p.x+23,p.y+37,8,3,Gold);
                        Box(mesh,p.x+25.5f,p.y+34.5f,3,8,Gold);
                    }
                }
            }
        }
        static void Box(UnityEngine.UI.VertexHelper mesh,float x,float y,float w,float h,Color tint)
            =>FieldGraphic.Quad(mesh,new Rect(x,y,w,h),new Rect(0,0,1,1),tint);
    }
}
