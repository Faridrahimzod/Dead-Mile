using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadMile
{
    [Serializable] public struct RoadEdge { public int a, b; public RoadEdge(int from, int to) { a = from; b = to; } }
    public sealed class RoadGraph
    {
        public const int Width = 5;
        public const float Spacing = 240;
        public readonly List<Vector3> nodes = new List<Vector3>();
        public readonly List<RoadEdge> edges = new List<RoadEdge>();
        public readonly List<int> supplies = new List<int>();
        public int Goal => nodes.Count - 1;
        public RoadGraph(int seed)
        {
            var random = new System.Random(seed);
            for (int z = 0; z < Width; z++) for (int x = 0; x < Width; x++) nodes.Add(new Vector3(x * Spacing, 0, z * Spacing));
            var candidates = new List<RoadEdge>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (i % Width < Width - 1) candidates.Add(new RoadEdge(i, i + 1));
                if (i / Width < Width - 1) candidates.Add(new RoadEdge(i, i + Width));
            }
            for (int i = candidates.Count - 1; i > 0; i--) { int j = random.Next(i + 1); var e = candidates[i]; candidates[i] = candidates[j]; candidates[j] = e; }
            var groups = new int[nodes.Count]; for (int i = 0; i < groups.Length; i++) groups[i] = i;
            foreach (var edge in candidates)
            {
                int a = groups[edge.a], b = groups[edge.b];
                if (a != b || random.NextDouble() < .28)
                {
                    edges.Add(edge);
                    if (a != b) for (int i = 0; i < groups.Length; i++) if (groups[i] == b) groups[i] = a;
                }
            }
            for (int i = 0; i < 6; i++) { int n; do { n = random.Next(1, Goal); } while (supplies.Contains(n)); supplies.Add(n); }
        }
        public List<int> Path(int from, int to)
        {
            var queue = new Queue<int>(); var previous = new Dictionary<int, int> { [from] = -1 }; queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int n = queue.Dequeue(); if (n == to) break;
                foreach (var e in edges)
                {
                    int next = e.a == n ? e.b : e.b == n ? e.a : -1;
                    if (next >= 0 && !previous.ContainsKey(next)) { previous[next] = n; queue.Enqueue(next); }
                }
            }
            var path = new List<int>(); if (!previous.ContainsKey(to)) return path;
            for (int n = to; n != -1; n = previous[n]) path.Add(n);
            path.Reverse(); return path;
        }
        public static string Sector(int node) => ((char)('A' + node % Width)).ToString() + (node / Width + 1);
    }

    public sealed class TruckPath
    {
        public readonly List<Vector3> points = new List<Vector3>();
        public int FirstIndex { get; private set; }
        public int LastIndex => FirstIndex + points.Count - 1;
        public Vector3 Get(int index) => points[Mathf.Clamp(index - FirstIndex, 0, points.Count - 1)];
        public void Record(Vector3 p)
        {
            p.y = 0;
            if (points.Count == 0 || Vector3.Distance(points[points.Count - 1], p) >= 2) points.Add(p);
        }
        public void Trim(int oldestNeeded)
        {
            int remove = Mathf.Clamp(oldestNeeded - FirstIndex, 0, Math.Max(0, points.Count - 300));
            if (remove == 0) return;
            points.RemoveRange(0, remove); FirstIndex += remove;
        }
    }
}
