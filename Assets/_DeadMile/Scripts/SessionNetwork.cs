using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace DeadMile
{
    [Serializable] public sealed class PlayerCommand
    {
        public int action, role;
        public float throttle,steer,yaw,pitch;
        public bool brake,fire,grenade;
        public bool Valid => Finite(throttle)&&Finite(steer)&&Finite(yaw)&&Finite(pitch)&&Mathf.Abs(throttle)<=1&&Mathf.Abs(steer)<=1&&Mathf.Abs(yaw)<=180&&Mathf.Abs(pitch)<=85;
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    }
    [Serializable] public sealed class PlayerEntry { public ulong id;public Role role; }
    [Serializable] public sealed class GameSnapshot
    {
        public int seed,version=1;public MissionState state;
        public int collisionSequence;
        public Vector3 position;public Quaternion rotation;public float speed,gunYaw,gunPitch,loading,steering;
        public EnemyState[] enemies;public SupplyStatus[] supplies;public PlayerEntry[] players;
        public string radio,director,error;public int radioSequence,radioKind,radioNode;public bool interference;
    }
    public sealed class SessionNetwork : MonoBehaviour
    {
        public NetworkManager Manager {get;private set;}
        public readonly RoleRoster Roster=new RoleRoster();
        public bool Offline {get;private set;}
        public bool Host => Offline || (Manager!=null&&Manager.IsServer);
        public bool Connected => Offline || (Manager!=null&&Manager.IsConnectedClient);
        public bool Busy {get;private set;}
        public string Error="",JoinCode="";
        public Action<ulong,PlayerCommand> CommandReceived;
        public Action<GameSnapshot> SnapshotReceived;
        public Action ConnectionLost;
        public Func<bool> MissionStarted;
        ISession session;UnityTransport transport;bool registered,leaving;
        readonly HashSet<ulong> pending=new HashSet<ulong>();
        public void Initialize()
        {
            var root=new GameObject("Network transport");Manager=root.AddComponent<NetworkManager>();
            transport=root.AddComponent<UnityTransport>();Manager.NetworkConfig=new NetworkConfig();Manager.NetworkConfig.NetworkTransport=transport;
            Manager.NetworkConfig.EnableSceneManagement=false;Manager.NetworkConfig.ConnectionApproval=true;
            Manager.NetworkConfig.TickRate=30;Manager.NetworkConfig.ProtocolVersion=1;
            Manager.ConnectionApprovalCallback=Approve;
            Manager.OnClientConnectedCallback+=ConnectedClient;
            Manager.OnClientDisconnectCallback+=DisconnectedClient;
            Manager.OnTransportFailure+=()=>{Error="Transport failed. Check network connection.";ConnectionLost?.Invoke();};
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            bool allowed=!(MissionStarted?.Invoke()??false)&&Roster.Count+pending.Count<3;
            response.Approved=allowed;response.CreatePlayerObject=false;response.Pending=false;
            response.Reason=allowed?"":(Roster.Count+pending.Count>=3?"Room is full (3 players).":"Mission already started.");
            if(allowed)pending.Add(request.ClientNetworkId);
        }
        void ConnectedClient(ulong id)
        {
            Register();pending.Remove(id);
            if(Manager.IsServer)Roster.Add(id);
            Debug.Log($"Network connected client={id}");
        }
        void DisconnectedClient(ulong id)
        {
            pending.Remove(id);Roster.Remove(id);
            if(leaving)return;
            if((MissionStarted?.Invoke()??false)||id==Manager.LocalClientId)
            {
                string reason=Manager.DisconnectReason;
                Error=reason=="Room is full (3 players)."||reason=="Mission already started."?reason:"A player disconnected. The session has ended.";
                ConnectionLost?.Invoke();
            }
        }
        void Register()
        {
            if(registered||Manager.CustomMessagingManager==null)return;
            registered=true;
            Manager.CustomMessagingManager.RegisterNamedMessageHandler("dm-command",(sender,reader)=>
            {
                if(!Manager.IsServer||reader.Length>2048)return;
                try {reader.ReadValueSafe(out string json);var c=JsonUtility.FromJson<PlayerCommand>(json);if(c!=null&&c.Valid)CommandReceived?.Invoke(sender,c);}
                catch(Exception e){Debug.LogWarning("Rejected command: "+e.GetType().Name);}
            });
            Manager.CustomMessagingManager.RegisterNamedMessageHandler("dm-state",(sender,reader)=>
            {
                if(Manager.IsServer||sender!=NetworkManager.ServerClientId||reader.Length>65536)return;
                try {reader.ReadValueSafe(out string json);var s=JsonUtility.FromJson<GameSnapshot>(json);if(s!=null&&s.version==1)SnapshotReceived?.Invoke(s);}
                catch(Exception e){Debug.LogWarning("Rejected snapshot: "+e.GetType().Name);}
            });
        }
        public void StartPractice(){Offline=true;Roster.Clear();Roster.Add(0);Roster.Choose(0,Role.Driver);Error="";}
        public void StartLan(bool host,string address,ushort port=7777)
        {
            if(Manager.IsListening)return;
            Error="";leaving=false;Roster.Clear();pending.Clear();registered=false;
            transport.SetConnectionData(address,port,host?"0.0.0.0":null);
            bool started=host?Manager.StartHost():Manager.StartClient();Register();
            if(!started)Error="Could not start network session.";
        }
        public async Task StartRelay(bool host,string code)
        {
            if(Busy||Manager.IsListening)return;
            Busy=true;Error="";leaving=false;registered=false;Roster.Clear();pending.Clear();
            try
            {
                if(string.IsNullOrEmpty(Application.cloudProjectId))throw new InvalidOperationException("Link this Unity project to Unity Cloud and enable Multiplayer Services first.");
                await UnityServices.InitializeAsync();
                if(!AuthenticationService.Instance.IsSignedIn)await AuthenticationService.Instance.SignInAnonymouslyAsync();
                session=host?await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions{MaxPlayers=3,IsPrivate=true}.WithRelayNetwork()):await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                JoinCode=session.Code;Register();
            }
            catch(Exception e){Error="Relay connection failed: "+e.GetType().Name;Debug.LogWarning(Error);if(Manager.IsListening)Manager.Shutdown();}
            finally{Busy=false;}
        }
        public void Send(PlayerCommand command)
        {
            if(!command.Valid)return;
            if(Host){CommandReceived?.Invoke(Offline?0:Manager.LocalClientId,command);return;}
            if(Connected)SendJson("dm-command",NetworkManager.ServerClientId,JsonUtility.ToJson(command));
        }
        public void Broadcast(GameSnapshot snapshot)
        {
            if(Offline||!Manager.IsServer)return;
            string json=JsonUtility.ToJson(snapshot);
            foreach(ulong id in Manager.ConnectedClientsIds)if(id!=Manager.LocalClientId)SendJson("dm-state",id,json);
        }
        void SendJson(string name,ulong id,string json)
        {
            using(var writer=new FastBufferWriter(json.Length*4+16,Allocator.Temp))
            {writer.WriteValueSafe(json);Manager.CustomMessagingManager.SendNamedMessage(name,id,writer,NetworkDelivery.ReliableFragmentedSequenced);}
        }
        public async Task Leave()
        {
            leaving=true;Offline=false;Roster.Clear();pending.Clear();registered=false;JoinCode="";
            if(session!=null){try{await session.LeaveAsync();}catch(Exception e){Debug.LogWarning("Leave session: "+e.GetType().Name);}session=null;}
            if(Manager.IsListening)Manager.Shutdown();
        }
        void OnDestroy(){if(Manager!=null){Manager.Shutdown();Destroy(Manager.gameObject);}}
    }
}
