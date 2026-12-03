using UnityEngine;

namespace DeadMile
{
    public sealed class TruckController : MonoBehaviour
    {
        public Rigidbody Body { get; private set; }
        public Transform Gun { get; private set; }
        public Transform Muzzle { get; private set; }
        public bool Authority;
        public float Throttle, Steering; public bool Brake;
        public Vector3 RemotePosition; public Quaternion RemoteRotation = Quaternion.identity;
        public float Speed => Body.linearVelocity.magnitude;
        public float RemoteSpeed;
        public System.Action<float> CollisionDamage;
        const float Wheelbase = 4.1f;
        const float WheelRadius = .58f;
        float steeringAngle, wheelSpin, supportPlaneHeight, nextImpactTime;
        public int GroundedWheelCount { get; private set; }
        readonly Vector3[] wheelAnchors = new Vector3[4];
        readonly RaycastHit[] groundHits = new RaycastHit[32];
        GameBalance balance;
        readonly Transform[] wheelModels=new Transform[4];
        public readonly Vector3[] SeatPositions = {new Vector3(-.6f,2.6f,.65f),new Vector3(.6f,2.6f,.65f),new Vector3(0,3,-2.1f)};
        public void Build(WorldView world,GameBalance config,bool authority)
        {
            balance=config; Authority=authority;
            Physics.SyncTransforms();
            if (GroundHeight(transform.position, out supportPlaneHeight))
                transform.position = new Vector3(transform.position.x,
                    supportPlaneHeight + config.handling.rideHeight, transform.position.z);
            Body=gameObject.AddComponent<Rigidbody>(); Body.mass=3500; Body.centerOfMass = Vector3.zero;
            Body.useGravity = false;
            Body.interpolation=RigidbodyInterpolation.Interpolate; Body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            Body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            Body.isKinematic=!authority;
            var undercarriage = gameObject.AddComponent<BoxCollider>();
            undercarriage.center = new Vector3(0, .55f, 0);
            undercarriage.size = new Vector3(2.4f, .5f, 6.4f);
            world.Box("Chassis",new Vector3(0,.95f,0),new Vector3(2.5f,.5f,6.5f),world.Dark,true,transform);
            world.Box("Cab floor",new Vector3(0,1.4f,1.5f),new Vector3(2.5f,.35f,2.8f),world.Metal,true,transform);
            world.Box("Hood",new Vector3(0,1.65f,2.7f),new Vector3(2.45f,.5f,1.2f),world.Metal,true,transform);
            world.Box("Dashboard",new Vector3(0,1.98f,1.95f),new Vector3(2.4f,.35f,.45f),world.Dark,false,transform);
            world.Box("Roof",new Vector3(0,3.15f,1.2f),new Vector3(2.6f,.16f,2.6f),world.Metal,false,transform);
            foreach(float side in new[]{-1.22f,1.22f})
            {
                world.Box("Windshield pillar",new Vector3(side,2.5f,2.1f),new Vector3(.12f,1.3f,.12f),world.Metal,false,transform);
                world.Box("Cab door",new Vector3(side,1.75f,1),new Vector3(.15f,.75f,2.6f),world.Metal,false,transform);
                world.Box("Bed wall",new Vector3(side,1.8f,-1.7f),new Vector3(.15f,.6f,3),world.Metal,false,transform);
            }
            world.Box("Bed floor",new Vector3(0,1.35f,-1.7f),new Vector3(2.5f,.2f,3.4f),world.Rust,false,transform);
            world.Box("Radio",new Vector3(.7f,2.25f,1.85f),new Vector3(.5f,.25f,.2f),world.Rust,false,transform);
            for(int i=0;i<4;i++)
            {
                Vector3 p=new Vector3(i%2==0?-1.16f:1.16f,.65f,i<2?2:-2.1f);
                wheelAnchors[i] = p;
                wheelModels[i]=WorldView.Shape("Rubber wheel",PrimitiveType.Cylinder,transform,p,new Vector3(1.16f,.2f,1.16f),world.Dark).transform;
            }
            for(int i=0;i<24;i++)
            {
                float a=i*Mathf.PI*2/24;
                world.Box("Steering rim",new Vector3(-.65f+Mathf.Cos(a)*.28f,2.18f+Mathf.Sin(a)*.28f,1.6f),new Vector3(.06f,.06f,.05f),world.Dark,false,transform);
            }
            Gun=new GameObject("Rear turret").transform;Gun.SetParent(transform,false);Gun.localPosition=new Vector3(0,2.55f,-2.35f);Gun.localRotation=Quaternion.Euler(0,180,0);
            world.Box("Receiver",new Vector3(0,0,.2f),new Vector3(.24f,.25f,.65f),world.Dark,false,Gun);
            world.Box("Barrel",new Vector3(0,0,.85f),new Vector3(.09f,.09f,.9f),world.Dark,false,Gun);
            Muzzle=new GameObject("Muzzle").transform;Muzzle.SetParent(Gun,false);Muzzle.localPosition=new Vector3(0,0,1.35f);
            // Rotation locks operate in inertia space; keep it aligned with the truck.
            Body.inertiaTensorRotation = Quaternion.identity;
            RemotePosition=transform.position;
        }
        void FixedUpdate()
        {
            if (!Authority || balance == null) return;
            float dt = Time.fixedDeltaTime;
            var handling = balance.handling;
            float forwardSpeed = Vector3.Dot(Body.linearVelocity, transform.forward);
            float sidewaysSpeed = Vector3.Dot(Body.linearVelocity, transform.right);
            float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / balance.maxSpeed);

            // Immediate steering input, with a modest speed-dependent lock.
            steeringAngle = Mathf.Clamp(Steering, -1, 1) *
                Mathf.Lerp(handling.maxSteerAngle, handling.highSpeedSteerAngle, speedRatio);
            float yaw = forwardSpeed * Mathf.Tan(steeringAngle * Mathf.Deg2Rad) / Wheelbase;
            float yawLimit = handling.maxYawDegreesPerSecond * Mathf.Deg2Rad;
            yaw = Mathf.Clamp(yaw, -yawLimit, yawLimit);

            float throttle = Mathf.Clamp(Throttle, -1, 1);
            float terrainSpeed = OnRoad() ? 1 : handling.offRoadSpeedMultiplier;
            float targetSpeed = throttle * balance.maxSpeed * terrainSpeed * (throttle < 0 ? .4f : 1);
            float torque = Brake ? balance.brakeTorque : Mathf.Abs(throttle) > .05f ? balance.motorTorque : 180;
            float acceleration = torque * 4 / (Body.mass * WheelRadius);
            forwardSpeed = Mathf.MoveTowards(forwardSpeed, Brake ? 0 : targetSpeed, acceleration * dt);
            sidewaysSpeed *= Mathf.Exp(-handling.lateralGrip * dt);
            Vector3 velocity = transform.forward * forwardSpeed + transform.right * sidewaysSpeed;

            ConstrainMotionToObstacles(ref velocity, dt);
            Quaternion nextRotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg * dt, 0) * Body.rotation;
            Vector3 nextPosition = Body.position + velocity * dt;
            if (!FindSupport(nextPosition, nextRotation, out float nextHeight) ||
                Mathf.Abs(nextHeight - supportPlaneHeight) > .2f)
            {
                // A missing road/terrain surface is a boundary, never a launch ramp.
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
                return;
            }
            // The current map is flat, with small asphalt/terrain steps.
            // Keep the chassis on its fixed ride plane; wheels absorb those steps.
            // Vertical impulses and ramps therefore cannot launch the truck.
            Body.linearVelocity = new Vector3(velocity.x, 0, velocity.z);
            Body.angularVelocity = Vector3.up * yaw;
        }

        void ConstrainMotionToObstacles(ref Vector3 velocity, float dt)
        {
            float speed = velocity.magnitude;
            if (speed < .01f) return;
            const float clearance = .04f;
            float distance = speed * dt;
            Collider obstacle = null;
            foreach (var hit in Body.SweepTestAll(velocity / speed, distance + clearance, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponent<DriveableSurface>() != null) continue;
                if (Vector3.Dot(hit.normal, velocity) >= 0) continue;
                float allowedDistance = Mathf.Max(0, hit.distance - clearance);
                if (allowedDistance >= distance) continue;
                distance = allowedDistance;
                obstacle = hit.collider;
            }
            if (obstacle == null) return;
            ApplyImpact(speed, obstacle);
            velocity = Vector3.ClampMagnitude(velocity, distance / dt);
        }

        bool FindSupport(Vector3 position, Quaternion rotation, out float height)
        {
            height = 0;
            int count = 0;
            foreach (Vector3 anchor in wheelAnchors)
            {
                if (!GroundHeight(position + rotation * anchor, out float wheelHeight)) continue;
                height += wheelHeight;
                count++;
            }
            GroundedWheelCount = count;
            if (count > 0) height /= count;
            return count == 4;
        }

        bool OnRoad()
        {
            foreach (Vector3 anchor in wheelAnchors)
            {
                if (!GroundHeight(transform.TransformPoint(anchor), out _, out bool road) || !road)
                    return false;
            }
            return true;
        }

        bool GroundHeight(Vector3 point, out float height) => GroundHeight(point, out height, out _);

        bool GroundHeight(Vector3 point, out float height, out bool road)
        {
            road = false;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 3, Vector3.down,
                groundHits, 6, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            height = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                var surface = hit.collider.GetComponent<DriveableSurface>();
                if (hit.normal.y < .8f || surface == null || hit.point.y <= height) continue;
                height = hit.point.y;
                road = surface.IsRoad;
            }
            return !float.IsNegativeInfinity(height);
        }

        void Update()
        {
            if(Body==null)return;
            if(!Authority)
            {
                transform.position=Vector3.Lerp(transform.position,RemotePosition,1-Mathf.Exp(-18*Time.deltaTime));
                transform.rotation=Quaternion.Slerp(transform.rotation,RemoteRotation,1-Mathf.Exp(-18*Time.deltaTime));
            }
            if (!Authority)
            {
                float speedRatio = Mathf.Clamp01(RemoteSpeed / balance.maxSpeed);
                steeringAngle = Mathf.Clamp(Steering, -1, 1) * Mathf.Lerp(
                    balance.handling.maxSteerAngle, balance.handling.highSpeedSteerAngle, speedRatio);
            }
            float visualSpeed = Authority ? Vector3.Dot(Body.linearVelocity, transform.forward) : RemoteSpeed;
            wheelSpin = (wheelSpin + visualSpeed / WheelRadius * Mathf.Rad2Deg * Time.deltaTime) % 360;
            for (int i = 0; i < 4; i++)
            {
                Vector3 position = transform.TransformPoint(wheelAnchors[i]);
                if (GroundHeight(position, out float height)) position.y = height + WheelRadius;
                Quaternion rotation = transform.rotation * Quaternion.Euler(0, i < 2 ? steeringAngle : 0, 0) *
                    Quaternion.Euler(wheelSpin, 0, 0) * Quaternion.Euler(0, 0, 90);
                wheelModels[i].SetPositionAndRotation(position, rotation);
            }
        }

        void ApplyImpact(float speed, Collider obstacle)
        {
            if (speed <= 3 || Time.time < nextImpactTime) return;
            nextImpactTime = Time.time + .25f;
            float damage = (speed - 3) * 1.7f;
            if (obstacle.GetComponent<RockObstacle>() != null)
                damage = Mathf.Min(damage, balance.handling.rockImpactDamage);
            CollisionDamage?.Invoke(damage);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (Authority) ApplyImpact(hit.relativeVelocity.magnitude, hit.collider);
        }
    }
}
