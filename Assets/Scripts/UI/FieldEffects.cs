using LazyKickers.Simulation;
using UnityEngine;
using TMPro;

namespace LazyKickers.UI
{
    public sealed class FieldEffects : UnityEngine.UI.MaskableGraphic
    {
        struct Particle {public float life,total,row;public int type,lane;public double x;public Vector2 offset,velocity;}
        sealed class Number {public TextMeshProUGUI text;public float life;public Vector2 position;}
        readonly Particle[] particles=new Particle[64];
        readonly Number[] numbers=new Number[12];
        // TD totals are batched per lane and display row so the number appears beside the runner who scored.
        const int Rows=11;
        readonly long[] pending=new long[3*Rows];
        FieldGraphic owner;
        Texture2D sheet;
        float flush,shakeUntil;
        // The title demo shows scores ("TD ＋1") where the match shows the coins earned.
        internal bool CountScores;
        public int ActiveParticleCount {get{int count=0;foreach(var p in particles)if(p.life>0)count++;return count;}}
        public override Texture mainTexture=>sheet==null?Texture2D.whiteTexture:sheet;
        public void Initialize(FieldGraphic field,UiFactory ui)
        {
            owner=field;sheet=Resources.Load<Texture2D>("Art/Effects");raycastTarget=false;
            for(int i=0;i<numbers.Length;i++)
            {
                var text=ui.Label(transform,"",34,new Vector2(.5f,.5f),new Vector2(.5f,.5f));ui.Important(text);
                text.rectTransform.sizeDelta=new Vector2(240,65);text.color=new Color(1,.89f,.48f);text.gameObject.SetActive(false);
                numbers[i]=new Number{text=text};
            }
            SetMaterialDirty();
        }
        public void Emit(SimulationFeedback message)
        {
            int type=message.kind==FeedbackKind.Touchdown?0:message.kind==FeedbackKind.Block?1:message.kind==FeedbackKind.Fail?2:message.kind==FeedbackKind.Catch?3:message.kind==FeedbackKind.Cheer?4:-1;
            if(type<0)return;var settings=owner.Simulation.State.settings;
            int rowIndex=message.agentId>0?(message.agentId-1)%Rows:Rows/2;
            float row=message.agentId>0?FieldActorLayer.DisplayOffset(message.agentId):0;
            int count=settings.reducedEffects?1:type==0?12:4,cap=settings.reducedEffects?16:64;
            for(int n=0;n<count;n++)for(int i=0;i<cap;i++)if(particles[i].life<=0)
            {
                if(type==0 && !settings.reducedEffects)
                {
                    // The end zone is on the right. Scatter coins back towards midfield.
                    float duration=.66f+.055f*(n%5);
                    particles[i]=new Particle{life=duration,total=duration,type=0,lane=message.lane,x=message.x,row=row,
                        velocity=new Vector2(-28-((n*73)%218),100+((n*53)%144))};
                    break;
                }
                float angle=(n*90+45)*Mathf.Deg2Rad;
                particles[i]=new Particle{life=.45f,total=.45f,type=type,lane=message.lane,x=message.x,row=row,
                    offset=new Vector2(Mathf.Cos(angle)*8,Mathf.Sin(angle)*8),velocity=type==0?new Vector2(Mathf.Cos(angle)*20,42+n*8):new Vector2(Mathf.Cos(angle)*28,Mathf.Sin(angle)*28)};break;
            }
            if(message.kind==FeedbackKind.Touchdown)
            {pending[message.lane*Rows+rowIndex]+=CountScores?1:message.coins;if(settings.shake&&!settings.reducedEffects)shakeUntil=Time.unscaledTime+.12f;}
        }
        void Update()
        {
            if(owner==null||owner.Simulation==null)return;float dt=Time.unscaledDeltaTime;var settings=owner.Simulation.State.settings;
            bool anyParticle=false;
            for(int i=0;i<particles.Length;i++)
            {
                if(settings.reducedEffects&&i>=16){if(particles[i].life>0){particles[i].life=0;anyParticle=true;}continue;}
                if(particles[i].life<=0)continue;
                ref Particle p=ref particles[i];
                p.life-=dt;
                if(p.type==0 && p.total>.5f)
                {
                    if(settings.reducedEffects) p.life=0;
                    p.velocity.y-=650*dt;
                    p.offset+=p.velocity*dt;
                    if(p.offset.y<0 && p.velocity.y<0)
                    {
                        p.offset.y=0;
                        p.velocity.y*=-.42f;
                        p.velocity.x*=.72f;
                    }
                }
                else p.offset+=p.velocity*dt;
                anyParticle=true;
            }
            Vector2 shake=settings.shake&&!settings.reducedEffects&&Time.unscaledTime<shakeUntil?
                new Vector2(Mathf.Sin(Time.unscaledTime*91)*2,Mathf.Cos(Time.unscaledTime*73)*2):Vector2.zero;
            if(owner.rectTransform.anchoredPosition!=shake)owner.rectTransform.anchoredPosition=shake;
            int limit=settings.reducedEffects?6:12;
            for(int i=0;i<numbers.Length;i++)
            {
                var number=numbers[i];if(!settings.numbers||i>=limit)number.life=0;
                else if(number.life>0){number.life-=dt;number.position.y+=24*dt;number.text.rectTransform.anchoredPosition=number.position;number.text.alpha=Mathf.Clamp01(number.life/.7f);}
                if(number.life<=0 && number.text.gameObject.activeSelf)number.text.gameObject.SetActive(false);
            }
            flush+=dt;
            if(flush>=.2f)
            {
                flush%=.2f;
                for(int slot=0;slot<pending.Length;slot++)
                {
                    int lane=slot/Rows;float row=FieldActorLayer.DisplayOffset(slot%Rows+1);
                    if(settings.numbers&&pending[slot]>0)for(int i=0;i<limit;i++)if(numbers[i].life<=0)
                    {
                        var number=numbers[i];number.life=.7f;number.position=owner.Position(100,lane,row);
                        number.position.x-=125;number.text.text="TD ＋"+(pending[slot]<1_000_000?pending[slot].ToString("N0",System.Globalization.CultureInfo.InvariantCulture):MoneyText.Compact(pending[slot]));number.text.alpha=1;
                        number.text.rectTransform.anchoredPosition=number.position;number.text.gameObject.SetActive(true);break;
                    }
                    pending[slot]=0;
                }
            }
            if(anyParticle)SetVerticesDirty();
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();if(owner==null)return;
            foreach(var particle in particles)
            {
                if(particle.life<=0)continue;var p=owner.Position(particle.x,particle.lane,particle.row)+particle.offset;
                if(particle.type==0 && particle.total>.5f)
                {
                    float age=particle.total-particle.life;
                    float height=owner.ActorSize*.8f;
                    float width=height*(.46f+.92f*Mathf.Abs(Mathf.Cos(age*12+particle.total*18)));
                    FieldGraphic.Quad(mesh,new Rect(p.x-width/2,p.y-height/2,width,height),
                        new Rect(0,0,.2f,1),new Color(1,1,1,Mathf.Clamp01(particle.life*7)));
                    continue;
                }
                float size=42+(1-particle.life/particle.total)*25;
                FieldGraphic.Quad(mesh,new Rect(p.x-size/2,p.y-size/2,size,size),new Rect(particle.type/5f,0,.2f,1),new Color(1,1,1,Mathf.Clamp01(particle.life/particle.total)));
            }
        }
    }
}
