using System;
using System.IO;
using UnityEngine;

namespace DeadMile
{
    // Explicit development-build probe. Never enabled in a release player.
    public sealed class AutomationProbe : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        GameSession game;string mode,path;float began;bool chosen,started,reported,corrected,combatSeeded,grenadeSent,impactSent;
        int frames,bulletKills;float frameSeconds;float maxFrame;
        string Argument(string name){var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,name);return i>=0&&i+1<args.Length?args[i+1]:null;}
        void Start()
        {
            mode=Argument("-dmProbe");if(mode==null){enabled=false;return;}
            game=GetComponent<GameSession>();game.Automated=true;began=Time.realtimeSinceStartup;
            path=Argument("-dmReport")??Path.Combine(Application.persistentDataPath,"probe-"+mode+".json");
            ushort port=ushort.TryParse(Argument("-dmPort"),out var p)?p:(ushort)7788;
            if(mode=="preview"||mode=="performance") { if(Argument("-dmMenu")==null)game.Practice(); } else game.Network.StartLan(mode=="host","127.0.0.1",port);
        }
        void Update()
        {
            float elapsed=Time.realtimeSinceStartup-began;
            if(game.State.grenade)bulletKills=Mathf.Max(bulletKills,game.State.kills);
            if(game.Network.Connected&&!chosen&&mode!="extra"&&mode!="preview"&&mode!="performance")
            {
                Role role=mode=="host"?Role.Navigator:mode=="driver"?Role.Driver:Role.Gunner;
                game.ChooseRole(Argument("-dmConflict")!=null&&mode=="gunner"?Role.Driver:role);chosen=true;
            }
            if(mode=="gunner"&&Argument("-dmConflict")!=null&&elapsed>7&&!corrected){game.ChooseRole(Role.Gunner);corrected=true;}
            if(mode=="driver"&&Argument("-dmConflict")!=null&&elapsed>8&&!corrected){game.ChooseRole(Role.Driver);corrected=true;}
            if(mode=="host"&&elapsed>10&&!started&&game.Network.Roster.Ready){game.RequestStart();started=true;}
            if(mode=="host"&&game.Running&&elapsed>13&&!combatSeeded)
            {
                Vector3 p=game.Truck.Muzzle.position+game.Truck.Muzzle.forward*8;p.y=0;
                game.Director.Enemies.Add(new EnemyState{id=9001,kind=0,hits=1,position=p,pathIndex=game.Director.Path.LastIndex});
                game.Director.Enemies.Add(new EnemyState{id=9002,kind=2,hits=5,position=game.Truck.transform.position-game.Truck.transform.forward*120,pathIndex=game.Director.Path.LastIndex});
                combatSeeded=true;
            }
            if(game.Running&&mode=="gunner"&&elapsed>21&&!grenadeSent){game.Network.Send(new PlayerCommand{grenade=true});grenadeSent=true;}
            if(mode=="host"&&game.Running&&elapsed>23&&Argument("-dmImpact")!=null&&!impactSent)
            {game.Truck.CollisionDamage(3);impactSent=true;}
            if(game.Running&&mode=="driver")game.Network.Send(new PlayerCommand{throttle=elapsed<20?1:0,brake=elapsed>=20});
            if(game.Running&&mode=="gunner")game.Network.Send(new PlayerCommand{fire=elapsed<20,yaw=0,pitch=8});
            if(mode=="performance")
            {
                if(elapsed>10){frames++;frameSeconds+=Time.unscaledDeltaTime;maxFrame=Mathf.Max(maxFrame,Time.unscaledDeltaTime);}
                if(!corrected)
                {
                    Screen.SetResolution(1920,1080,FullScreenMode.Windowed);game.ChooseRole(Role.Gunner);corrected=true;
                    game.Network.Roster.Add(1);game.Network.Roster.Choose(1,Role.Driver);
                }
                game.Network.CommandReceived(1,new PlayerCommand{throttle=elapsed<25?.7f:0,brake=elapsed>=25});
                if(game.State.health<90)game.State.health=100; // Renderer benchmark, not a survival test.
                if(game.Director.Enemies.Count<15&&elapsed>30)
                    game.Director.Enemies.Add(new EnemyState{id=10000+Time.frameCount,kind=frames%3,hits=5,position=game.Truck.transform.position-game.Truck.transform.forward*35+game.Truck.transform.right*(frames%7-3),pathIndex=game.Director.Path.LastIndex});
            }
            if(mode=="preview"&&Argument("-dmSeat")!=null&&!corrected){if(Enum.TryParse<Role>(Argument("-dmSeat"),out var seat))game.ChooseRole(seat);corrected=true;}
            if(mode=="preview"&&elapsed>4&&!reported){ScreenCapture.CaptureScreenshot(path+".png");reported=true;}
            if(elapsed>(mode=="performance"?310:mode=="driver"&&Argument("-dmDisconnectClient")!=null?18:mode=="host"?26:mode=="preview"?8:32))
            {
                var report=new Report{collisionSequence=game.CollisionSequence,mode=mode,connected=game.Network.Connected,phase=game.State.phase.ToString(),role=game.LocalRole.ToString(),players=game.Players.Length,
                    hp=game.State.health,kills=game.State.kills,bulletKills=bulletKills,grenade=game.State.grenade,rounds=game.State.rounds,reserve=game.State.reserve,shots=game.State.shotSequence,position=game.Truck.transform.position,error=game.Network.Error,fps=frameSeconds>0?frames/frameSeconds:0,worstFrameMs=maxFrame*1000,measuredSeconds=frameSeconds,width=Screen.width,height=Screen.height};
                File.WriteAllText(path,JsonUtility.ToJson(report,true));Debug.Log("PROBE_RESULT "+JsonUtility.ToJson(report));Application.Quit();enabled=false;
            }
        }
        [Serializable] sealed class Report{public string mode,phase,role,error;public bool connected,grenade;public int kills,bulletKills,players,rounds,reserve,shots,collisionSequence;public float hp,fps,worstFrameMs,measuredSeconds;public int width,height;public Vector3 position;}
#endif
    }
}
