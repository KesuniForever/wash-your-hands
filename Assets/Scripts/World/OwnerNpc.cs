using System.Collections;
using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// The owner during his Night 1 visit (greybox stand-in): he comes in through the back door
    /// with his own key, stands by the shelf to check stock, can turn to glance at Bauica, and
    /// leaves the way he came (concept document, Night 1 and "Kecurigaan owner", trigger 1).
    /// He never appears out of nowhere: he waits outside the closed back door, the door swings
    /// open, he steps in and it shuts behind him; leaving runs the same way backwards
    /// (Khelda, 10 Nov 2026). Moves along waypoints; no navigation mesh needed for one route.
    /// </summary>
    public sealed class OwnerNpc : MonoBehaviour
    {
        [SerializeField, Tooltip("From outside the back door to where he stands, in order.")]
        private Transform[] _route = new Transform[0];
        [SerializeField, Tooltip("What he looks at while checking stock.")]
        private Transform _checkTarget;
        [SerializeField] private Transform _player;
        [SerializeField, Min(0.1f)] private float _walkSpeed = 1.3f;
        [SerializeField, Min(30f)] private float _turnDegreesPerSecond = 220f;

        [Header("Back door")]
        [SerializeField, Tooltip("The door between the first and second waypoint. Empty: no door.")]
        private HingedDoor _door;
        [SerializeField, Min(1), Tooltip("Waypoint where he is clear of the door's swing: it shuts once he gets here, and opens here on the way out.")]
        private int _doorClearIndex = 2;
        [SerializeField, Min(0.1f), Tooltip("Longest wait for the door to finish swinging.")]
        private float _doorWaitSeconds = 3f;

        /// <summary>
        /// Opens the back door from outside, walks in to his stand point, shuts the door behind
        /// him once clear of it, then faces the shelf.
        /// </summary>
        public IEnumerator WalkIn()
        {
            gameObject.SetActive(true);
            if (_door != null) _door.CloseNow();
            if (_route.Length > 0) transform.position = _route[0].position;
            if (_route.Length > 1) transform.rotation = Facing(_route[1].position);

            if (_door != null)
            {
                _door.SetOpen(true);
                yield return WaitForDoor();
            }

            for (int i = 1; i < _route.Length; i++)
            {
                yield return MoveTo(_route[i].position);
                if (_door != null && i == Mathf.Min(_doorClearIndex, _route.Length - 1)) _door.SetOpen(false);
            }

            if (_checkTarget != null) yield return TurnTo(_checkTarget.position);
        }

        /// <summary>Puts him at his stand point by the shelf, facing it (Day 2: he is already in).</summary>
        public void StandAtPost()
        {
            gameObject.SetActive(true);
            if (_door != null) _door.CloseNow();
            if (_route.Length > 0) transform.position = _route[_route.Length - 1].position;
            if (_checkTarget != null) transform.rotation = Facing(_checkTarget.position);
        }

        /// <summary>Turns to face <paramref name="point"/> (cutscenes).</summary>
        public IEnumerator TurnToward(Vector3 point) => TurnTo(point);

        /// <summary>Turns to look at Bauica and holds the look.</summary>
        public IEnumerator Glance(float holdSeconds)
        {
            if (_player != null) yield return TurnTo(_player.position);
            yield return new WaitForSeconds(holdSeconds);
        }

        /// <summary>
        /// Walks back to the back door, opens it while still clear of its swing, steps out, shuts
        /// it, and only then disappears (behind the closed door).
        /// </summary>
        public IEnumerator WalkOut()
        {
            int clear = Mathf.Min(_doorClearIndex, _route.Length - 1);
            for (int i = _route.Length - 2; i >= 0; i--)
            {
                if (_door != null && i == clear - 1)
                {
                    _door.SetOpen(true);
                    yield return WaitForDoor();
                }

                yield return MoveTo(_route[i].position);
            }

            if (_door != null)
            {
                _door.SetOpen(false);
                yield return WaitForDoor();
            }

            gameObject.SetActive(false);
        }

        private IEnumerator WaitForDoor()
        {
            for (float t = 0f; t < _doorWaitSeconds && !_door.Settled; t += Time.deltaTime) yield return null;
        }

        private Quaternion Facing(Vector3 point)
        {
            Vector3 dir = point - transform.position;
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : transform.rotation;
        }

        private IEnumerator MoveTo(Vector3 target)
        {
            target.y = transform.position.y;
            yield return TurnTo(target);
            while ((transform.position - target).sqrMagnitude > 0.0004f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, _walkSpeed * Time.deltaTime);
                yield return null;
            }
        }

        private IEnumerator TurnTo(Vector3 point)
        {
            Quaternion goal = Facing(point);
            while (Quaternion.Angle(transform.rotation, goal) > 0.5f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, _turnDegreesPerSecond * Time.deltaTime);
                yield return null;
            }
        }
    }
}
