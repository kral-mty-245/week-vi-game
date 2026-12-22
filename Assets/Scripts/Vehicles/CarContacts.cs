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

        public static void AddGround(Collider c)
        {
            ground.Add(c.GetEntityId());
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
                if (!ground.Contains(p.colliderEntityId) && !ground.Contains(p.otherColliderEntityId)) continue;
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
