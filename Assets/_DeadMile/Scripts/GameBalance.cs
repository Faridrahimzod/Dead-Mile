using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadMile
{
    public enum Role { None, Driver, Navigator, Gunner }
    public enum MissionPhase { Lobby, Outbound, Returning, Won, Lost, Disconnected }
    public enum SupplyStatus { Available, Used, Destroyed }

    [CreateAssetMenu(menuName = "DEAD MILE/Game balance")]
    public sealed class GameBalance : ScriptableObject
    {
        public Material worldMaterial;
        public GameObject[] zombiePrefabs;
        public TruckHandling handling = new TruckHandling();
        public float maxHealth = 100, maxSpeed = 19.4f, motorTorque = 1500, brakeTorque = 5000;
        public int magazine = 100, reserve = 300, maxEnemies = 15;
        public float fireInterval = .1f, reloadSeconds = 3.5f, supplySeconds = 4;
        public float repairFraction = .5f, grenadeHealthFraction = .5f, grenadeRecovery = 20;
        public float radioInterval = 150, interferenceChance = .1f, returnIntensity = 1.15f;
        public float[] zombieSpeed = { 10.55f, 14.44f, 18.05f };
        public int[] zombieHits = { 1, 2, 5 };
        public float[] zombieDamage = { 1, 2, 4 };
    }

    [Serializable]
    public sealed class TruckHandling
    {
        [Range(15, 40)] public float maxSteerAngle = 32;
        [Range(5, 25)] public float highSpeedSteerAngle = 14;
        [Range(15, 60)] public float maxYawDegreesPerSecond = 35;
        [Min(1)] public float lateralGrip = 8;
        [Range(.2f, 1)] public float offRoadSpeedMultiplier = .55f;
        [Min(0)] public float rockImpactDamage = 3;
        [Range(.05f, .3f)] public float rideHeight = .1f;
    }

    // Shared, deterministic mission rules. Only the host mutates this state.
    [Serializable]
    public sealed class MissionState
    {
        public MissionPhase phase = MissionPhase.Lobby;
        public float health, elapsed, reloadRemaining;
        public int rounds, reserve, kills, shotSequence, grenadeSequence;
        public bool grenade = true, repaired;
        public MissionState(GameBalance config) { health = config.maxHealth; rounds = config.magazine; reserve = config.reserve; }
        public bool Active => phase == MissionPhase.Outbound || phase == MissionPhase.Returning;
        public void Damage(float amount)
        {
            if (!Active || float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0) return;
            health = Mathf.Max(0, health - amount);
            if (health <= 0) phase = MissionPhase.Lost;
        }
        public bool UseGrenade(GameBalance config)
        {
            if (!Active || !grenade) return false;
            grenade = false; grenadeSequence++;
            health *= 1 - config.grenadeHealthFraction;
            return true;
        }
        public bool CollectCargo(GameBalance config)
        {
            if (phase != MissionPhase.Outbound || repaired) return false;
            health = Mathf.Min(config.maxHealth, health + config.maxHealth * config.repairFraction);
            repaired = true; phase = MissionPhase.Returning; return true;
        }
        public bool ReturnHome()
        {
            if (phase != MissionPhase.Returning || health <= 0) return false;
            phase = MissionPhase.Won; return true;
        }
        public bool Fire(GameBalance config)
        {
            if (!Active || reloadRemaining > 0 || rounds <= 0) return false;
            rounds--; shotSequence++;
            if (rounds == 0 && reserve > 0) reloadRemaining = config.reloadSeconds;
            return true;
        }
        public void Tick(float dt, GameBalance config)
        {
            if (!Active) return;
            elapsed += dt;
            if (reloadRemaining > 0)
            {
                reloadRemaining = Mathf.Max(0, reloadRemaining - dt);
                if (reloadRemaining == 0) { int loaded = Math.Min(config.magazine, reserve); rounds = loaded; reserve -= loaded; }
            }
        }
        public bool Resupply(ref SupplyStatus status, GameBalance config)
        {
            if (!Active || status != SupplyStatus.Available) return false;
            rounds = config.magazine; reserve = config.reserve; reloadRemaining = 0;
            status = SupplyStatus.Used; return true;
        }
    }

    public static class RadioRules
    {
        public static bool HasInterference(System.Random random,bool hasCoordinates,float probability)
            => hasCoordinates && random.NextDouble()<probability;
    }

    public sealed class RoleRoster
    {
        readonly Dictionary<ulong, Role> roles = new Dictionary<ulong, Role>();
        public int Count => roles.Count;
        public IEnumerable<KeyValuePair<ulong, Role>> Entries => roles;
        public bool Add(ulong id) { if (roles.ContainsKey(id)) return true; if (Count >= 3) return false; roles[id] = Role.None; return true; }
        public void Remove(ulong id) => roles.Remove(id);
        public void Clear() => roles.Clear();
        public Role Get(ulong id) => roles.TryGetValue(id, out var role) ? role : Role.None;
        public bool Choose(ulong id, Role role)
        {
            if (!roles.ContainsKey(id) || role < Role.Driver || role > Role.Gunner) return false;
            foreach (var entry in roles) if (entry.Key != id && entry.Value == role) return false;
            roles[id] = role; return true;
        }
        public bool Ready
        {
            get { if (Count != 3) return false; foreach (var r in roles.Values) if (r == Role.None) return false; return true; }
        }
    }
}
