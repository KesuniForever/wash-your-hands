using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Where a cutscene body's hand belongs (a scooter grip, the counter top, the side of a helmet),
    /// read by <see cref="HandReach"/>. The transform's position is the middle of the palm, its
    /// forward the way the fingers point, its up the back of the hand (the palm faces down it).
    /// </summary>
    public sealed class HandGoal : MonoBehaviour
    {
        /// <summary>A point the palm goes to, or a flat surface the palm rests on where the take put it.</summary>
        public enum Kind { Point, Surface }

        [Tooltip("Point: the palm goes to this transform. Surface: the palm drops (or rises) onto this transform's plane where the take's hand already is, fingers flat.")]
        public Kind Shape = Kind.Point;

        [Range(0f, 1f), Tooltip("Finger bend: 0 straight and flat, 1 closed round a bar.")]
        public float Curl = 0.7f;

        [Tooltip("How far the wrist sits above the palm's point along this transform's up (hand thickness, bar radius), m.")]
        public float Lift = 0.03f;

        [Min(0f), Tooltip("The take's hand within this distance of the goal: the hand holds it fully (m).")]
        public float HoldWithin = 0.35f;

        [Min(0f), Tooltip("The take's hand beyond this distance: the hand is the take's own again (it left on purpose: the watch, the visor), m.")]
        public float LetGoBeyond = 0.55f;

        [Tooltip("Surface only: half its size along this transform's right (x) and forward (y), m. The palm stays inside.")]
        public Vector2 HalfSize = new Vector2(1f, 0.2f);
    }
}
