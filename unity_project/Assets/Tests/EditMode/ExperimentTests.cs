using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NotAlone.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NotAlone.Tests
{
    public class ExperimentTests
    {
        static List<PlannedAnimal> Plan(int seed) => TrialPlanner.Build(seed, 10, 1, 10, 7f, 2.5f);

        // A build once emptied this font, and the letters it added back were placed on top of each other
        [Test]
        public void HebrewFont_IsPermanent_AndHasEveryCharacter()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Hebrew SDF.asset");
            Assert.AreEqual(TMPro.AtlasPopulationMode.Static, font.atlasPopulationMode);
            Assert.IsFalse(new SerializedObject(font).FindProperty("m_ClearDynamicDataOnBuild").boolValue);
            Assert.AreEqual(0, font.fontFeatureTable.glyphPairAdjustmentRecords.Count, "no letter pair spacing");

            var needed = Enumerable.Range(0x5D0, 27).Concat(Enumerable.Range(32, 95)).Select(i => (char)i).ToHashSet();
            foreach (var file in Directory.GetFiles("Assets/Scripts/Experiment", "*.cs"))
                needed.UnionWith(File.ReadAllText(file).Where(c => c > 127 && c != '\uFEFF'));
            var missing = needed.Where(c => !font.HasCharacter(c)).ToArray();
            Assert.IsEmpty(missing, "missing: " + new string(missing));
        }

        [Test]
        public void Layout_FollowsTheRules_ForManySeeds()
        {
            for (int seed = 0; seed < 2000; seed++)
            {
                var plan = Plan(seed);
                Assert.AreEqual(10, plan.Count);
                Assert.AreEqual(10, plan.Select(p => p.animalIndex).Distinct().Count(), "each animal once");
                Assert.AreEqual(5, plan.Count(p => p.side == Side.Left), "five per side");
                Assert.LessOrEqual(TrialPlanner.LongestRun(plan.Select(p => p.side).ToList()), 2);
                Assert.IsTrue(plan.All(p => p.distanceAlong >= 2.5f && p.distanceAlong <= 4.5f));
            }
        }

        [Test]
        public void Layout_IsTheSameForTheSameSeed_AndDiffersBetweenSeeds()
        {
            CollectionAssert.AreEqual(Plan(1001), Plan(1001));
            CollectionAssert.AreNotEqual(Plan(1001), Plan(1002));
        }

        [Test]
        public void Layout_WorksForShortPathAndSeveralAnimals()
        {
            Assert.IsTrue(TrialPlanner.Build(5, 10, 1, 10, 4f, 2.5f).All(p => Mathf.Approximately(p.distanceAlong, 2f)));
            var two = TrialPlanner.Build(5, 10, 2, 10, 7f, 2.5f);
            Assert.AreEqual(20, two.Count);
            Assert.IsTrue(two.Where(p => p.slot == 0).All(p => p.distanceAlong <= 3.5f));
            Assert.IsTrue(two.Where(p => p.slot == 1).All(p => p.distanceAlong >= 3.5f));
        }

        [Test]
        public void Distance_ToCubeCenterAndSurface()
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                cube.transform.position = new Vector3(1.3f, 0.3f, 3.5f);
                cube.transform.localScale = Vector3.one * 0.6f;
                Physics.SyncTransforms();
                var colliders = cube.GetComponents<Collider>();
                var head = new Vector3(0f, 1.6f, 3.5f);
                Assert.AreEqual(1.3f, AnimalDistance.ToCenter(head, cube.transform.position), 0.001f);
                Assert.AreEqual(1.0f, AnimalDistance.ToSurface(head, colliders), 0.001f);
                Assert.AreEqual(0f, AnimalDistance.ToSurface(new Vector3(1.3f, 1.6f, 3.5f), colliders), 0.001f);
            }
            finally { UnityEngine.Object.DestroyImmediate(cube); }
        }

        static AnimalDefinition[] Animals =>
            AssetDatabase.LoadAssetAtPath<ExperimentConfig>("Assets/Settings/ExperimentConfig.asset").animals.ToArray();

        [Test]
        public void AnimalPrefabs_FollowTheRules()
        {
            var config = AssetDatabase.LoadAssetAtPath<ExperimentConfig>("Assets/Settings/ExperimentConfig.asset");
            Assert.AreEqual(10, Animals.Select(a => a.prefab).Distinct().Count(), "a separate prefab for each animal");
            var problems = Animals.SelectMany(a => AnimalPrefabCheck.Problems(a, config).Select(p => a.id + ": " + p));
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [TestCase("nothing", null)]
        [TestCase("collider", "no Collider")]
        [TestCase("disabled", "disabled Collider")]
        [TestCase("float", "floats")]
        [TestCase("sink", "below the floor")]
        [TestCase("forward", "blocks the path")]
        [TestCase("size", "real size")]
        [TestCase("mismatch", "does not match")]
        [TestCase("rotation", "rotation 0")]
        public void AnimalCheck_FindsTheProblem(string broken, string expected)
        {
            var root = new GameObject("Animal");
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = Vector3.one * 0.6f;
                body.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                var box = body.GetComponent<BoxCollider>();
                switch (broken)
                {
                    case "collider": UnityEngine.Object.DestroyImmediate(box); break;
                    case "disabled": box.enabled = false; break;
                    case "float": body.transform.localPosition += Vector3.up * 0.2f; break;
                    case "sink": body.transform.localPosition += Vector3.down * 0.2f; break;
                    case "forward": body.transform.localPosition += Vector3.forward * 0.2f; break;
                    case "size": body.transform.localScale = Vector3.one * 60f; break;
                    case "mismatch": box.size = Vector3.one * 0.3f; break;
                    case "rotation": root.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); break;
                }
                string all = string.Join("\n", AnimalPrefabCheck.Problems(root, false, 0.3f));
                if (expected == null) Assert.IsEmpty(all);
                else StringAssert.Contains(expected, all);
                if (broken == "float") Assert.IsEmpty(AnimalPrefabCheck.Problems(root, true, 0.3f), "allowed when it flies");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void Metrics_WalkPastAnimal_AtConstantSpeed()
        {
            var animal = new Vector3(1.3f, 0f, 3.5f);
            var metrics = new PassMetrics(1, 2f);
            const float dt = 0.01f;
            for (int i = 0; i <= 700; i++)
            {
                var head = new Vector3(0f, 1.6f, i * dt);
                metrics.Tick(dt, head, true, _ => new Vector2(AnimalDistance.ToCenter(head, animal), 1f));
            }
            Assert.AreEqual(1.3f, metrics.animals[0].minCenter, 0.001f);
            Assert.AreEqual(3.5f, metrics.animals[0].timeAtMinCenter, 0.03f);
            Assert.AreEqual(1f, metrics.MeanSpeed, 0.01f);
            // Chord of a 2 m circle at 1.3 m offset: 2 * sqrt(4 - 1.69) = 3.04 m, at 1 m/s
            Assert.AreEqual(3.04f, metrics.animals[0].timeNear, 0.03f);
        }

        [Test]
        public void Metrics_IgnoreTimeWithoutTracking()
        {
            var metrics = new PassMetrics(1, 2f);
            metrics.Tick(1f, Vector3.zero, true, _ => new Vector2(3f, 2.7f));
            metrics.Tick(1f, new Vector3(50f, 0f, 50f), false, _ => new Vector2(0.1f, 0f));
            metrics.Tick(1f, Vector3.zero, true, _ => new Vector2(3f, 2.7f));
            Assert.AreEqual(3f, metrics.animals[0].minCenter);
            Assert.AreEqual(0f, metrics.animals[0].timeNear);
            Assert.AreEqual(1f, metrics.TrackingLostTime);
            Assert.AreEqual(3f, metrics.Duration);
            Assert.AreEqual(0f, metrics.WalkedDistance);
        }

        [Test]
        public void Logger_NeverOverwrites_AndReplacesUnfinishedRows()
        {
            string folder = Path.Combine(Path.GetTempPath(), "NotAloneTests_" + Guid.NewGuid());
            try
            {
                var info = new SessionInfo { participant = 7, order = 3, codes = "A" };
                var first = new TelemetryLogger(info, folder);
                first.SaveUnfinishedTrial(new[] { new TrialRow { animal = "01_wolf", interrupted = true } });
                Assert.AreEqual(2, File.ReadAllLines(first.SummaryPath).Length);
                first.SaveTrial(new[] { new TrialRow { animal = "01_wolf" } });
                string content = File.ReadAllText(first.SummaryPath);
                Assert.AreEqual(2, File.ReadAllLines(first.SummaryPath).Length);

                var second = new TelemetryLogger(info, folder);
                Assert.AreNotEqual(first.SummaryPath, second.SummaryPath);
                Assert.AreNotEqual(first.SamplesPath, second.SamplesPath);
                Assert.AreEqual(content, File.ReadAllText(first.SummaryPath));
                Assert.IsTrue(TelemetryLogger.HasEarlierData(7, folder));
                Assert.IsFalse(TelemetryLogger.HasEarlierData(8, folder));

                var lines = File.ReadAllLines(first.SummaryPath);
                Assert.AreEqual(lines[0].Split(',').Length, lines[1].Split(',').Length, "columns match the header");
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void Calibration_AlignsMarksToThePath_AndChecksTheRoom()
        {
            var origin = new GameObject("Origin").transform;
            var space = new GameObject("Offset").transform;
            try
            {
                space.SetParent(origin, false);
                space.localPosition = new Vector3(0f, 1.6f, 0f);
                origin.SetPositionAndRotation(new Vector3(3f, 0f, -2f), Quaternion.Euler(0f, 70f, 0f));
                var start = new Vector3(1f, 0.1f, 2f);
                var end = start + Quaternion.Euler(0f, -130f, 0f) * new Vector3(0f, 0.3f, 7.2f);
                var calibration = new PathCalibration(start, end);

                // Applying it twice must not change the result
                for (int i = 0; i < 2; i++)
                {
                    calibration.Apply(origin, space);
                    var s = space.TransformPoint(start);
                    var e = space.TransformPoint(end);
                    Assert.AreEqual(0f, s.x, 0.001f);
                    Assert.AreEqual(0f, s.z, 0.001f);
                    Assert.AreEqual(0f, e.x, 0.001f);
                    Assert.AreEqual(7.2f, e.z, 0.001f);
                    Assert.AreEqual(1.7f, s.y, 0.001f, "height unchanged");
                }
                Assert.AreEqual(7.2f, calibration.Distance, 0.001f);
                Assert.IsTrue(calibration.HasRoomFor(7f));
                Assert.IsFalse(calibration.HasRoomFor(7.5f));
            }
            finally { UnityEngine.Object.DestroyImmediate(origin.gameObject); }
        }

        [Test]
        public void Config_WarnsAboutRecordingsLongerThanTheWindow()
        {
            var config = ScriptableObject.CreateInstance<ExperimentConfig>();
            var animal = new AnimalDefinition { id = "x" };
            animal.humorous.Add(new Sentence { id = "x_H1", clip = AudioClip.Create("long", 44100 * 7, 1, 44100, false) });
            animal.neutral.Add(new Sentence { id = "x_N1", clip = AudioClip.Create("short", 44100 * 4, 1, 44100, false) });
            config.animals.Add(animal);
            config.sentenceWindow = 6f;
            CollectionAssert.AreEqual(new[] { "x_H1" }, config.SentencesLongerThanWindow());
            config.sentenceWindow = 8f;
            CollectionAssert.IsEmpty(config.SentencesLongerThanWindow());
            UnityEngine.Object.DestroyImmediate(config);
        }

        [Test]
        public void Config_TestModeIsOff_AndTheWindowFitsTheSentences()
        {
            var config = AssetDatabase.LoadAssetAtPath<ExperimentConfig>("Assets/Settings/ExperimentConfig.asset");
            Assert.IsFalse(config.testMode);
            CollectionAssert.IsEmpty(config.SentencesLongerThanWindow());
        }

        [Test]
        public void Config_HasTenAnimals_EachWithItsOwnSentences()
        {
            var config = AssetDatabase.LoadAssetAtPath<ExperimentConfig>("Assets/Settings/ExperimentConfig.asset");
            Assert.IsNotNull(config);
            Assert.IsNull(config.Validate());
            Assert.AreEqual(10, config.animals.Count);
            foreach (var animal in config.animals)
            {
                StringAssert.StartsWith(animal.id + "_H", animal.SentenceFor(Condition.Humorous).id);
                StringAssert.StartsWith(animal.id + "_N", animal.SentenceFor(Condition.Neutral).id);
            }
            Assert.AreNotEqual(config.ConditionForCode('A'), config.ConditionForCode('B'));
        }
    }
}
