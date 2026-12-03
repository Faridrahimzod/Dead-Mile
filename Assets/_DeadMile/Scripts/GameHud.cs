using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadMile
{
    public sealed class GameHud : MonoBehaviour
    {
        GameSession game;string address="127.0.0.1",code="";bool settings,mapCursor;float zoom=1;Vector2 pan;
        int displayedSeed;
        readonly List<int> marks=new List<int>();GUIStyle title,heading,body,small,button;
        readonly Color ivory=new Color(.9f,.9f,.8f),accent=new Color(.82f,.58f,.27f),panel=new Color(.045f,.07f,.07f,.94f);
        void Awake(){game=GetComponent<GameSession>();}
        void Update()
        {
            if(displayedSeed!=game.Seed){displayedSeed=game.Seed;marks.Clear();zoom=1;pan=Vector2.zero;}
            if(Input.GetKeyDown(KeyCode.Escape)||game.LocalRole!=Role.Navigator)mapCursor=false;
            if(game.Running&&game.LocalRole==Role.Navigator&&Input.GetKeyDown(KeyCode.Tab))
            {mapCursor=!mapCursor;game.MenuOpen=mapCursor;Cursor.lockState=mapCursor?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=mapCursor;}
        }
        void Styles()
        {
            if(title!=null)return;
            title=new GUIStyle(GUI.skin.label){fontSize=58,wordWrap=false,fontStyle=FontStyle.Bold,normal={textColor=ivory}};
            heading=new GUIStyle(GUI.skin.label){fontSize=25,fontStyle=FontStyle.Bold,normal={textColor=ivory}};
            body=new GUIStyle(GUI.skin.label){fontSize=19,wordWrap=true,normal={textColor=ivory}};
            small=new GUIStyle(body){fontSize=14};
            button=new GUIStyle(GUI.skin.button){fontSize=19,fixedHeight=46,margin=new RectOffset(0,0,5,5)};
        }
        void OnGUI()
        {
            Styles();GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1600f,Screen.height/900f,1));
            if(!game.InRoom){Menu();return;}
            if(game.State.phase==MissionPhase.Lobby){Lobby();return;}
            if(!game.Running){Result();return;}
            Hud();if(game.LocalRole==Role.Navigator)Map();
            if(game.MenuOpen&&!mapCursor)Pause();
        }
        void Panel(Rect r){Color old=GUI.color;GUI.color=panel;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        void Menu()
        {
            Panel(new Rect(70,65,520,770));GUILayout.BeginArea(new Rect(105,95,450,710));
            GUILayout.Label("DEAD MILE",title);GUILayout.Label("THREE SEATS. ONE WAY HOME.",small);GUILayout.Space(22);
            if(settings){Settings();GUILayout.EndArea();return;}
            GUILayout.Label("A cooperative supply run through the infected wilderness.",body);GUILayout.Space(15);
            GUI.enabled=!game.Network.Busy;
            GUI.enabled=!game.Network.Busy&&!string.IsNullOrEmpty(Application.cloudProjectId);
            if(GUILayout.Button("CREATE ONLINE SESSION",button)) _=game.Network.StartRelay(true,"");
            GUILayout.BeginHorizontal();code=GUILayout.TextField(code,12,GUILayout.Height(40));
            if(GUILayout.Button("JOIN BY CODE",button,GUILayout.Width(210)))_=game.Network.StartRelay(false,code);GUILayout.EndHorizontal();
            GUI.enabled=!game.Network.Busy;
            if(string.IsNullOrEmpty(Application.cloudProjectId))GUILayout.Label("Online services are not configured. LAN is available.",small);
            GUILayout.Space(12);GUILayout.Label("LOCAL NETWORK",small);
            address=GUILayout.TextField(address,128,GUILayout.Height(32));
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("HOST LAN",button))game.Network.StartLan(true,"127.0.0.1");
            if(GUILayout.Button("JOIN LAN",button))game.Network.StartLan(false,address);GUILayout.EndHorizontal();
            if(GUILayout.Button("SOLO PRACTICE",button))game.Practice();
            GUILayout.Label("Practice only: switch seats with 1 / 2 / 3. Multiplayer requires three players.",small);
            if(GUILayout.Button("SETTINGS",button))settings=true;
            if(GUILayout.Button("QUIT",button))Application.Quit();GUI.enabled=true;
            if(game.Network.Busy)GUILayout.Label("Connecting…",body);
            GUILayout.Label(game.Network.Error,small);GUILayout.EndArea();
            GUI.Label(new Rect(1050,805,450,50),"UNITY 6  /  COOPERATIVE SURVIVAL\nDEVELOPMENT PROTOTYPE",small);
        }
        void Settings()
        {
            GUILayout.Label("SETTINGS",heading);GUILayout.Space(20);
            GUILayout.Label("Volume",body);game.Volume=GUILayout.HorizontalSlider(game.Volume,0,1);
            GUILayout.Label("Mouse sensitivity",body);game.MouseSensitivity=GUILayout.HorizontalSlider(game.MouseSensitivity,.3f,5);
            if(GUILayout.Button("1920 × 1080",button))Screen.SetResolution(1920,1080,FullScreenMode.Windowed);
            if(GUILayout.Button("1280 × 720",button))Screen.SetResolution(1280,720,FullScreenMode.Windowed);
            GUILayout.Label("Shadows",body);
            if(GUILayout.Button(QualitySettings.shadows==ShadowQuality.Disable?"OFF — ENABLE":"ON — DISABLE",button))QualitySettings.shadows=QualitySettings.shadows==ShadowQuality.Disable?ShadowQuality.All:ShadowQuality.Disable;
            if(GUILayout.Button("BACK",button))settings=false;
        }
        void Lobby()
        {
            Panel(new Rect(430,140,740,610));GUILayout.BeginArea(new Rect(475,175,650,540));
            GUILayout.Label("ASSEMBLE THE CREW",heading);GUILayout.Label("Three players. Three different responsibilities.",body);
            if(!string.IsNullOrEmpty(game.Network.JoinCode))GUILayout.Label("INVITE CODE: "+game.Network.JoinCode,heading);
            GUILayout.Space(25);
            foreach(var player in game.Players)GUILayout.Label("Player "+player.id+"   /   "+player.role,body);
            GUILayout.Space(20);
            foreach(Role role in new[]{Role.Driver,Role.Navigator,Role.Gunner})
            {
                bool occupied=false;foreach(var p in game.Players)if(p.role==role&&p.id!=game.Network.Manager.LocalClientId)occupied=true;
                GUI.enabled=!occupied;if(GUILayout.Button(role.ToString().ToUpperInvariant()+(occupied?" — OCCUPIED":""),button))game.ChooseRole(role);GUI.enabled=true;
            }
            if(game.Authority){GUI.enabled=game.Network.Roster.Ready;if(GUILayout.Button("BEGIN SUPPLY RUN",button))game.RequestStart();GUI.enabled=true;}
            else GUILayout.Label("Waiting for host to begin the mission.",body);
            if(GUILayout.Button("LEAVE",button))game.Leave();GUILayout.EndArea();
        }
        void Hud()
        {
            Panel(new Rect(30,25,390,125));GUI.Label(new Rect(50,40,350,35),game.LocalRole.ToString().ToUpperInvariant(),heading);
            GUI.Label(new Rect(50,80,350,30),"TRUCK "+Mathf.CeilToInt(game.State.health)+" HP   |   GRENADE "+(game.State.grenade?"1":"0"),body);
            Bar(new Rect(50,120,345,6),game.State.health/game.balance.maxHealth,accent);
            Panel(new Rect(1080,25,490,100));GUI.Label(new Rect(1100,40,450,30),game.State.phase==MissionPhase.Outbound?"OBJECTIVE: REACH E5 / LOAD CARGO":"OBJECTIVE: RETURN TO A1",body);
            GUI.Label(new Rect(1100,77,450,25),TimeSpan.FromSeconds(game.State.elapsed).ToString(@"mm\:ss")+"   |   "+Mathf.RoundToInt((game.Authority?game.Truck.Speed:game.Truck.RemoteSpeed)*3.6f)+" KM/H",small);
            if(game.LocalRole==Role.Gunner)
            {
                Panel(new Rect(1160,735,410,130));GUI.Label(new Rect(1190,755,350,40),game.State.rounds+" / "+game.State.reserve,heading);
                GUI.Label(new Rect(1190,803,350,40),game.State.reloadRemaining>0?"RELOADING "+game.State.reloadRemaining.ToString("F1")+"s":"LMB FIRE  /  G GRENADE",small);
                // Crosshair follows the actual barrel ray, including vehicle rotation.
                Vector3 aim=game.Truck.Muzzle.position+game.Truck.Muzzle.forward*80;
                if(Physics.Raycast(game.Truck.Muzzle.position,game.Truck.Muzzle.forward,out var hit,180))aim=hit.point;
                Vector3 screen=game.View.WorldToScreenPoint(aim);
                if(screen.z>0){float x=screen.x/Screen.width*1600,y=(1-screen.y/Screen.height)*900;Line(new Vector2(x-10,y),new Vector2(x+10,y),ivory,2);Line(new Vector2(x,y-10),new Vector2(x,y+10),ivory,2);}
            }
            if(game.Loading>0){Panel(new Rect(550,740,500,90));GUI.Label(new Rect(575,755,450,30),"LOADING — KEEP THE TRUCK STOPPED",body);Bar(new Rect(575,800,450,8),game.Loading,accent);}
            GUI.Label(new Rect(35,860,1000,30),game.Network.Offline?"PRACTICE  |  1 DRIVER  2 NAVIGATOR  3 GUNNER  |  WASD DRIVE  SPACE BRAKE  ESC MENU":"WASD DRIVE  /  SPACE BRAKE  /  MOUSE LOOK  /  ESC MENU",small);
        }
        void Map()
        {
            Rect r=new Rect(780,175,780,540);Panel(r);
            GUI.Label(new Rect(805,190,720,30),"ROUTE CHART   /   TAB: MARK MAP   /   WHEEL: ZOOM",body);
            Rect map=new Rect(810,240,700,410);
            GUI.BeginGroup(map);
            Vector2 Point(Vector3 p)=>new Vector2(35+p.x/960*570,375-p.z/960*340)*zoom+pan;
            foreach(var e in game.World.Graph.edges)Line(Point(game.World.Graph.nodes[e.a]),Point(game.World.Graph.nodes[e.b]),new Color(.4f,.49f,.43f),3);
            for(int i=0;i<game.World.Graph.nodes.Count;i++)
            {
                Vector2 p=Point(game.World.Graph.nodes[i]);bool special=i==0||i==game.World.Graph.Goal||game.World.Graph.supplies.Contains(i);
                GUI.Label(new Rect(p.x-12,p.y-10,100,24),i==0?"A1 HOME":i==24?"E5 CARGO":RoadGraph.Sector(i),small);
                if(special)Bar(new Rect(p.x-4,p.y+13,8,8),1,accent);
                if(mapCursor&&GUI.Button(new Rect(p.x-10,p.y-12,25,30),GUIContent.none,GUIStyle.none)){if(marks.Contains(i))marks.Remove(i);else marks.Add(i);}
            }
            for(int i=1;i<marks.Count;i++)Line(Point(game.World.Graph.nodes[marks[i-1]]),Point(game.World.Graph.nodes[marks[i]]),accent,3);
            foreach(int n in marks){var p=Point(game.World.Graph.nodes[n]);GUI.Label(new Rect(p.x,p.y-30,40,30),"×",heading);}
            var truck=Point(game.Truck.transform.position);Bar(new Rect(truck.x-5,truck.y-5,10,10),1,Color.white);
            GUI.EndGroup();
            if(mapCursor&&Event.current.type==EventType.ScrollWheel&&map.Contains(Event.current.mousePosition)){zoom=Mathf.Clamp(zoom-Event.current.delta.y*.05f,.7f,2);Event.current.Use();}
            if(mapCursor&&Event.current.type==EventType.MouseDrag&&Event.current.button==1&&map.Contains(Event.current.mousePosition)){pan+=Event.current.delta;Event.current.Use();}
            GUI.Label(new Rect(805,665,710,40),"AMMO: amber squares  |  RIGHT DRAG: PAN  |  Marks are manual",small);
            Panel(new Rect(30,620,700,210));GUI.Label(new Rect(55,640,650,30),"RADIO / NAVIGATOR CHANNEL",heading);
            GUI.Label(new Rect(55,690,640,110),string.IsNullOrEmpty(game.Radio)?"Awaiting transmission…":game.Radio,body);
        }
        void Pause()
        {
            Panel(new Rect(550,260,500,390));GUILayout.BeginArea(new Rect(590,290,420,330));
            GUILayout.Label("CREW MENU",heading);GUILayout.Label("The world continues while this menu is open.",body);
            if(GUILayout.Button("RESUME",button)){game.MenuOpen=false;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
            if(GUILayout.Button("LEAVE SESSION",button))game.Leave();GUILayout.EndArea();
        }
        void Result()
        {
            Panel(new Rect(430,230,740,420));GUILayout.BeginArea(new Rect(475,270,650,340));
            bool win=game.State.phase==MissionPhase.Won,disconnect=game.State.phase==MissionPhase.Disconnected;
            GUILayout.Label(win?"SUPPLIES DELIVERED":disconnect?"CONNECTION LOST":"TRUCK DESTROYED",heading);
            GUILayout.Label(win?"Your crew made it home.":disconnect?game.Network.Error:"The supply run has ended.",body);
            GUILayout.Space(20);GUILayout.Label("Truck: "+Mathf.CeilToInt(game.State.health)+" HP  |  Infected: "+game.State.kills,body);
            GUILayout.Label("Time: "+TimeSpan.FromSeconds(game.State.elapsed).ToString(@"mm\:ss"),body);
            if(GUILayout.Button("RETURN TO MENU",button))game.Leave();GUILayout.EndArea();
        }
        static void Bar(Rect r,float fraction,Color color)
        {Color old=GUI.color;GUI.color=color;GUI.DrawTexture(new Rect(r.x,r.y,r.width*Mathf.Clamp01(fraction),r.height),Texture2D.whiteTexture);GUI.color=old;}
        static void Line(Vector2 a,Vector2 b,Color color,float width)
        {
            Color old=GUI.color;GUI.color=color;
            if(Mathf.Abs(a.x-b.x)<.01f)GUI.DrawTexture(new Rect(a.x-width/2,Mathf.Min(a.y,b.y),width,Mathf.Abs(a.y-b.y)),Texture2D.whiteTexture);
            else if(Mathf.Abs(a.y-b.y)<.01f)GUI.DrawTexture(new Rect(Mathf.Min(a.x,b.x),a.y-width/2,Mathf.Abs(a.x-b.x),width),Texture2D.whiteTexture);
            else
            {
                int steps=Mathf.CeilToInt(Vector2.Distance(a,b)/2);
                for(int i=0;i<=steps;i++){Vector2 p=Vector2.Lerp(a,b,(float)i/steps);GUI.DrawTexture(new Rect(p.x-width/2,p.y-width/2,width,width),Texture2D.whiteTexture);}
            }
            GUI.color=old;
        }
    }
}
