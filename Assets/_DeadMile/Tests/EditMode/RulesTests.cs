using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DeadMile.Tests
{
    public sealed class RulesTests
    {
        GameBalance config;MissionState state;
        [SetUp]public void SetUp(){config=ScriptableObject.CreateInstance<GameBalance>();state=new MissionState(config){phase=MissionPhase.Outbound};}
        [TearDown]public void TearDown(){UnityEngine.Object.DestroyImmediate(config);}
        [TestCase(20,10)][TestCase(100,50)][TestCase(1,.5f)]
        public void GrenadeHalvesCurrentHealth(float before,float after){state.health=before;Assert.IsTrue(state.UseGrenade(config));Assert.AreEqual(after,state.health);Assert.IsFalse(state.UseGrenade(config));Assert.AreEqual(after,state.health);}
        [TestCase(10,60)][TestCase(25,75)][TestCase(80,100)]
        public void CargoRepairsHalfMaximumExactlyOnce(float before,float after){state.health=before;Assert.IsTrue(state.CollectCargo(config));Assert.AreEqual(after,state.health);state.Damage(5);Assert.IsFalse(state.CollectCargo(config));Assert.AreEqual(after-5,state.health);}
        [Test]public void CannotWinWithoutCargo(){Assert.IsFalse(state.ReturnHome());state.CollectCargo(config);Assert.IsTrue(state.ReturnHome());Assert.IsFalse(state.ReturnHome());}
        [Test]public void LethalDamagePreventsCargoAndVictory(){state.Damage(200);Assert.AreEqual(MissionPhase.Lost,state.phase);Assert.IsFalse(state.CollectCargo(config));Assert.IsFalse(state.ReturnHome());Assert.IsFalse(state.UseGrenade(config));}
        [TestCase(float.NaN)][TestCase(float.PositiveInfinity)][TestCase(-20)]
        public void InvalidDamageDoesNotCorruptHealth(float amount){state.Damage(amount);Assert.AreEqual(100,state.health);}
        [Test]public void AutomaticReloadConsumesReserve(){for(int i=0;i<100;i++)Assert.IsTrue(state.Fire(config));Assert.IsFalse(state.Fire(config));state.Tick(config.reloadSeconds-.1f,config);Assert.AreEqual(0,state.rounds);state.Tick(.2f,config);Assert.AreEqual(100,state.rounds);Assert.AreEqual(200,state.reserve);}
        [Test]public void PartialReserveLoadsOnlyRemainingRounds(){state.rounds=1;state.reserve=17;state.Fire(config);state.Tick(4,config);Assert.AreEqual(17,state.rounds);Assert.AreEqual(0,state.reserve);}
        [Test]public void EmptyWeaponCannotFire(){state.rounds=0;state.reserve=0;Assert.IsFalse(state.Fire(config));Assert.AreEqual(0,state.shotSequence);}
        [Test]public void ResupplyIsOneUseAndNeverRepairs(){state.health=31;state.rounds=0;state.reserve=0;var supply=SupplyStatus.Available;Assert.IsTrue(state.Resupply(ref supply,config));Assert.AreEqual(100,state.rounds);Assert.AreEqual(300,state.reserve);Assert.AreEqual(31,state.health);Assert.AreEqual(SupplyStatus.Used,supply);Assert.IsFalse(state.Resupply(ref supply,config));}
        [Test]public void DestroyedDepotCannotResupply(){var supply=SupplyStatus.Destroyed;state.rounds=8;Assert.IsFalse(state.Resupply(ref supply,config));Assert.AreEqual(8,state.rounds);}
        [Test]public void ResupplyDuringReloadDoesNotDuplicateAmmunition(){state.rounds=1;state.Fire(config);var supply=SupplyStatus.Available;state.Resupply(ref supply,config);state.Tick(10,config);Assert.AreEqual(400,state.rounds+state.reserve);Assert.AreEqual(0,state.reloadRemaining);}
        [Test]public void LobbyDoesNotConsumeResources(){state.phase=MissionPhase.Lobby;Assert.IsFalse(state.Fire(config));Assert.IsFalse(state.UseGrenade(config));state.Damage(100);Assert.AreEqual(100,state.health);}
        [Test]public void FourthPlayerIsRejected(){var r=new RoleRoster();Assert.IsTrue(r.Add(1));Assert.IsTrue(r.Add(2));Assert.IsTrue(r.Add(3));Assert.IsFalse(r.Add(4));}
        [Test]public void SimultaneousRoleSelectionHasOneWinner(){var r=new RoleRoster();r.Add(1);r.Add(2);Assert.IsTrue(r.Choose(1,Role.Driver));Assert.IsFalse(r.Choose(2,Role.Driver));Assert.AreEqual(Role.None,r.Get(2));}
        [Test]public void StartRequiresThreeDistinctRoles(){var r=new RoleRoster();r.Add(0);r.Add(1);r.Add(2);r.Choose(0,Role.Navigator);r.Choose(1,Role.Driver);Assert.IsFalse(r.Ready);r.Choose(2,Role.Gunner);Assert.IsTrue(r.Ready);r.Remove(1);Assert.IsFalse(r.Ready);}
        [Test]public void UnknownPlayerAndInvalidRoleAreRejected(){var r=new RoleRoster();Assert.IsFalse(r.Choose(10,Role.Driver));r.Add(10);Assert.IsFalse(r.Choose(10,(Role)99));}
        [Test]public void GeneratedWorldsAreConnectedAndSupplyPointsUnique()
        {
            for(int seed=0;seed<1000;seed++)
            {
                var graph=new RoadGraph(seed);Assert.AreEqual(6,graph.supplies.Distinct().Count());
                for(int node=0;node<25;node++){Assert.IsNotEmpty(graph.Path(0,node),"Seed "+seed+" node "+node);Assert.IsNotEmpty(graph.Path(node,0));}
                Assert.IsFalse(graph.supplies.Contains(0));Assert.IsFalse(graph.supplies.Contains(graph.Goal));
                foreach(var edge in graph.edges)Assert.AreEqual(RoadGraph.Spacing,Vector3.Distance(graph.nodes[edge.a],graph.nodes[edge.b]),.01f);
            }
        }
        [Test]public void SameSeedRecreatesSameMap(){var a=new RoadGraph(783);var b=new RoadGraph(783);CollectionAssert.AreEqual(a.edges,b.edges);CollectionAssert.AreEqual(a.supplies,b.supplies);}
        [Test]public void DifferentSeedsProduceDifferentMaps(){Assert.AreNotEqual(new RoadGraph(1).edges.ToArray(),new RoadGraph(2).edges.ToArray());}
        [Test]public void TrailPreservesUTurnAndBacktracking(){var path=new TruckPath();path.Record(Vector3.zero);path.Record(new Vector3(0,0,10));path.Record(new Vector3(10,0,10));path.Record(new Vector3(0,0,10));path.Record(Vector3.zero);Assert.AreEqual(5,path.points.Count);Assert.AreEqual(new Vector3(10,0,10),path.Get(2));Assert.AreEqual(Vector3.zero,path.Get(4));}
        [Test]public void TrailTrimRetainsActiveEnemyIndices(){var path=new TruckPath();for(int i=0;i<1000;i++)path.Record(new Vector3(i*3,0,0));path.Trim(450);Assert.AreEqual(450,path.FirstIndex);Assert.AreEqual(new Vector3(450*3,0,0),path.Get(450));Assert.AreEqual(999,path.LastIndex);}
        [Test]public void IdleTruckDoesNotGrowTrail(){var path=new TruckPath();for(int i=0;i<1000;i++)path.Record(Vector3.zero);Assert.AreEqual(1,path.points.Count);}
        [TestCase(float.NaN)][TestCase(float.PositiveInfinity)][TestCase(2)]
        public void MalformedInputIsRejected(float value){Assert.IsFalse(new PlayerCommand{throttle=value}.Valid);}
        [Test]public void NormalInputAccepted(){Assert.IsTrue(new PlayerCommand{throttle=1,steer=-1,yaw=80,pitch=-40}.Valid);}
        [TestCase(0,1)][TestCase(1,2)][TestCase(2,5)]
        public void ZombieRequiresCorrectNumberOfHits(int kind,int hits){var director=new EnemyDirector(config,5);director.Enemies.Add(new EnemyState{id=1,kind=kind,hits=config.zombieHits[kind]});for(int i=1;i<hits;i++)Assert.IsFalse(director.Hit(1));Assert.IsTrue(director.Hit(1));Assert.IsEmpty(director.Enemies);Assert.IsFalse(director.Hit(1));}
        [Test]public void InterferenceRateMatchesTenPercentOnlyForCoordinates()
        {
            var random=new System.Random(771);int interference=0;
            for(int i=0;i<100000;i++)if(RadioRules.HasInterference(random,true,.1f))interference++;
            Assert.That(interference,Is.InRange(9500,10500));
            for(int i=0;i<100;i++)Assert.IsFalse(RadioRules.HasInterference(random,false,1));
            Assert.IsFalse(RadioRules.HasInterference(random,true,0));Assert.IsTrue(RadioRules.HasInterference(random,true,1));
        }
    }
}
