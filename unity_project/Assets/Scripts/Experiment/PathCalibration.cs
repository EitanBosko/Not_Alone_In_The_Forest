using UnityEngine;

namespace NotAlone
{
    /// <summary>
    /// The real start and end marks, touched with a controller. Kept in tracking space, so it stays
    /// valid when the XR Origin is moved.
    /// </summary>
    public class PathCalibration
    {
        // Controller placement is accurate to a few centimetres
        const float Tolerance = 0.05f;

        readonly Vector3 start, end;

        public PathCalibration(Vector3 start, Vector3 end)
        {
            this.start = start;
            this.end = end;
        }

        /// <summary>Horizontal distance between the two marks, metres.</summary>
        public float Distance => Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));

        public bool HasRoomFor(float pathLength) => Distance >= pathLength - Tolerance;

        /// <summary>Puts the start mark at the world origin with the end mark towards +Z. The height is not changed.</summary>
        /// <param name="space">The transform that tracking positions are relative to, inside the origin.</param>
        public void Apply(Transform origin, Transform space)
        {
            var from = space.TransformPoint(start);
            var direction = Vector3.ProjectOnPlane(space.TransformPoint(end) - from, Vector3.up);
            origin.RotateAround(from, Vector3.up, Vector3.SignedAngle(direction, Vector3.forward, Vector3.up));
            origin.position -= new Vector3(from.x, 0f, from.z);
        }
    }
}
