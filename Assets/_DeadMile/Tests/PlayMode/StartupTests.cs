using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeadMile.Tests
{
    public sealed class StartupTests
    {
        [UnityTest] public IEnumerator SceneStartsAndPracticeCanBeRestarted()
        {
            var root=new GameObject("Startup regression");var game=root.AddComponent<GameSession>();
            yield return null;
            Assert.IsNotNull(game.Network.Manager.NetworkConfig);
            Assert.IsNotNull(game.Truck.Body);Assert.IsNotNull(game.View);
            Assert.AreEqual(MissionPhase.Lobby,game.State.phase);
            game.Automated=true;game.Practice();yield return new WaitForSeconds(.5f);
            Assert.AreEqual(MissionPhase.Outbound,game.State.phase);
            Assert.AreEqual(Role.Driver,game.LocalRole);
            Assert.IsFalse(game.Truck.Body.isKinematic);
            game.ChooseRole(Role.Gunner);yield return null;Assert.AreEqual(Role.Gunner,game.LocalRole);
            game.Leave();yield return new WaitForSeconds(.2f);Assert.AreEqual(MissionPhase.Lobby,game.State.phase);
            Object.Destroy(game.World.gameObject);Object.Destroy(game.Truck.gameObject);Object.Destroy(game.View.gameObject);Object.Destroy(root);
            yield return null;
        }
        [UnityTest] public IEnumerator FullMissionUsesDepotRepairsAndReturnsHome()
        {
            var root=new GameObject("Mission integration");var game=root.AddComponent<GameSession>();
            game.Automated=true;game.Practice();game.balance.supplySeconds=.05f;
            yield return null;
            game.State.Damage(60);
            int node=game.World.Graph.supplies[0];
            game.Truck.Body.position=game.World.Graph.nodes[node]+Vector3.up*.2f;
            game.Truck.Body.linearVelocity=Vector3.zero;
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(SupplyStatus.Used,game.Supplies[0]);Assert.AreEqual(40,game.State.health);
            game.Truck.Body.position=game.World.Graph.nodes[game.World.Graph.Goal]+Vector3.up*.2f;
            game.Truck.Body.linearVelocity=Vector3.zero;
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(MissionPhase.Returning,game.State.phase);Assert.AreEqual(90,game.State.health);
            game.Truck.Body.position=game.World.Graph.nodes[0]+Vector3.up*.2f;
            game.Truck.Body.linearVelocity=Vector3.zero;
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(MissionPhase.Won,game.State.phase);
            Object.Destroy(game.World.gameObject);Object.Destroy(game.Truck.gameObject);Object.Destroy(game.View.gameObject);Object.Destroy(root);
            yield return null;
        }
        [UnityTest] public IEnumerator RolePermissionsGrenadeAndSpawnVisibility()
        {
            var root=new GameObject("Authority integration");var game=root.AddComponent<GameSession>();game.Automated=true;game.Practice();
            yield return null;
            game.Network.Send(new PlayerCommand{fire=true,grenade=true});yield return null;
            Assert.AreEqual(100,game.State.rounds);Assert.IsTrue(game.State.grenade);
            game.ChooseRole(Role.Gunner);yield return null;
            game.Network.Send(new PlayerCommand{throttle=1,fire=true});yield return null;
            Assert.AreEqual(0,game.Truck.Throttle);Assert.Less(game.State.rounds,100);
            game.Director.Enemies.Add(new EnemyState{id=999,kind=2,hits=5,position=Vector3.one*300});
            game.State.Damage(20);game.Network.Send(new PlayerCommand{grenade=true});yield return null;
            Assert.AreEqual(40,game.State.health);Assert.IsFalse(game.State.grenade);Assert.IsEmpty(game.Director.Enemies);
            Assert.IsFalse(game.CanSpawn(game.Truck.transform.position-game.Truck.transform.forward*60));
            Assert.IsTrue(game.CanSpawn(game.Truck.transform.position-game.Truck.transform.forward*250));
            game.State.Damage(100);yield return null;Assert.AreEqual(MissionPhase.Lost,game.State.phase);
            Object.Destroy(game.World.gameObject);Object.Destroy(game.Truck.gameObject);Object.Destroy(game.View.gameObject);Object.Destroy(root);
            yield return null;
        }
        [UnityTest] public IEnumerator DirectorSpawnsBehindTheTruckOutsideAllViews()
        {
            var root=new GameObject("Director integration");var game=root.AddComponent<GameSession>();game.Automated=true;game.Practice();yield return null;
            var truck=game.Truck.transform;
            for(int i=-300;i<=0;i+=2)game.Director.Path.Record(truck.position+truck.forward*i);
            game.State.elapsed=100;
            for(int i=0;i<20&&game.Director.Enemies.Count==0;i++)
            {
                game.State.elapsed+=20;game.Director.Tick(.02f,game.State,game.Truck,game.CanSpawn,.5f);
            }
            Assert.IsNotEmpty(game.Director.Enemies);
            foreach(var enemy in game.Director.Enemies)
            {
                Assert.Less(Vector3.Dot(enemy.position-truck.position,truck.forward),0);
                Assert.Greater(Vector3.Distance(enemy.position,truck.position),game.View.farClipPlane);
            }
            Object.Destroy(game.World.gameObject);Object.Destroy(game.Truck.gameObject);Object.Destroy(game.View.gameObject);Object.Destroy(root);yield return null;
        }
        [UnityTest] public IEnumerator RadioEventsChangeRealDepotState()
        {
            var root=new GameObject("Radio integration");var game=root.AddComponent<GameSession>();game.Automated=true;
            game.balance.radioInterval=.02f;game.balance.interferenceChance=1;game.Practice();yield return new WaitForSeconds(.4f);
            Assert.Greater(game.RadioSequence,0);
            if(game.RadioKind==1){Assert.AreEqual(SupplyStatus.Destroyed,game.Supplies[game.World.Graph.supplies.IndexOf(game.RadioNode)]);Assert.IsTrue(game.Interference);StringAssert.Contains("[STATIC]",game.Radio);}
            else if(game.RadioKind==0){Assert.AreEqual(SupplyStatus.Available,game.Supplies[game.World.Graph.supplies.IndexOf(game.RadioNode)]);Assert.IsTrue(game.Interference);}
            else Assert.Greater(game.Director.ThreatUntil,game.State.elapsed);
            Object.Destroy(game.World.gameObject);Object.Destroy(game.Truck.gameObject);Object.Destroy(game.View.gameObject);Object.Destroy(root);yield return null;
        }
        [UnityTest] public IEnumerator AllRoadCentrelinesHaveTruckClearance()
        {
            for(int seed=0;seed<5;seed++)
            {
                var world=new GameObject("Road clearance").AddComponent<WorldView>();world.Build(seed);yield return null;
                Physics.SyncTransforms();
                foreach(var edge in world.Graph.edges)
                {
                    Vector3 a=world.Graph.nodes[edge.a],b=world.Graph.nodes[edge.b];Quaternion rotation=Quaternion.LookRotation(b-a);
                    for(float distance=0;distance<=RoadGraph.Spacing;distance+=5)
                    {
                        Vector3 point=Vector3.Lerp(a,b,distance/RoadGraph.Spacing)+Vector3.up*1.5f;
                        foreach(var hit in Physics.OverlapBox(point,new Vector3(1.4f,1.2f,3.5f),rotation))
                            Assert.IsFalse(hit.transform.IsChildOf(world.transform),"Road obstructed: seed="+seed+" object="+hit.name+" position="+point);
                    }
                }
                Object.Destroy(world.gameObject);yield return null;
            }
        }
        [UnityTest] public IEnumerator UsedDepotLosesProtectionWithoutRemovingExistingEnemies()
        {
            var root=new GameObject("Depot protection");var game=root.AddComponent<GameSession>();game.Automated=true;game.Practice();yield return null;
            Vector3 point=game.World.Graph.nodes[game.World.Graph.supplies[0]]+Vector3.forward*8;
            Assert.IsFalse(game.CanSpawn(point));
            game.Supplies[0]=SupplyStatus.Used;Assert.IsTrue(game.CanSpawn(point));
            game.Supplies[0]=SupplyStatus.Destroyed;Assert.IsTrue(game.CanSpawn(point));
            game.Supplies[0]=SupplyStatus.Available;
            game.Director.Enemies.Add(new EnemyState{id=87,kind=0,hits=1,position=point,pathIndex=0});
            game.Director.Tick(0,game.State,game.Truck,game.CanSpawn);
            Assert.AreEqual(1,game.Director.Enemies.Count);
            Object.Destroy(game.World.gameObject);Object.Destroy(game.Truck.gameObject);Object.Destroy(game.View.gameObject);Object.Destroy(root);yield return null;
        }
        [UnityTest] public IEnumerator DirectorAdaptsToHealthProgressAmmoAndReturnPhase()
        {
            var root=new GameObject("Director balance");var game=root.AddComponent<GameSession>();game.Automated=true;game.Practice();yield return null;
            float Interval(float health,int ammo,MissionPhase phase,float progress)
            {
                var director=new EnemyDirector(game.balance,42);
                for(int i=-300;i<=0;i+=2)director.Path.Record(game.Truck.transform.position+game.Truck.transform.forward*i);
                var state=new MissionState(game.balance){phase=phase,health=health,rounds=ammo,reserve=0,elapsed=100};
                director.Tick(0,state,game.Truck,_=>true,progress);
                Assert.AreEqual(1,director.Enemies.Count);
                return director.NextSpawnAt-state.elapsed;
            }
            float normal=Interval(100,100,MissionPhase.Outbound,.5f);
            Assert.Greater(Interval(10,100,MissionPhase.Outbound,.5f),normal);
            Assert.Greater(Interval(100,0,MissionPhase.Outbound,.5f),normal);
            Assert.Less(Interval(100,100,MissionPhase.Returning,.5f),normal);
            Assert.Less(Interval(100,100,MissionPhase.Outbound,1),Interval(100,100,MissionPhase.Outbound,0));
            var capped=new EnemyDirector(game.balance,42);
            for(int i=0;i<15;i++)capped.Enemies.Add(new EnemyState{id=i,hits=1});
            capped.Path.Record(Vector3.zero);capped.Tick(0,game.State,game.Truck,_=>true);
            Assert.AreEqual(15,capped.Enemies.Count);
            Object.Destroy(game.World.gameObject);Object.Destroy(game.Truck.gameObject);Object.Destroy(game.View.gameObject);Object.Destroy(root);yield return null;
        }
    }
}
