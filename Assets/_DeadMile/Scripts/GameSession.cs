using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace DeadMile
{
    public sealed class GameSession : MonoBehaviour
    {
        public GameBalance balance;
        public SessionNetwork Network {get;private set;}
        public MissionState State {get;private set;}
        public WorldView World {get;private set;}
        public TruckController Truck {get;private set;}
        public Camera View {get;private set;}
        public EnemyDirector Director {get;private set;}
        public SupplyStatus[] Supplies {get;private set;}
        public PlayerEntry[] Players=Array.Empty<PlayerEntry>();
        public Role LocalRole=Role.None;
        public string Radio="",DirectorPhase="CALM";
        public int Seed,RadioSequence,RadioKind,RadioNode;
        public bool Interference,InRoom,MenuOpen;
        public float Loading,MouseSensitivity=2,Volume=.65f;
        public bool Automated;
        public bool Running => State!=null&&State.Active;
        public bool Authority=>Network.Host;
        public bool Started=>State!=null&&State.phase!=MissionPhase.Lobby;
        readonly Dictionary<ulong,PlayerCommand> inputs=new Dictionary<ulong,PlayerCommand>();
        readonly Dictionary<ulong,float> inputTimes=new Dictionary<ulong,float>();
        readonly Dictionary<int,ZombieView> zombies=new Dictionary<int,ZombieView>();
        int collisionSequence;
        public int CollisionSequence => collisionSequence;
        float nextInput,nextSnapshot,nextShot,nextRadio,loadingTime,lookYaw,lookPitch,hitFlash;
        int loadingNode=-1,lastShot,lastGrenade,lastRadio,lastSpecial;
        AudioSource audioSource;AudioClip gunSound,alarmSound,explosionSound,radioNoise;
        System.Random random;GameSnapshot latest;float lastSnapshotTime;
        void Awake()
        {
            if(balance==null)balance=ScriptableObject.CreateInstance<GameBalance>();
            State=new MissionState(balance);Network=gameObject.AddComponent<SessionNetwork>();Network.Initialize();
            Network.CommandReceived=Command;Network.SnapshotReceived=Receive;
            Network.MissionStarted=()=>Started;
            Network.ConnectionLost=()=>{if(State!=null)State.phase=MissionPhase.Disconnected;Unlock();};
            var cameraObject=new GameObject("Player camera");View=cameraObject.AddComponent<Camera>();cameraObject.AddComponent<AudioListener>();
            View.nearClipPlane=.05f;View.farClipPlane=180;View.fieldOfView=72;
            View.clearFlags=CameraClearFlags.SolidColor;View.backgroundColor=new Color(.34f,.4f,.39f);
            audioSource=gameObject.AddComponent<AudioSource>();
            gunSound=Tone("Shot",90,.09f,true);alarmSound=Tone("Danger",230,1.2f,false);
            explosionSound=Tone("Explosion",45,.8f,true);radioNoise=Tone("Radio interference",500,.5f,true);
            BuildWorld(48371,false);
            gameObject.AddComponent<GameHud>();
            gameObject.AddComponent<VehicleEffects>();
            gameObject.AddComponent<AutomationProbe>();
        }
        public void BuildWorld(int seed,bool authority)
        {
            if(World!=null){World.gameObject.SetActive(false);Destroy(World.gameObject);}
            if(Truck!=null){Truck.gameObject.SetActive(false);Destroy(Truck.gameObject);}
            foreach(var view in zombies.Values)if(view!=null)Destroy(view.gameObject);zombies.Clear();
            Seed=seed;World=new GameObject("Procedural world").AddComponent<WorldView>();World.BaseMaterial=balance.worldMaterial;World.Build(seed);
            Truck=new GameObject("Shared truck").AddComponent<TruckController>();Truck.transform.position=new Vector3(0,.2f,0);
            var route=World.Graph.Path(0,World.Graph.Goal);
            Truck.transform.rotation=Quaternion.LookRotation(World.Graph.nodes[route[1]]-World.Graph.nodes[0]);
            Truck.Build(World,balance,authority);Truck.RemoteRotation=Truck.transform.rotation;
            collisionSequence = 0; hitFlash = 0;
            Truck.CollisionDamage=damage=>
            {
                if (!State.Active) return;
                State.Damage(damage); collisionSequence++; hitFlash=.2f;
            };
            Director=new EnemyDirector(balance,seed);Supplies=new SupplyStatus[World.Graph.supplies.Count];
            random=new System.Random(seed^12345);nextRadio=balance.radioInterval;
            nextShot=0;loadingTime=0;Loading=0;loadingNode=-1;
        }
        public void Practice()
        {
            Network.StartPractice();InRoom=true;LocalRole=Role.Driver;StartMission();
        }
        public void StartMission()
        {
            if(!Authority||State.phase!=MissionPhase.Lobby||(!Network.Offline&&!Network.Roster.Ready))return;
            State=new MissionState(balance){phase=MissionPhase.Outbound};
            BuildWorld(Environment.TickCount,true);inputs.Clear();inputTimes.Clear();Radio="";RadioSequence=0;
            Lock();Debug.Log("MISSION_STARTED seed="+Seed);
        }
        public void ChooseRole(Role role)=>Network.Send(new PlayerCommand{action=1,role=(int)role});
        public void RequestStart()=>Network.Send(new PlayerCommand{action=2});
        void Command(ulong sender,PlayerCommand command)
        {
            if(!Authority||!command.Valid)return;
            if(command.action==1)
            {
                if(State.phase==MissionPhase.Lobby||Network.Offline)
                    {
                    bool accepted=Network.Roster.Choose(sender,(Role)command.role);
                    Debug.Log($"ROLE_CHOICE client={sender} role={command.role} accepted={accepted}");
                }
                return;
            }
            if(command.action==2){if(sender==Network.Manager.LocalClientId||Network.Offline)StartMission();return;}
            if(!Running||Network.Roster.Get(sender)==Role.None)return;
            inputs[sender]=command;inputTimes[sender]=Time.unscaledTime;
            if(Network.Roster.Get(sender)==Role.Gunner && command.grenade && State.UseGrenade(balance))
            {
                State.kills+=Director.Enemies.Count;Director.Enemies.Clear();Director.RecoveryUntil=State.elapsed+balance.grenadeRecovery;
            }
        }
        PlayerCommand RoleInput(Role role)
        {
            foreach(var entry in Network.Roster.Entries)
                if(entry.Value==role && inputs.TryGetValue(entry.Key,out var input) && inputTimes.TryGetValue(entry.Key,out float time) && Time.unscaledTime-time<.5f)return input;
            return new PlayerCommand();
        }
        void Update()
        {
            if(Network.Connected)InRoom=true;
            if(Authority)
            {
                var players=new List<PlayerEntry>();foreach(var e in Network.Roster.Entries)players.Add(new PlayerEntry{id=e.Key,role=e.Value});Players=players.ToArray();
                LocalRole=Network.Roster.Get(Network.Offline?0:Network.Manager.LocalClientId);
            }
            if(Input.GetKeyDown(KeyCode.Escape)){MenuOpen=!MenuOpen;if(MenuOpen)Unlock();else if(Running)Lock();}
            if(Network.Offline&&Running)
            {
                if(Input.GetKeyDown(KeyCode.Alpha1))ChooseRole(Role.Driver);
                if(Input.GetKeyDown(KeyCode.Alpha2))ChooseRole(Role.Navigator);
                if(Input.GetKeyDown(KeyCode.Alpha3))ChooseRole(Role.Gunner);
            }
            if(Running&&!MenuOpen)
            {
                lookYaw=Mathf.Clamp(lookYaw+Input.GetAxisRaw("Mouse X")*MouseSensitivity,-(LocalRole==Role.Gunner?80:110),LocalRole==Role.Gunner?80:110);
                lookPitch=Mathf.Clamp(lookPitch-Input.GetAxisRaw("Mouse Y")*MouseSensitivity,-45,55);
            }
            if(!Automated&&Running&&Time.unscaledTime>=nextInput)
            {
                nextInput=Time.unscaledTime+.033f;
                Network.Send(new PlayerCommand{throttle=MenuOpen?0:Input.GetAxisRaw("Vertical"),steer=MenuOpen?0:Input.GetAxisRaw("Horizontal"),brake=MenuOpen||Input.GetKey(KeyCode.Space),yaw=lookYaw,pitch=lookPitch,fire=!MenuOpen&&Input.GetMouseButton(0)});
            }
            if(Running&&!MenuOpen&&Input.GetKeyDown(KeyCode.G))Network.Send(new PlayerCommand{grenade=true,yaw=lookYaw,pitch=lookPitch});
            if(Authority&&Running)HostTick(Time.deltaTime);
            if(!Authority&&Running&&Time.unscaledTime-lastSnapshotTime>10){State.phase=MissionPhase.Disconnected;Network.Error="Host stopped responding.";}
            if(Authority&&Network.Connected&&Time.unscaledTime>=nextSnapshot){nextSnapshot=Time.unscaledTime+.1f;Network.Broadcast(Snapshot());}
            if(!Running&&Truck!=null){Truck.Throttle=0;Truck.Steering=0;Truck.Brake=true;Unlock();}
            UpdateViews();UpdateAudio();hitFlash=Mathf.Max(0,hitFlash-Time.deltaTime);
        }
        void HostTick(float dt)
        {
            State.Tick(dt,balance);
            var driver=RoleInput(Role.Driver);Truck.Throttle=driver.throttle;Truck.Steering=driver.steer;Truck.Brake=driver.brake;
            var gunner=RoleInput(Role.Gunner);
            Truck.Gun.localRotation=Quaternion.Euler(gunner.pitch,180+Mathf.Clamp(gunner.yaw,-80,80),0);
            if(gunner.fire&&Time.time>=nextShot&&State.Fire(balance))
            {
                nextShot=Time.time+balance.fireInterval;
                if(Physics.Raycast(Truck.Muzzle.position,Truck.Muzzle.forward,out var hit,180))
                {
                    var zombie=hit.collider.GetComponent<ZombieView>();
                    if(zombie!=null&&Director.Hit(zombie.Id))State.kills++;
                }
            }
            float total=Vector3.Distance(World.Graph.nodes[0],World.Graph.nodes[World.Graph.Goal]);
            Vector3 destination=World.Graph.nodes[State.phase==MissionPhase.Outbound?World.Graph.Goal:0];
            float progress=1-Vector3.Distance(Truck.transform.position,destination)/total;
            Director.Tick(dt,State,Truck,CanSpawn,progress);DirectorPhase=Director.Phase;
            TickSupply(dt);TickRadio();
        }
        public bool CanSpawn(Vector3 point)
        {
            if(!Running)return false;
            if(Physics.CheckSphere(point+Vector3.up,.5f))return false;
            for(int i=0;i<Supplies.Length;i++)if(Supplies[i]==SupplyStatus.Available&&Vector3.Distance(point,World.Graph.nodes[World.Graph.supplies[i]])<35)return false;
            if(Vector3.Distance(point,World.Graph.nodes[0])<40||Vector3.Distance(point,World.Graph.nodes[World.Graph.Goal])<35)return false;
            for(int seat=0;seat<3;seat++)
            {
                var input=RoleInput((Role)(seat+1));
                Vector3 eye=Truck.transform.TransformPoint(Truck.SeatPositions[seat]);
                Vector3 forward=Truck.transform.rotation*Quaternion.Euler(input.pitch,(seat==2?180:0)+input.yaw,0)*Vector3.forward;
                Vector3 delta=point+Vector3.up-eye;
                if(delta.magnitude<View.farClipPlane+4 && Vector3.Angle(forward,delta)<70 && !Physics.Linecast(eye,point+Vector3.up,out var hit))return false;
            }
            return true;
        }
        void TickSupply(float dt)
        {
            int node=-1;
            for(int i=0;i<World.Graph.nodes.Count;i++)if(Vector3.Distance(Truck.transform.position,World.Graph.nodes[i])<8){node=i;break;}
            int supply=World.Graph.supplies.IndexOf(node);
            bool target=node==World.Graph.Goal&&State.phase==MissionPhase.Outbound;
            bool home=node==0&&State.phase==MissionPhase.Returning;
            bool available=supply>=0&&Supplies[supply]==SupplyStatus.Available;
            if(Truck.Speed>.6f||(!target&&!home&&!available)){loadingTime=0;Loading=0;loadingNode=-1;return;}
            if(node!=loadingNode){loadingNode=node;loadingTime=0;}
            loadingTime+=dt;Loading=Mathf.Clamp01(loadingTime/balance.supplySeconds);
            if(loadingTime<balance.supplySeconds)return;
            if(target)State.CollectCargo(balance);
            else if(home)State.ReturnHome();
            else State.Resupply(ref Supplies[supply],balance);
            loadingTime=0;Loading=0;loadingNode=-1;
        }
        void TickRadio()
        {
            if(State.elapsed<nextRadio)return;nextRadio=State.elapsed+balance.radioInterval;
            int kind=random.Next(3),index=random.Next(Supplies.Length);
            int node=World.Graph.supplies[index];Interference=RadioRules.HasInterference(random,kind!=2,balance.interferenceChance);
            if(kind==0 && Supplies[index]!=SupplyStatus.Available)kind=2;
            if(kind==1 && Supplies[index]!=SupplyStatus.Available)kind=2;
            string sector=Interference?"[STATIC]":RoadGraph.Sector(node);
            if(kind==1){Supplies[index]=SupplyStatus.Destroyed;Radio="Supply depot "+sector+" destroyed. Do not approach.";}
            else if(kind==0)Radio="Ammunition confirmed at depot "+sector+". Supplies available.";
            else
            {
                // This report changes actual director pressure, rather than inventing a threat.
                Radio="Infected activity increasing near your route. Stay alert.";Interference=false;
                Director.ThreatUntil=State.elapsed+45;
            }
            RadioKind=kind;RadioNode=node;RadioSequence++;
        }
        public GameSnapshot Snapshot()
        {
            return new GameSnapshot{collisionSequence=collisionSequence,seed=Seed,state=State,position=Truck.transform.position,rotation=Truck.transform.rotation,speed=Truck.Speed,steering=Truck.Steering,
                gunYaw=Truck.Gun.localEulerAngles.y,gunPitch=Truck.Gun.localEulerAngles.x,enemies=Director.Enemies.ToArray(),supplies=Supplies,players=Players,
                radio=Radio,radioSequence=RadioSequence,radioKind=RadioKind,radioNode=RadioNode,interference=Interference,director=DirectorPhase,loading=Loading,error=Network.Error};
        }
        void Receive(GameSnapshot snapshot)
        {
            latest=snapshot;lastSnapshotTime=Time.unscaledTime;
            if(snapshot.state==null||snapshot.players==null)return;
            bool start=State.phase==MissionPhase.Lobby&&snapshot.state.Active;
            if(snapshot.seed!=Seed||start)BuildWorld(snapshot.seed,false);
            if (snapshot.collisionSequence != collisionSequence) hitFlash = .2f;
            collisionSequence = snapshot.collisionSequence;
            State=snapshot.state;if(State.phase==MissionPhase.Disconnected)Network.Error=snapshot.error;Players=snapshot.players;Supplies=snapshot.supplies??Supplies;
            foreach(var p in Players)if(p.id==Network.Manager.LocalClientId)LocalRole=p.role;
            Truck.RemotePosition=snapshot.position;Truck.RemoteRotation=snapshot.rotation;Truck.RemoteSpeed=snapshot.speed;Truck.Steering=snapshot.steering;
            Truck.Gun.localRotation=Quaternion.Euler(snapshot.gunPitch,snapshot.gunYaw,0);
            Director.Enemies.Clear();if(snapshot.enemies!=null)Director.Enemies.AddRange(snapshot.enemies);
            Radio=snapshot.radio;RadioSequence=snapshot.radioSequence;RadioKind=snapshot.radioKind;RadioNode=snapshot.radioNode;Interference=snapshot.interference;DirectorPhase=snapshot.director;Loading=snapshot.loading;
            if(start)Lock();
        }
        void UpdateViews()
        {
            if(Truck==null)return;
            if(!InRoom||State.phase==MissionPhase.Lobby)
            {View.transform.position=Truck.transform.position+new Vector3(-10,5,10);View.transform.LookAt(Truck.transform.position+Vector3.up*1.5f);}
            else
            {
                int seat=Mathf.Clamp((int)LocalRole-1,0,2);
                View.transform.position=Truck.transform.TransformPoint(Truck.SeatPositions[seat]);
                View.transform.rotation=Truck.transform.rotation*Quaternion.Euler(lookPitch+(hitFlash>0?Mathf.Sin(Time.time*70)*hitFlash*8:0),(seat==2?180:0)+lookYaw,0);
            }
            var alive=new HashSet<int>();
            foreach(var e in Director.Enemies)
            {
                alive.Add(e.id);
                if(!zombies.TryGetValue(e.id,out var view))
                {
                    if(balance.zombiePrefabs!=null&&balance.zombiePrefabs.Length==3)
                        view=Instantiate(balance.zombiePrefabs[e.kind],e.position,Quaternion.identity).GetComponent<ZombieView>();
                    else {view=new GameObject("Infected "+e.id).AddComponent<ZombieView>();view.transform.position=e.position;view.Build(World,e.id,e.kind);}
                    view.Id=e.id;view.Target=e.position;zombies[e.id]=view;
                    if(e.kind==2&&e.id>lastSpecial){lastSpecial=e.id;audioSource.PlayOneShot(alarmSound,Volume);}
                }
                view.Target=e.position;view.Yaw=e.yaw;
            }
            var remove=new List<int>();foreach(var entry in zombies)if(!alive.Contains(entry.Key)){entry.Value.Die();remove.Add(entry.Key);}
            foreach(int id in remove)zombies.Remove(id);
        }
        void UpdateAudio()
        {
            if(State.shotSequence!=lastShot){lastShot=State.shotSequence;audioSource.PlayOneShot(gunSound,Volume*.6f);}
            if(State.grenadeSequence!=lastGrenade){lastGrenade=State.grenadeSequence;audioSource.PlayOneShot(explosionSound,Volume);}
            if(RadioSequence!=lastRadio){lastRadio=RadioSequence;if(LocalRole==Role.Navigator)StartCoroutine(PlayRadio(RadioKind,RadioNode,Interference));}
        }
        IEnumerator PlayRadio(int kind,int node,bool interference)
        {
            string key=kind==0?"available":kind==1?"destroyed":"threat";
            AudioClip prefix=Resources.Load<AudioClip>("Radio/"+key);
            if(prefix!=null){audioSource.PlayOneShot(prefix,Volume);yield return new WaitForSeconds(prefix.length);}
            if(kind==2)yield break;
            AudioClip sector=interference?radioNoise:Resources.Load<AudioClip>("Radio/"+RoadGraph.Sector(node));
            if(sector!=null){audioSource.PlayOneShot(sector,Volume);yield return new WaitForSeconds(sector.length);}
            AudioClip ending=Resources.Load<AudioClip>("Radio/"+key+"_end");
            if(ending!=null)audioSource.PlayOneShot(ending,Volume);
        }
        static AudioClip Tone(string name,float frequency,float duration,bool noise)
        {
            const int rate=22050;var samples=new float[(int)(rate*duration)];var rng=new System.Random(1);
            for(int i=0;i<samples.Length;i++){float t=(float)i/rate;samples[i]=(noise?(float)rng.NextDouble()*2-1:Mathf.Sin(t*frequency*Mathf.PI*2))*.4f*(1-(float)i/samples.Length);}
            var clip=AudioClip.Create(name,samples.Length,1,rate,false);clip.SetData(samples,0);return clip;
        }
        public async void Leave()
        {
            StopAllCoroutines();audioSource.Stop();InRoom=false;MenuOpen=false;Unlock();State.phase=MissionPhase.Disconnected;
            await Network.Leave();State=new MissionState(balance);LocalRole=Role.None;Players=Array.Empty<PlayerEntry>();BuildWorld(48371,false);
        }
        void Lock(){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;lookYaw=0;lookPitch=0;}
        void Unlock(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        void OnDestroy(){foreach(var clip in new[]{gunSound,alarmSound,explosionSound,radioNoise})if(clip!=null)Destroy(clip);}
    }
}
