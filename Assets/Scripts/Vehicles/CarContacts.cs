using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Ortaköy's ground is made of many thin meshes lying on each other. A car that slides over their edges must not "hit" them:
    /// sideways contacts with the ground are dropped before the physics engine answers them. The height is kept by Vehicle.FollowGround.
    /// </summary>
    public static class CarContacts
    {
        static readonly bool QaOld = System.Environment.CommandLine.Contains("-vcOldGround");   // QA: contacts as they were before 370
        static readonly HashSet<EntityId> ground = new HashSet<EntityId>();
        static bool hooked;

        // 7.9: kerbs and pavement edges anywhere: what a wheel touches lower than this above the bottom of the car is driven over, never bumped into
        public const float Step = 0.33f;
        public class Base { public float y; }
        static readonly Dictionary<EntityId, Base> cars = new Dictionary<EntityId, Base>();
        public static Base AddCar(Collider[] own) { Base b = new Base { y = -9999f }; foreach (Collider c in own) cars[c.GetEntityId()] = b; Hook(); return b; }
        public static void RemoveCar(Base b) { if (b == null) return; List<EntityId> gone = new List<EntityId>(); foreach (KeyValuePair<EntityId, Base> k in cars) if (k.Value == b) gone.Add(k.Key); foreach (EntityId i in gone) cars.Remove(i); }

        public static void AddGround(Collider c)
        {
            ground.Add(c.GetEntityId()); Hook();
        }
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            Physics.ContactModifyEvent += Modify; Physics.ContactModifyEventCCD += Modify;
        }
        public static bool IsGround(Collider c) { return c != null && ground.Contains(c.GetEntityId()); }

        // runs on the physics threads: only reads the set, which is filled before any car drives here
        static void Modify(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                ModifiableContactPair p = pairs[i];
                if (!ground.Contains(p.colliderEntityId) && !ground.Contains(p.otherColliderEntityId))
                {
                    if (QaOld) continue;
                    Base a, b; bool ca = cars.TryGetValue(p.colliderEntityId, out a), cb = cars.TryGetValue(p.otherColliderEntityId, out b);
                    if (ca == cb) continue;                                                                       // two cars, or no car at all
                    if ((ca ? p.otherBodyEntityId : p.bodyEntityId) != EntityId.None) continue;                    // things that move are really hit
                    float low = (ca ? a : b).y; if (low < -9000f) continue; low += Step;
                    for (int k = 0; k < p.contactCount; k++)
                    {
                        if (p.GetPoint(k).y > low) continue;
                        float y = p.GetNormal(k).y; if (Mathf.Abs(y) < 0.45f) p.IgnoreContact(k); else p.SetNormal(k, y > 0f ? Vector3.up : Vector3.down);
                    }
                    continue;
                }
                for (int k = 0; k < p.contactCount; k++) 
                {
                    float y = p.GetNormal(k).y;
                    if (Mathf.Abs(y) < 0.8f) p.IgnoreContact(k);
                    else if (!QaOld) p.SetNormal(k, y > 0f ? Vector3.up : Vector3.down);      // the seam of two road pieces or a kerb gives a tilted push that brakes the car: ground only ever carries
                }
            }
        }
    }
}
