using UnityEngine;

namespace DeadMile
{
    public sealed class VehicleEffects : MonoBehaviour
    {
        GameSession game;AudioSource engine;AudioClip hum;int shots,grenades;bool exploded;float nextSmoke;
        void Awake()
        {
            game=GetComponent<GameSession>();engine=gameObject.AddComponent<AudioSource>();engine.loop=true;
            var data=new float[22050];for(int i=0;i<data.Length;i++)data[i]=.2f*Mathf.Sin(i/22050f*65*Mathf.PI*2)+.08f*Mathf.Sin(i/22050f*130*Mathf.PI*2);
            hum=AudioClip.Create("Diesel engine",22050,1,22050,false);hum.SetData(data,0);engine.clip=hum;engine.Play();
        }
        void Update()
        {
            if(game.Truck==null)return;
            float speed=game.Authority?game.Truck.Speed:game.Truck.RemoteSpeed;
            engine.volume=game.Running?game.Volume*.35f:0;engine.pitch=.7f+speed/20;
            if(!game.Started)exploded=false;
            if(game.State.shotSequence!=shots)
            {
                shots=game.State.shotSequence;
                Puff(game.Truck.Muzzle.position,Vector3.zero,.2f,.06f,game.World.Paint);
                var tracer=new GameObject("Tracer").AddComponent<LineRenderer>();
                tracer.sharedMaterial=game.World.Paint;tracer.startWidth=.03f;tracer.endWidth=.01f;tracer.positionCount=2;
                Vector3 end=game.Truck.Muzzle.position+game.Truck.Muzzle.forward*100;
                if(Physics.Raycast(game.Truck.Muzzle.position,game.Truck.Muzzle.forward,out var hit,100))end=hit.point;
                tracer.SetPosition(0,game.Truck.Muzzle.position);tracer.SetPosition(1,end);Destroy(tracer.gameObject,.05f);
            }
            if(game.State.grenadeSequence!=grenades){grenades=game.State.grenadeSequence;Explosion(game.Truck.transform.position-game.Truck.transform.forward*12);}
            if(game.State.phase==MissionPhase.Lost&&!exploded){exploded=true;Explosion(game.Truck.transform.position+Vector3.up);}
            if(game.Running&&game.State.health<game.balance.maxHealth*.5f&&Time.time>nextSmoke)
            {
                nextSmoke=Time.time+.18f;
                Puff(game.Truck.transform.TransformPoint(new Vector3(0,2,2.7f)),Vector3.up*2,.3f,1.5f,game.World.Dark);
            }
        }
        void Explosion(Vector3 point)
        {
            for(int i=0;i<18;i++)Puff(point+Random.insideUnitSphere*1.5f,Random.onUnitSphere*5+Vector3.up*3,.5f,1.3f,i%3==0?game.World.Paint:game.World.Rust);
        }
        static void Puff(Vector3 p,Vector3 velocity,float size,float duration,Material material)
        {
            var o=WorldView.Shape("Particle",PrimitiveType.Sphere,null,p,Vector3.one*size,material);
            var particle=o.AddComponent<FadingDebris>();particle.velocity=velocity;particle.duration=duration;
        }
        void OnDestroy(){if(hum!=null)Destroy(hum);}
    }
    public sealed class FadingDebris : MonoBehaviour
    {
        public Vector3 velocity;public float duration=1;float age;
        void Update(){age+=Time.deltaTime;transform.position+=velocity*Time.deltaTime;transform.localScale*=1+Time.deltaTime*.5f;if(age>duration)Destroy(gameObject);}
    }
}
