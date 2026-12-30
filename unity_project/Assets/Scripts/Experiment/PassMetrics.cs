using System;
using UnityEngine;

namespace NotAlone
{
    /// <summary>
    /// Accumulates the measures of one pass. Time without head tracking is counted separately
    /// and never affects distances, speed or time near the animal.
    /// </summary>
    public class PassMetrics
    {
        // Longer steps than one frame, so that tracking jitter does not inflate the walked distance
        const float PathStepSeconds = 0.1f;

        public class AnimalResult
        {
            public float minCenter = float.PositiveInfinity;
            public float minSurface = float.PositiveInfinity;
            public float timeAtMinCenter = float.NaN;
            public float timeNear;
        }

        public readonly AnimalResult[] animals;
        public float Duration { get; private set; }
        public float TrackingLostTime { get; private set; }
        public float WalkedDistance => walked + (hasAnchor ? Vector2.Distance(anchor, last) : 0f);
        public float MeanSpeed => TrackedTime > 0f ? WalkedDistance / TrackedTime : 0f;
        float TrackedTime => Duration - TrackingLostTime;

        readonly float nearRadius;
        float walked, sinceAnchor;
        Vector2 anchor, last;
        bool hasAnchor;

        public PassMetrics(int animalCount, float nearRadius)
        {
            this.nearRadius = nearRadius;
            animals = new AnimalResult[animalCount];
            for (int i = 0; i < animalCount; i++) animals[i] = new AnimalResult();
        }

        public void Tick(float deltaTime, Vector3 head, bool tracked, Func<int, Vector2> centerAndSurface)
        {
            Duration += deltaTime;
            if (!tracked)
            {
                TrackingLostTime += deltaTime;
                walked = WalkedDistance;
                hasAnchor = false;
                return;
            }

            var position = new Vector2(head.x, head.z);
            if (!hasAnchor)
            {
                anchor = position;
                hasAnchor = true;
                sinceAnchor = 0f;
            }
            last = position;
            sinceAnchor += deltaTime;
            if (sinceAnchor >= PathStepSeconds)
            {
                walked += Vector2.Distance(anchor, position);
                anchor = position;
                sinceAnchor = 0f;
            }

            for (int i = 0; i < animals.Length; i++)
            {
                var distances = centerAndSurface(i);
                var result = animals[i];
                if (distances.x < result.minCenter)
                {
                    result.minCenter = distances.x;
                    result.timeAtMinCenter = Duration;
                }
                result.minSurface = Mathf.Min(result.minSurface, distances.y);
                if (distances.x <= nearRadius) result.timeNear += deltaTime;
            }
        }
    }

    public static class AnimalDistance
    {
        const int HeightSlices = 5;

        public static float ToCenter(Vector3 head, Vector3 animal) =>
            Vector2.Distance(new Vector2(head.x, head.z), new Vector2(animal.x, animal.z));

        /// <summary>Shortest horizontal distance from the head to any collider of the animal; 0 when above it.</summary>
        public static float ToSurface(Vector3 head, Collider[] colliders)
        {
            float best = float.PositiveInfinity;
            foreach (var collider in colliders)
            {
                var bounds = collider.bounds;
                bool exact = !(collider is MeshCollider mesh) || mesh.convex;
                for (int i = 0; i < HeightSlices; i++)
                {
                    float y = Mathf.Lerp(bounds.min.y, bounds.max.y, (i + 0.5f) / HeightSlices);
                    var probe = new Vector3(head.x, y, head.z);
                    var closest = exact ? collider.ClosestPoint(probe) : bounds.ClosestPoint(probe);
                    best = Mathf.Min(best, ToCenter(head, closest));
                }
            }
            return best;
        }
    }
}
