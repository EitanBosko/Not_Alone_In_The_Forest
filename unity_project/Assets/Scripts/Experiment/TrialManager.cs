using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace NotAlone
{
    /// <summary>Runs the session: start screen, greeting, passes, and the turn in the dark between passes.</summary>
    public class TrialManager : MonoBehaviour
    {
        public enum Phase { Setup, WaitingForOperator, Greeting, Turning, Walking, Finished }

        const string WaitText = "נא לעמוד בתחילת השביל\nולהביט ישר קדימה";
        const string OperatorText = "המפעיל: יש ללחוץ על הכפתור התחתון בשלט כשהמשתתף מוכן";
        const string TurnText = "נא להסתובב לאחור\nולהישאר במקום";
        const string BreakText = "הפסקה קצרה";
        const string EndText = "הניסוי הסתיים\nתודה רבה!";

        class ActiveAnimal
        {
            public GameObject instance;
            public Collider[] colliders;
            public Sentence sentence;
            public TrialRow row;
        }

        [SerializeField] ExperimentConfig config;
        [SerializeField] XROrigin origin;
        [SerializeField] AvatarController avatar;
        [SerializeField] ScreenFader fader;
        [SerializeField] OperatorPanel panel;
        [SerializeField] OperatorInput operatorInput;
        [SerializeField, Tooltip("Instructions fixed in front of the eyes, visible in the dark.")]
        TMP_Text message;
        [SerializeField] TMP_Text operatorMessage;
        [SerializeField, Tooltip("Moved to the configured path length.")]
        Transform endMarker;

        readonly List<ActiveAnimal> animals = new List<ActiveAnimal>();
        TelemetryLogger logger;
        PassMetrics metrics;
        bool stopped;

        public Phase CurrentPhase { get; private set; }
        public bool WalkingForward { get; private set; } = true;
        public int CurrentPass { get; private set; }
        public string LastSummaryPath { get; private set; }
        public ExperimentConfig Config => config;

        Transform Head => origin.Camera.transform;

        IEnumerator Start()
        {
            string problem = config.Validate();
            if (problem != null)
            {
                Debug.LogError("Experiment config: " + problem, config);
                yield break;
            }

            endMarker.localPosition = new Vector3(0f, 0f, config.pathLength);
            avatar.Hide();
            panel.Hide();
            ShowMessage(null);
            // Give head tracking a moment to start before placing the start screen
            yield return new WaitForSeconds(0.5f);

            int participant = config.participantNumber, order = config.orderNumber;
            while (true)
            {
                CurrentPhase = Phase.Setup;
                panel.Show(Head, participant, order, config.testMode);
                while (!panel.Started)
                {
                    operatorInput.UpdatePanel((RectTransform)panel.transform, panel.Buttons);
                    yield return null;
                }
                operatorInput.HidePointers();
                panel.Hide();
                participant = panel.Participant;
                order = panel.Order;

                yield return RunSession(participant, order, panel.Code, panel.TestMode);
                participant = Mathf.Min(999, participant + 1);
            }
        }

        void Update()
        {
            if (CurrentPhase != Phase.Setup && CurrentPhase != Phase.Finished && operatorInput.StopHeld) stopped = true;
        }

        IEnumerator RunSession(int participant, int order, char firstCode, bool testMode)
        {
            char otherCode = firstCode == 'A' ? 'B' : 'A';
            string codes = config.conditionPlan == ConditionPlan.OneCondition ? firstCode.ToString() : $"{firstCode}{otherCode}";
            logger = new TelemetryLogger(
                new SessionInfo { participant = participant, order = order, codes = codes, testMode = testMode },
                TelemetryLogger.DefaultFolder);
            LastSummaryPath = logger.SummaryPath;
            stopped = false;

            for (int block = 0; block < codes.Length && !stopped; block++)
            {
                yield return WaitForOperator(block == 0 ? WaitText : BreakText + "\n" + WaitText);
                if (!stopped) yield return Greet();

                int seed = config.SeedFor(order, block);
                var plan = TrialPlanner.Build(seed, config.passes, config.animalsPerPass, config.animals.Count,
                    config.pathLength, config.animalEndMargin);
                for (int pass = 0; pass < config.passes && !stopped; pass++)
                    yield return RunPass(pass, plan.FindAll(p => p.pass == pass), codes[block], block + 1, seed, testMode);
            }

            avatar.Hide();
            CurrentPhase = Phase.Finished;
            ShowMessage(EndText);
            yield return null;
            while (!operatorInput.ConfirmPressed) yield return null;
            ShowMessage(null);
        }

        /// <summary>The operator puts the headset on the participant and confirms from outside.</summary>
        IEnumerator WaitForOperator(string text)
        {
            CurrentPhase = Phase.WaitingForOperator;
            WalkingForward = true;
            ShowMessage(text, OperatorText);
            yield return null;
            while (!stopped && !(operatorInput.ConfirmPressed && IsTracked())) yield return null;
            AlignStartToParticipant();
            ShowMessage(null);
        }

        /// <summary>
        /// Lines up the virtual path with the room: the participant's position becomes the start line, and the
        /// direction they face becomes the walking direction. The height is left to the tracking.
        /// </summary>
        void AlignStartToParticipant()
        {
            var forward = Vector3.ProjectOnPlane(Head.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.001f)
                origin.transform.RotateAround(Head.position, Vector3.up, Vector3.SignedAngle(forward, Vector3.forward, Vector3.up));
            origin.transform.position -= new Vector3(Head.position.x, 0f, Head.position.z);
        }

        IEnumerator Greet()
        {
            CurrentPhase = Phase.Greeting;
            avatar.StandInFront(Head, config.greetingDistance);
            yield return fader.FadeIn(config.fadeDuration);
            yield return WaitUnlessStopped(config.sentenceDelay);
            if (!stopped) yield return WaitUnlessStopped(avatar.Speak(config.greeting.clip, config.placeholderClipLength) + 0.5f);
            avatar.StopSpeaking();
            yield return fader.FadeOut(config.fadeDuration);
        }

        IEnumerator WaitUnlessStopped(float seconds)
        {
            for (float t = 0f; t < seconds && !stopped; t += Time.deltaTime) yield return null;
        }

        IEnumerator RunPass(int pass, List<PlannedAnimal> planned, char code, int block, int seed, bool testMode)
        {
            CurrentPass = pass + 1;
            WalkingForward = TrialPlanner.IsForward(pass);
            CurrentPhase = Phase.Turning;
            yield return WaitUntilReady();
            if (stopped) yield break;

            SpawnAnimals(planned, code, block, seed, testMode);
            avatar.StartFollowing(Head, WalkingForward, config.followDistance);
            yield return fader.FadeIn(config.fadeDuration);

            CurrentPhase = Phase.Walking;
            metrics = new PassMetrics(animals.Count, config.nearRadius);
            foreach (var animal in animals) animal.row.startedAt = DateTime.Now;
            yield return MeasurePass(code, block);

            FinishRows();
            logger.SaveTrial(Rows());
            metrics = null;
            CurrentPhase = Phase.Turning;
            avatar.StopSpeaking();
            yield return fader.FadeOut(config.fadeDuration);
            RemoveAnimals();
        }

        /// <summary>Waits in the dark until the participant stands near the start line and faces the walking direction.</summary>
        IEnumerator WaitUntilReady()
        {
            float held = 0f;
            var walking = WalkingForward ? Vector3.forward : Vector3.back;
            while (held < config.readyHoldTime && !stopped)
            {
                bool facing = Vector3.Angle(Vector3.ProjectOnPlane(Head.forward, Vector3.up), walking) <= config.facingTolerance;
                bool ready = facing && Progress() <= config.startZone && IsTracked();
                held = ready ? held + Time.deltaTime : 0f;
                ShowMessage(facing ? WaitText : TurnText);
                yield return null;
            }
            ShowMessage(null);
        }

        IEnumerator MeasurePass(char code, int block)
        {
            float sampleInterval = 1f / config.samplesPerSecond, nextSample = 0f;
            int nextSentence = 0, speaking = -1;
            float speakingEnd = 0f;

            while (!stopped)
            {
                bool tracked = IsTracked();
                var head = Head.position;
                metrics.Tick(Time.deltaTime, head, tracked, i => new Vector2(
                    AnimalDistance.ToCenter(head, animals[i].instance.transform.position),
                    AnimalDistance.ToSurface(head, animals[i].colliders)));
                float time = metrics.Duration;

                if (time >= nextSample)
                {
                    logger.AddSample(code, block, CurrentPass, time, head, Head.eulerAngles.y, tracked);
                    nextSample += sampleInterval;
                }

                if (speaking >= 0 && time >= speakingEnd)
                {
                    animals[speaking].row.audioEnd = time;
                    animals[speaking].row.audioCompleted = true;
                    speaking = -1;
                }
                if (nextSentence < animals.Count && time >= config.sentenceDelay + nextSentence * config.sentenceInterval)
                {
                    if (speaking >= 0) animals[speaking].row.audioEnd = time;
                    var animal = animals[nextSentence];
                    animal.row.audioStart = time;
                    speakingEnd = time + avatar.Speak(animal.sentence.clip, config.placeholderClipLength);
                    speaking = nextSentence++;
                }

                if (tracked && Progress() >= config.pathLength - config.endMargin) break;
                yield return null;
            }

            if (speaking >= 0) animals[speaking].row.audioEnd = metrics.Duration;
            if (stopped) MarkInterrupted("operator_stop");
        }

        /// <summary>Metres walked from the start line of this pass, along the path.</summary>
        float Progress() => WalkingForward ? Head.position.z : config.pathLength - Head.position.z;

        static bool IsTracked()
        {
            var headset = InputSystem.GetDevice<XRHMD>();
            if (headset == null) return false;
            const int needed = (int)(InputTrackingState.Position | InputTrackingState.Rotation);
            return headset.isTracked.isPressed && (headset.trackingState.ReadValue() & needed) == needed;
        }

        void SpawnAnimals(List<PlannedAnimal> planned, char code, int block, int seed, bool testMode)
        {
            var condition = config.ConditionForCode(code);
            foreach (var plan in planned)
            {
                var definition = config.animals[plan.animalIndex];
                // Left and right are the participant's, so they flip in world space on the way back
                float x = (plan.side == Side.Right ? 1f : -1f) * (WalkingForward ? 1f : -1f) * config.animalLateralDistance;
                float z = WalkingForward ? plan.distanceAlong : config.pathLength - plan.distanceAlong;
                var towardsPath = Quaternion.LookRotation(new Vector3(-Mathf.Sign(x), 0f, 0f));
                var instance = Instantiate(definition.prefab, new Vector3(x, 0f, z), towardsPath);
                instance.name = definition.id;
                if (testMode) AddLabel(instance, definition.id);

                var sentence = definition.SentenceFor(condition);
                animals.Add(new ActiveAnimal
                {
                    instance = instance,
                    colliders = instance.GetComponentsInChildren<Collider>(),
                    sentence = sentence,
                    row = new TrialRow
                    {
                        conditionCode = code, condition = condition, block = block, seed = seed, trial = CurrentPass,
                        forward = WalkingForward, animal = definition.id, side = plan.side, animalX = x, animalZ = z,
                        nearRadius = config.nearRadius, sentence = sentence.id, audioPlaceholder = sentence.clip == null
                    }
                });
            }
            Physics.SyncTransforms();
        }

        void AddLabel(GameObject animal, string text)
        {
            float top = 0f;
            foreach (var r in animal.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            var label = new GameObject("Test Label").AddComponent<TextMeshPro>();
            label.text = text;
            label.fontSize = 2f;
            label.alignment = TextAlignmentOptions.Center;
            label.transform.SetPositionAndRotation(new Vector3(animal.transform.position.x, top + 0.2f, animal.transform.position.z),
                Quaternion.LookRotation(WalkingForward ? Vector3.forward : Vector3.back));
            label.transform.SetParent(animal.transform, true);
        }

        void RemoveAnimals()
        {
            foreach (var animal in animals) Destroy(animal.instance);
            animals.Clear();
        }

        void FinishRows()
        {
            for (int i = 0; i < animals.Count; i++)
            {
                var row = animals[i].row;
                var result = metrics.animals[i];
                row.minCenter = result.minCenter;
                row.minSurface = result.minSurface;
                row.timeAtMin = result.timeAtMinCenter;
                row.timeNear = result.timeNear;
                row.meanSpeed = metrics.MeanSpeed;
                row.walked = metrics.WalkedDistance;
                row.duration = metrics.Duration;
                row.trackingLost = metrics.TrackingLostTime;
            }
        }

        IEnumerable<TrialRow> Rows()
        {
            foreach (var animal in animals) yield return animal.row;
        }

        void MarkInterrupted(string reason)
        {
            foreach (var row in Rows())
            {
                row.interrupted = true;
                if (row.interruptReason == "") row.interruptReason = reason;
            }
        }

        // The headset was taken off or its menu was opened: keep what we have, and flag the pass if it goes on
        void OnApplicationPause(bool paused)
        {
            if (paused) SaveInterrupted("app_paused");
        }

        void OnApplicationFocus(bool focused)
        {
            // In the Editor, focus is lost by clicking any other window
            if (!focused && !Application.isEditor) SaveInterrupted("focus_lost");
        }

        void OnApplicationQuit() => SaveInterrupted("app_closed");

        void SaveInterrupted(string reason)
        {
            if (metrics == null) return;
            MarkInterrupted(reason);
            FinishRows();
            logger.SaveUnfinishedTrial(Rows());
        }

        void ShowMessage(string text, string forOperator = null)
        {
            message.text = text ?? "";
            operatorMessage.text = forOperator ?? "";
        }
    }
}
