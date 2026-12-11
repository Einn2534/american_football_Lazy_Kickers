using LazyKickers.Simulation;
using UnityEngine;
using TMPro;

namespace LazyKickers.UI
{
    public sealed class FieldEffects : UnityEngine.UI.MaskableGraphic
    {
        struct Particle {public float life,total;public int type,lane;public double x;public Vector2 offset,velocity;}
        sealed class Number {public TextMeshProUGUI text;public float life;public Vector2 position;}
        readonly Particle[] particles=new Particle[64];
        readonly Number[] numbers=new Number[12];
        readonly long[] pending=new long[3];
        FieldGraphic owner;
        Texture2D sheet;
        float flush,shakeUntil;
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
            int count=settings.reducedEffects?1:4,cap=settings.reducedEffects?16:64;
            for(int n=0;n<count;n++)for(int i=0;i<cap;i++)if(particles[i].life<=0)
            {
                float angle=(n*90+45)*Mathf.Deg2Rad;
                particles[i]=new Particle{life=.45f,total=.45f,type=type,lane=message.lane,x=message.x,
                    offset=new Vector2(Mathf.Cos(angle)*8,Mathf.Sin(angle)*8),velocity=type==0?new Vector2(Mathf.Cos(angle)*20,42+n*8):new Vector2(Mathf.Cos(angle)*28,Mathf.Sin(angle)*28)};break;
            }
            if(message.kind==FeedbackKind.Touchdown)
            {pending[message.lane]+=message.coins;if(settings.shake&&!settings.reducedEffects)shakeUntil=Time.unscaledTime+.12f;}
        }
        void Update()
        {
            if(owner==null||owner.Simulation==null)return;float dt=Time.unscaledDeltaTime;var settings=owner.Simulation.State.settings;
            bool anyParticle=false;
            for(int i=0;i<particles.Length;i++)
            {
                if(settings.reducedEffects&&i>=16){if(particles[i].life>0){particles[i].life=0;anyParticle=true;}continue;}
                if(particles[i].life<=0)continue;particles[i].life-=dt;particles[i].offset+=particles[i].velocity*dt;anyParticle=true;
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
                for(int lane=0;lane<3;lane++)
                {
                    if(settings.numbers&&pending[lane]>0)for(int i=0;i<limit;i++)if(numbers[i].life<=0)
                    {
                        var number=numbers[i];number.life=.7f;number.position=owner.Position(100,lane);
                        number.position.x-=125;number.text.SetText("TD ＋{0:N0}",pending[lane]);number.text.alpha=1;
                        number.text.rectTransform.anchoredPosition=number.position;number.text.gameObject.SetActive(true);break;
                    }
                    pending[lane]=0;
                }
            }
            if(anyParticle)SetVerticesDirty();
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();if(owner==null)return;
            foreach(var particle in particles)
            {
                if(particle.life<=0)continue;var p=owner.Position(particle.x,particle.lane)+particle.offset;
                float size=42+(1-particle.life/particle.total)*25;
                FieldGraphic.Quad(mesh,new Rect(p.x-size/2,p.y-size/2,size,size),new Rect(particle.type/5f,0,.2f,1),new Color(1,1,1,Mathf.Clamp01(particle.life/particle.total)));
            }
        }
    }
}
