using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NotAlone.Editor
{
    /// <summary>
    /// Checks every animal prefab against the rules in CLAUDE.md. Runs from the menu, in the tests, and
    /// when Play mode starts in a scene with an experiment.
    /// </summary>
    public static class AnimalPrefabCheck
    {
        public const string Folder = "Assets/Prefabs/Animals";
        const string ConfigPath = "Assets/Settings/ExperimentConfig.asset";
        const float FloorTolerance = 0.05f;
        const float EdgeTolerance = 0.01f;
        const float SmallestSize = 0.05f, LargestSize = 5f;
        // The collider may stick out of the visible body this much, metres
        const float ColliderMargin = 0.15f;

        [MenuItem("Tools/Not Alone/Check Animals")]
        public static void CheckFromMenu()
        {
            if (Report() == 0) Debug.Log("All animal prefabs are fine.");
        }

        [InitializeOnLoadMethod]
        static void CheckWhenPlayStarts()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode && Object.FindFirstObjectByType<TrialManager>() != null) Report();
            };
        }

        static int Report()
        {
            var config = AssetDatabase.LoadAssetAtPath<ExperimentConfig>(ConfigPath);
            int count = 0;
            foreach (var animal in config.animals)
                foreach (string problem in Problems(animal, config))
                {
                    Debug.LogWarning($"Animal {animal.id}: {problem}", animal.prefab);
                    count++;
                }
            return count;
        }

        public static List<string> Problems(AnimalDefinition animal, ExperimentConfig config)
        {
            if (animal.prefab == null) return new List<string> { "has no prefab in ExperimentConfig." };
            var problems = Problems(animal.prefab, animal.flies, config.animalLateralDistance - config.pathWidth / 2f);
            string expected = $"{Folder}/{animal.id}.prefab";
            if (AssetDatabase.GetAssetPath(animal.prefab) != expected) problems.Insert(0, $"the prefab must be {expected}.");
            return problems;
        }

        /// <param name="roomInFront">Metres from the pivot to the edge of the path.</param>
        public static List<string> Problems(GameObject prefab, bool flies, float roomInFront)
        {
            var problems = new List<string>();
            if (Quaternion.Angle(prefab.transform.localRotation, Quaternion.identity) > 0.1f || prefab.transform.localScale != Vector3.one)
                problems.Add("the root must have rotation 0 and scale 1. Rotate and scale the model inside it.");

            // Same as in the experiment: at the pivot, facing forward
            var copy = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            copy.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Physics.SyncTransforms();
                if (copy.GetComponentsInChildren<Rigidbody>().Any(b => !b.isKinematic))
                    problems.Add("remove the Rigidbody, or the animal will fall or be pushed.");

                var colliders = copy.GetComponentsInChildren<Collider>();
                // A disabled collider would be measured as distance 0
                if (colliders.Any(c => !c.enabled)) problems.Add("remove the disabled Collider.");
                if (colliders.Any(c => c is MeshCollider mesh && !mesh.convex))
                    problems.Add("use Box, Sphere or Capsule Colliders instead of a detailed Mesh Collider.");
                colliders = colliders.Where(c => c.enabled).ToArray();
                bool hasCollider = colliders.Length > 0;
                if (!hasCollider) problems.Add("has no Collider, so the distance to it cannot be measured.");

                var bodies = copy.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
                if (bodies.Length == 0)
                {
                    problems.Add("has no visible model.");
                    return problems;
                }

                var body = Union(bodies.Select(VisibleBounds));
                float size = Mathf.Max(body.size.x, body.size.y, body.size.z);
                if (size < SmallestSize || size > LargestSize) problems.Add($"is {size:0.00} m long. Check the real size in metres.");
                if (body.min.y < -FloorTolerance) problems.Add($"goes {-body.min.y:0.00} m below the floor.");
                if (body.min.y > FloorTolerance && !flies) problems.Add($"floats {body.min.y:0.00} m above the floor.");

                float front = body.max.z;
                if (hasCollider)
                {
                    var shape = Union(colliders.Select(c => c.bounds));
                    front = Mathf.Max(front, shape.max.z);
                    if (!Fits(shape, body)) problems.Add("the Collider does not match the visible body.");
                }
                if (front > roomInFront + EdgeTolerance)
                    problems.Add($"blocks the path by {front - roomInFront:0.00} m. Move the model back inside the prefab.");
            }
            finally { Object.DestroyImmediate(copy); }
            return problems;
        }

        // Tails and wings may stay outside, but the collider must cover at least half the body in each direction
        static bool Fits(Bounds shape, Bounds body)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                if (shape.min[axis] < body.min[axis] - ColliderMargin || shape.max[axis] > body.max[axis] + ColliderMargin) return false;
                float overlap = Mathf.Min(shape.max[axis], body.max[axis]) - Mathf.Max(shape.min[axis], body.min[axis]);
                if (overlap < body.size[axis] * 0.5f) return false;
            }
            return true;
        }

        static Bounds VisibleBounds(Renderer renderer)
        {
            if (!(renderer is SkinnedMeshRenderer skinned) || skinned.sharedMesh == null) return renderer.bounds;
            // The stored bounds of an animated model are often much larger than the model
            var mesh = new Mesh();
            skinned.BakeMesh(mesh, true);
            var corners = mesh.bounds;
            Object.DestroyImmediate(mesh);
            var matrix = skinned.transform.localToWorldMatrix;
            var result = new Bounds(matrix.MultiplyPoint3x4(corners.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                result.Encapsulate(matrix.MultiplyPoint3x4(corners.center + Vector3.Scale(corners.extents,
                    new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
            return result;
        }

        static Bounds Union(IEnumerable<Bounds> all) => all.Aggregate((a, b) => { a.Encapsulate(b); return a; });
    }
}
