using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// The Ortaköy map was removed (Dec 2026). This stub keeps the few old call sites compiling: the player is never
    /// inside it, so every Ortaköy branch in the game is dead code that falls back to Vice City.
    /// </summary>
    public class OrtakoyMap : MonoBehaviour
    {
        public static OrtakoyMap I;
        public static readonly Vector3 Offset = Vector3.zero;
        public static bool PlayerInside { get { return false; } }
        public static bool GameMode;
        public static Vector3 SpawnPoint { get { return Vector3.zero; } }
        public static void Activate(bool toSpawn) { }
        public float Height(float x, float z) { return 0f; }
        public float WorldHeight(Vector3 w) { return 0f; }
        public bool FindRoute(Vector3 from, Vector3 to, List<Vector3> outPts) { return false; }
        public bool TryPedSpawn(Vector3 around, System.Random rng, out Vector3 pos) { pos = around; return false; }
        public Vector3 PedTarget(Vector3 from, System.Random rng, float y) { return from; }
    }
}
