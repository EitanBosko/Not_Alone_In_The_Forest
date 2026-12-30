using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NotAlone.Tests
{
    public class ExperimentTests
    {
        static List<PlannedAnimal> Plan(int seed) => TrialPlanner.Build(seed, 10, 1, 10, 7f, 2.5f);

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
