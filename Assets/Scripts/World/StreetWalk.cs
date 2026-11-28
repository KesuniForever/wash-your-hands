using System.Collections;
using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// People on the street never pop in or out in plain view (Khelda, 7 and 10 Nov 2026). They
    /// appear somewhere Bauica cannot see, walk in along the terrace, step up to their spot and
    /// turn to the counter. Shared by the customers and the scripted visitors (the Day 2
    /// pickup customer, the family on the last night).
    /// </summary>
    public static class StreetWalk
    {
        /// <summary>Walking pace on the terrace, in metres per second.</summary>
        public const float DefaultSpeed = 1.2f;

        /// <summary>How fast a walker turns, in degrees per second.</summary>
        public const float TurnDegreesPerSecond = 360f;

        /// <summary>Spacing of the out-of-sight search along the lane, in metres.</summary>
        private const float SearchStep = 0.5f;

        /// <summary>
        /// Walks <paramref name="who"/> in to <paramref name="home"/>. The walk starts on the lane
        /// (<paramref name="home"/> + <paramref name="laneOffset"/>), on the side named by
        /// <paramref name="from"/>, at the first distance from <paramref name="minDistance"/> up to
        /// <paramref name="maxDistance"/> where the viewer cannot see the spot. It goes along the
        /// lane, steps up to the spot and ends facing <paramref name="homeRotation"/>. Colliders are
        /// off while walking, so the walker cannot be clicked or block Bauica on the way.
        /// </summary>
        public static IEnumerator WalkIn(Transform who, Vector3 home, Quaternion homeRotation, Vector3 from,
            Vector3 laneOffset, float speed, float minDistance, float maxDistance, Camera viewer)
        {
            SetColliders(who, false);

            Vector3 side = new Vector3(from.x, 0f, from.z);
            side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.left;
            Vector3 lane = home + new Vector3(laneOffset.x, 0f, laneOffset.z);
            float distance = Mathf.Max(minDistance, maxDistance);
            for (float d = minDistance; d <= maxDistance; d += SearchStep)
            {
                if (!Seen(lane + side * d, viewer)) { distance = d; break; }
            }

            Vector3 start = lane + side * distance;
            who.SetPositionAndRotation(start, Quaternion.LookRotation(-side, Vector3.up));
            yield return WalkTo(who, lane, speed, home.y);
            yield return WalkTo(who, home, speed, home.y);
            who.position = home;
            yield return TurnTo(who, homeRotation);

            SetColliders(who, true);
        }

        /// <summary>
        /// Walks <paramref name="who"/> in a straight line to <paramref name="target"/> on the
        /// ground plane at height <paramref name="baseY"/>, turning on the way. The steps are the
        /// body's <see cref="WalkCycle"/>, which sees it move.
        /// </summary>
        public static IEnumerator WalkTo(Transform who, Vector3 target, float speed, float baseY)
        {
            Vector3 goal = new Vector3(target.x, baseY, target.z);
            Vector3 flat = new Vector3(who.position.x, baseY, who.position.z);
            while ((goal - flat).sqrMagnitude > 0.0001f)
            {
                Vector3 direction = goal - flat;
                Quaternion facing = Quaternion.LookRotation(direction.normalized, Vector3.up);
                who.rotation = Quaternion.RotateTowards(who.rotation, facing, TurnDegreesPerSecond * Time.deltaTime);

                float step = Mathf.Max(0.01f, speed) * Time.deltaTime;
                flat = Vector3.MoveTowards(flat, goal, step);
                // No bob: the body's WalkCycle takes the steps (Khelda #5, 27 Nov 2026: "jangan ada yang jumping").
                who.position = flat;
                yield return null;
            }

            who.position = goal;
        }

        /// <summary>Turns <paramref name="who"/> in place until it faces <paramref name="goal"/>.</summary>
        public static IEnumerator TurnTo(Transform who, Quaternion goal)
        {
            while (Quaternion.Angle(who.rotation, goal) > 0.5f)
            {
                who.rotation = Quaternion.RotateTowards(who.rotation, goal, TurnDegreesPerSecond * Time.deltaTime);
                yield return null;
            }

            who.rotation = goal;
        }

        /// <summary>
        /// True when <paramref name="point"/> is on the viewer's screen and nothing visible stands
        /// in between. Only things you can see hide a walker (walls, the pillar, shutters);
        /// invisible area boundaries do not count. With no viewer, nothing is seen.
        /// </summary>
        public static bool Seen(Vector3 point, Camera viewer)
        {
            if (viewer == null) viewer = Camera.main;
            if (viewer == null) return false;

            Vector3 viewport = viewer.WorldToViewportPoint(point);
            if (viewport.z <= 0f || viewport.x < -0.05f || viewport.x > 1.05f || viewport.y < -0.05f || viewport.y > 1.05f)
            {
                return false;
            }

            Vector3 eye = viewer.transform.position;
            Vector3 toTarget = point - eye;
            float length = toTarget.magnitude - 0.3f;
            if (length <= 0f) return true;

            foreach (RaycastHit hit in Physics.RaycastAll(eye, toTarget.normalized, length, ~0, QueryTriggerInteraction.Ignore))
            {
                Renderer r = hit.collider.GetComponent<Renderer>();
                if (r != null && r.enabled) return false;
            }

            return true;
        }

        private static void SetColliders(Transform who, bool enabled)
        {
            foreach (Collider c in who.GetComponentsInChildren<Collider>(true)) c.enabled = enabled;
        }
    }
}
