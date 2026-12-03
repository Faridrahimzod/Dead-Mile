using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadMile
{
    [Serializable] public sealed class EnemyState
    {
        public int id, kind, hits, pathIndex;
        public Vector3 position; public float yaw, slowUntil, attackAt;
    }
    public sealed class EnemyDirector
    {
        public readonly List<EnemyState> Enemies=new List<EnemyState>();
        public readonly TruckPath Path=new TruckPath();
        public string Phase { get; private set; }="CALM";
        public float RecoveryUntil,ThreatUntil;
        public float NextSpawnAt=>nextSpawn;
        readonly GameBalance config;readonly System.Random random;int nextId;float nextSpawn=20;
        public EnemyDirector(GameBalance balance,int seed){config=balance;random=new System.Random(seed^8417);}
        public bool Hit(int id)
        {
            var e=Enemies.Find(x=>x.id==id);if(e==null)return false;
            e.hits--;e.slowUntil=Time.time+.35f;
            if(e.hits<=0){Enemies.Remove(e);return true;}return false;
        }
        public void Tick(float dt,MissionState state,TruckController truck,Func<Vector3,bool> allowed,float progress = 0)
        {
            if(!state.Active)return;
            Path.Record(truck.transform.position);
            foreach(var e in Enemies)
            {
                Vector3 target=Path.Get(e.pathIndex);
                if(Vector3.Distance(e.position,target)<2.5f&&e.pathIndex<Path.LastIndex)target=Path.Get(++e.pathIndex);
                Vector3 delta=target-e.position;delta.y=0;
                float speed=config.zombieSpeed[e.kind]*(Time.time<e.slowUntil?.35f:1);
                if(delta.sqrMagnitude>.05f){e.position=Vector3.MoveTowards(e.position,target,speed*dt);e.yaw=Quaternion.LookRotation(delta).eulerAngles.y;}
                if(Vector3.Distance(e.position,truck.transform.position)<4.5f&&Time.time>=e.attackAt)
                {state.Damage(config.zombieDamage[e.kind]);e.attackAt=Time.time+1.2f;}
            }
            int oldest=Path.LastIndex;
            foreach(var e in Enemies)oldest=Math.Min(oldest,e.pathIndex);
            Path.Trim(oldest);
            float cycle=state.elapsed%130;
            Phase=state.elapsed<RecoveryUntil?"RECOVERY":cycle<45?"CALM":cycle<100?"PURSUIT":"HORDE";
            if(state.elapsed<nextSpawn||state.elapsed<RecoveryUntil||Enemies.Count>=config.maxEnemies||Path.points.Count<105)return;
            float interval=Phase=="CALM"?18:Phase=="PURSUIT"?7:2.5f;
            if(state.health<config.maxHealth*.25f||state.rounds+state.reserve<40)interval*=1.8f;
            interval*=Mathf.Lerp(1.25f,.8f,Mathf.Clamp01(progress));
            if(state.elapsed<ThreatUntil)interval*=.65f;
            if(state.phase==MissionPhase.Returning)interval/=config.returnIntensity;
            nextSpawn=state.elapsed+interval;
            for(int attempt=0;attempt<8;attempt++)
            {
                int index=Math.Max(Path.FirstIndex,Path.LastIndex-random.Next(100,140));
                Vector3 p=Path.Get(index)+truck.transform.right*(random.Next(2)==0?-12:12);
                if(Vector3.Dot(p-truck.transform.position,truck.transform.forward)>-8||!allowed(p))continue;
                int roll=random.Next(100),kind=roll<60?0:roll<90?1:2;
                Enemies.Add(new EnemyState{id=++nextId,kind=kind,hits=config.zombieHits[kind],position=p,pathIndex=index});
                Debug.Log($"Director phase={Phase} spawned={kind} active={Enemies.Count}");return;
            }
            Debug.Log($"Director phase={Phase} deferred=visibility_or_protected_zone active={Enemies.Count}");
        }
    }
}
