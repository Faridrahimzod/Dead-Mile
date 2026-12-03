using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeadMile.Tests
{
    public sealed class TruckHandlingTests
    {
        static readonly Vector3 TestOrigin = new Vector3(3000, 0, 3000);
        WorldView world;
        TruckController truck;
        GameBalance balance;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            balance = ScriptableObject.CreateInstance<GameBalance>();
            world = new GameObject("Handling test ground").AddComponent<WorldView>();
            world.transform.position = TestOrigin;
            var material = world.Material("Test material", Color.gray);
            world.Dark = world.Metal = world.Rust = material;
            world.Box("Flat ground", new Vector3(0, -.3f, 0), new Vector3(1000, .5f, 1000), material, true).AddComponent<DriveableSurface>().IsRoad = true;
            truck = new GameObject("Handling test truck").AddComponent<TruckController>();
            truck.transform.position = TestOrigin + Vector3.up * .2f;
            truck.Build(world, balance, true);
            yield return new WaitForSeconds(1);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(truck.gameObject);
            Object.Destroy(world.gameObject);
            Object.Destroy(balance);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HighSpeedDirectionChangesStayControlled()
        {
            truck.Body.linearVelocity = Vector3.forward * balance.maxSpeed;
            truck.Throttle = 1;
            float peakYaw = 0, peakSidewaysSpeed = 0, peakHeight = 0;
            float damage = 0;
            truck.CollisionDamage = amount => damage += amount;
            for (int step = 0; step < 350; step++)
            {
                truck.Steering = step < 125 ? 1 : step < 250 ? -1 : 0;
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(4, truck.GroundedWheelCount, "Every wheel must keep road support during the turn.");
                Assert.AreEqual(0, truck.Body.linearVelocity.y, .001f, "No upward launch velocity is allowed.");
                Assert.AreEqual(0, Mathf.DeltaAngle(0, truck.Body.rotation.eulerAngles.x), .01f);
                Assert.AreEqual(0, Mathf.DeltaAngle(0, truck.Body.rotation.eulerAngles.z), .01f);
                peakYaw = Mathf.Max(peakYaw, Mathf.Abs(truck.Body.angularVelocity.y));
                peakSidewaysSpeed = Mathf.Max(peakSidewaysSpeed, Mathf.Abs(Vector3.Dot(truck.Body.linearVelocity, truck.transform.right)));
                peakHeight = Mathf.Max(peakHeight, truck.transform.position.y);
            }
            Assert.AreEqual(0, damage, "Driving on clear terrain must not cause collision damage.");
            Debug.Log($"HANDLING peakYaw={peakYaw:F3}rad/s lateralSpeed={peakSidewaysSpeed:F3}m/s height={peakHeight:F3}m");
            Assert.Less(peakYaw, .65f, "A rapid steering reversal must not spin the truck.");
            Assert.Less(peakSidewaysSpeed, 3f, "Truck must retain traction in a fast turn.");
            Assert.Less(peakHeight, .6f, "Truck must stay grounded.");
            Assert.Less(Mathf.Abs(truck.Body.angularVelocity.y), .12f, "Releasing steering should settle the turn.");
            Assert.Greater(truck.transform.position.z - TestOrigin.z, 30, "Stability must not come from stopping the vehicle.");
        }

        [UnityTest]
        public IEnumerator SteeringRespondsImmediatelyAtHighSpeed()
        {
            truck.Body.linearVelocity = Vector3.forward * 18;
            truck.Steering = 1;
            yield return new WaitForFixedUpdate();
            Assert.Greater(truck.Body.angularVelocity.y, .4f, "Fast steering must not feel delayed.");
            truck.Steering = -1;
            yield return new WaitForFixedUpdate();
            Assert.Less(truck.Body.angularVelocity.y, -.4f);
        }

        [UnityTest]
        public IEnumerator RoadEdgesAndImpactsCannotLaunchTheTruck()
        {
            world.Box("Raised road", new Vector3(0, 0, 20), new Vector3(15, .1f, 40), world.Metal, true)
                .AddComponent<DriveableSurface>();
            world.Box("Obstacle", new Vector3(0, 1.5f, 30), new Vector3(50, 3, 2), world.Metal, true);
            yield return null;
            truck.Body.linearVelocity = Vector3.forward * 18;
            truck.Throttle = 1;
            for (int i = 0; i < 180; i++)
            {
                truck.Steering = i < 35 ? .8f : i < 70 ? -.8f : 0;
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(4, truck.GroundedWheelCount);
                Assert.AreEqual(0, truck.Body.linearVelocity.y, .001f);
                Assert.LessOrEqual(truck.Body.position.y, .16f, $"position={truck.Body.position} rotation={truck.Body.rotation.eulerAngles} velocity={truck.Body.linearVelocity} ride={balance.handling.rideHeight} constraints={truck.Body.constraints}");
            }
            Assert.Less(truck.Body.position.z - TestOrigin.z, 29, "The truck must still collide with obstacles.");
        }

        [UnityTest]
        public IEnumerator WheelMeshesStayOnTheGroundWhenTurning()
        {
            truck.Body.linearVelocity = Vector3.forward * 18;
            truck.Steering = 1;
            truck.Throttle = .8f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                int wheels = 0;
                foreach (Transform part in truck.GetComponentsInChildren<Transform>())
                {
                    if (part.name != "Rubber wheel") continue;
                    Assert.AreEqual(-.05f, part.position.y - .58f, .015f, "Visible wheel must touch terrain.");
                    wheels++;
                }
                Assert.AreEqual(4, wheels);
            }
        }

        [UnityTest]
        public IEnumerator LeavingRoadSlowsTruckAndReturningRestoresSpeed()
        {
            var surface = world.GetComponentInChildren<DriveableSurface>();
            truck.Throttle = 1;
            truck.Body.linearVelocity = Vector3.forward * balance.maxSpeed;
            surface.IsRoad = false;
            for (int i = 0; i < 200; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(balance.maxSpeed * balance.handling.offRoadSpeedMultiplier, truck.Speed, .1f);
            surface.IsRoad = true;
            for (int i = 0; i < 200; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(balance.maxSpeed, truck.Speed, .1f);
        }

        [UnityTest]
        public IEnumerator TreeStopsTruckAndDamagesIt()
        {
            WorldView.Shape("Tree", PrimitiveType.Cylinder, world.transform,
                new Vector3(0, 5, 12), new Vector3(.45f, 5, .45f), world.Metal, true);
            float damage = 0;
            truck.CollisionDamage = amount => damage += amount;
            truck.Body.linearVelocity = Vector3.forward * 18;
            truck.Throttle = 1;
            for (int i = 0; i < 100; i++) yield return new WaitForFixedUpdate();
            Assert.Greater(damage, 3);
            Assert.Less(truck.Body.position.z - TestOrigin.z, 10);
            Assert.AreEqual(0, truck.Body.linearVelocity.y, .001f);
        }

        [UnityTest]
        public IEnumerator SmallRockCausesLimitedDamageWithoutBounce()
        {
            var rock = WorldView.Shape("Rock", PrimitiveType.Sphere, world.transform,
                new Vector3(0, .4f, 12), new Vector3(2, 1, 1.4f), world.Metal, true);
            rock.AddComponent<RockObstacle>();
            float damage = 0;
            int impacts = 0;
            truck.CollisionDamage = amount => { damage += amount; impacts++; };
            truck.Body.linearVelocity = Vector3.forward * 18;
            truck.Throttle = 1;
            for (int i = 0; i < 100; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(0, truck.Body.linearVelocity.y, .001f);
                Assert.GreaterOrEqual(truck.Body.linearVelocity.z, -.01f);
            }
            Assert.AreEqual(1, impacts, "Holding throttle against the rock must not repeatedly damage the truck.");
            Assert.AreEqual(balance.handling.rockImpactDamage, damage, .01f);
            Assert.Less(truck.Body.position.z - TestOrigin.z, 10);
        }

        [UnityTest]
        public IEnumerator LowSpeedTurnStillAllowsJunctionManoeuvres()
        {
            truck.Body.linearVelocity = Vector3.forward * 4;
            truck.Throttle = .15f;
            truck.Steering = 1;
            for (int i = 0; i < 150; i++) yield return new WaitForFixedUpdate();
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(0, truck.transform.eulerAngles.y)), 45);
            Assert.Greater(truck.transform.position.x - TestOrigin.x, 2);
        }
    }
}
