using System;
using System.Collections.Generic;
using UnityEngine;

namespace NotAlone
{
    public enum Condition { Humorous, Neutral }
    public enum ConditionPlan { OneCondition, BothConditions }

    [Serializable]
    public class Sentence
    {
        [Tooltip("Stable id written to the CSV, for example 01_wolf_H1.")]
        public string id;
        [TextArea] public string text;
        [Tooltip("Empty until recorded: a placeholder tone is played instead.")]
        public AudioClip clip;
    }

    [Serializable]
    public class AnimalDefinition
    {
        [Tooltip("The animal id from stimuli_pipeline, for example 01_wolf.")]
        public string id;
        [Tooltip("Assets/Prefabs/Animals/<id>.prefab. To change the animal, edit that prefab and not this list.")]
        public GameObject prefab;
        [Tooltip("Flying animals may be above the floor.")]
        public bool flies;
        public List<Sentence> humorous = new List<Sentence>();
        public List<Sentence> neutral = new List<Sentence>();
        [Tooltip("Which humorous sentence is used (0 = first).")]
        public int selectedHumorous;
        [Tooltip("Which neutral sentence is used (0 = first).")]
        public int selectedNeutral;

        public Sentence SentenceFor(Condition condition)
        {
            var list = condition == Condition.Humorous ? humorous : neutral;
            int index = condition == Condition.Humorous ? selectedHumorous : selectedNeutral;
            return list[Mathf.Clamp(index, 0, list.Count - 1)];
        }
    }

    [CreateAssetMenu(menuName = "Not Alone/Experiment Config")]
    public class ExperimentConfig : ScriptableObject
    {
        [Header("Session defaults (the operator can change them on the start screen)")]
        [Min(1)] public int participantNumber = 1;
        [Min(1)] public int orderNumber = 1;
        [Tooltip("One condition per participant, or both, one after the other.")]
        public ConditionPlan conditionPlan = ConditionPlan.OneCondition;
        [Tooltip("The real condition behind code A. Code B is the other one.")]
        public Condition conditionA = Condition.Humorous;

        [Header("Layout")]
        [Tooltip("Random seed = base seed + order number.")]
        public int baseSeed = 1000;
        [Min(1)] public int passes = 10;
        [Min(1)] public int animalsPerPass = 1;
        [Tooltip("Metres. Change this when the room is decided.")]
        [Min(2f)] public float pathLength = 7f;
        [Tooltip("Distance of the animal from the path centre, metres.")]
        public float animalLateralDistance = 1.3f;
        [Tooltip("Width of the visible path, metres. Animals must stay outside it.")]
        [Min(0.5f)] public float pathWidth = 2f;
        [Tooltip("Animals stay at least this far from both path ends, metres.")]
        public float animalEndMargin = 2.5f;

        [Header("Pass start and end")]
        [Tooltip("The pass ends this far before the end line, metres.")]
        public float endMargin = 0.3f;
        [Tooltip("The next pass starts only when the participant is this close to the start line, metres.")]
        public float startZone = 1f;
        [Tooltip("Before the greeting, the participant must stand this close to the middle of the path, metres.")]
        public float startSideTolerance = 0.5f;
        [Tooltip("...and faces the walking direction within this angle, degrees...")]
        public float facingTolerance = 40f;
        [Tooltip("...for this long, seconds.")]
        public float readyHoldTime = 0.7f;
        public float fadeDuration = 0.5f;

        [Header("Avatar")]
        [Tooltip("Face-to-face distance during the greeting, metres.")]
        public float greetingDistance = 2f;
        [Tooltip("Distance behind the participant, metres (kept between 1.5 and 2).")]
        [Range(1.5f, 2f)] public float followDistance = 1.75f;
        public Sentence greeting = new Sentence { id = "greeting" };

        [Header("Audio timing (identical in both conditions)")]
        [Tooltip("Seconds between the greeting becoming visible and the avatar starting to speak.")]
        public float greetingDelay = 0.5f;
        [Tooltip("The sentence plays in the dark. The screen starts to open this many seconds after the sentence starts, in every pass. Must be longer than the longest recording.")]
        [Min(0.5f)] public float sentenceWindow = 6f;
        [Tooltip("Length of the tone played while a recording is missing, seconds.")]
        public float placeholderClipLength = 5f;

        [Header("Measurement")]
        [Tooltip("Time near the animal is counted within this distance from its centre, metres.")]
        public float nearRadius = 2f;
        [Tooltip("Raw position samples per second.")]
        [Range(5f, 72f)] public float samplesPerSecond = 20f;

        [Header("Test mode")]
        [Tooltip("Shows the animal names. Never use it with real participants.")]
        public bool testMode;

        [Header("Animals")]
        public List<AnimalDefinition> animals = new List<AnimalDefinition>();

        public Condition ConditionForCode(char code)
        {
            if (code == 'A') return conditionA;
            return conditionA == Condition.Humorous ? Condition.Neutral : Condition.Humorous;
        }

        /// <summary>
        /// The seed depends only on the order number and the block, never on the condition or participant.
        /// </summary>
        public int SeedFor(int order, int block) => baseSeed + order + block * 100000;

        /// <summary>Ids of the sentences in use that are too long to finish before the screen opens.</summary>
        public List<string> SentencesLongerThanWindow()
        {
            var tooLong = new List<string>();
            foreach (var animal in animals)
                foreach (var sentence in new[] { animal.SentenceFor(Condition.Humorous), animal.SentenceFor(Condition.Neutral) })
                {
                    float length = sentence.clip != null ? sentence.clip.length : placeholderClipLength;
                    if (length >= sentenceWindow) tooLong.Add(sentence.id);
                }
            return tooLong;
        }

        public string Validate()
        {
            if (animals.Count == 0) return "The animal list is empty.";
            foreach (var animal in animals)
            {
                if (animal.prefab == null) return $"{animal.id} has no prefab.";
                if (animal.humorous.Count == 0 || animal.neutral.Count == 0) return $"{animal.id} is missing sentences.";
            }
            if (pathLength <= startZone + endMargin) return "The path is too short.";
            return null;
        }
    }
}
