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
        public enum Phase { Setup, WaitingForOperator, Greeting, Turning, Listening, Walking, Finished, Calibrating }

        const string WaitText = "נא לעמוד בתחילת השביל\nולהביט ישר קדימה";
        const string OperatorText = "המפעיל: יש ללחוץ על הכפתור התחתון בשלט כשהמשתתף מוכן";
        const string TurnText = "נא להסתובב לאחור\nולהישאר במקום";
        const string NotAtStartText = "המפעיל: המשתתף עדיין לא עומד בתחילת השביל עם הפנים לסופו";
        const string ListenText = "נא להישאר במקום\nולהקשיב";
        const string TouchStartText = "כיול השביל\nיש להצמיד את השלט לסימון\nההתחלה וללחוץ על ההדק";
        const string TouchEndText = "ההתחלה נשמרה\nיש להצמיד את השלט לסימון\nהסוף וללחוץ על ההדק";
        const string CancelText = "לביטול: לחיצה ארוכה על הכפתור העליון בשלט";
        const string BreakText = "הפסקה קצרה";
        const string EndText = "הניסוי הסתיים\nתודה רבה!";

        class ActiveAnimal
        {
            public GameObject instance;
            public Collider[] colliders;
            public Sentence sentence;
            public TrialRow row;
            public double speechStart = double.NaN, speechEnd = double.NaN;
            public bool speechCut;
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
        PathCalibration calibration;
        XRInputSubsystem trackingSubsystem;
        double openedAt;
        bool stopped, skippedCalibration;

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

            string warning = null;
            var tooLong = config.SentencesLongerThanWindow();
            if (tooLong.Count > 0)
            {
                Debug.LogWarning($"These sentences do not finish within the sentence window ({config.sentenceWindow} s): {string.Join(", ", tooLong)}", config);
                warning = "אזהרה: יש הקלטות ארוכות מזמן ההמתנה שבהגדרות";
            }

            int participant = config.participantNumber, order = config.orderNumber;
            while (true)
            {
                CurrentPhase = Phase.Setup;
                panel.Show(Head, participant, order, config.testMode, warning);
                ShowCalibration();
                while (!panel.Started)
                {
                    if (panel.CalibrationRequested) yield return Calibrate();
                    if (panel.SkipRequested)
                    {
                        calibration = null;
                        skippedCalibration = true;
                        ShowCalibration();
                    }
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
            if (CurrentPhase != Phase.Setup && CurrentPhase != Phase.Calibrating && CurrentPhase != Phase.Finished && operatorInput.StopHeld) stopped = true;
        }

        /// <summary>The operator touches the start mark and then the end mark with a controller.</summary>
        IEnumerator Calibrate()
        {
            CurrentPhase = Phase.Calibrating;
            operatorInput.HidePointers();
            panel.Hide();

            var points = new Vector3[2];
            int touched = 0;
            while (touched < 2 && !operatorInput.StopHeld)
            {
                ShowMessage(touched == 0 ? TouchStartText : TouchEndText, CancelText);
                yield return null;
                if (operatorInput.TryGetTouchedPoint(out var point)) points[touched++] = point;
            }
            if (touched == 2)
            {
                calibration = new PathCalibration(points[0], points[1]);
                skippedCalibration = false;
                WatchTrackingOrigin();
            }

            ShowMessage(null);
            CurrentPhase = Phase.Setup;
            panel.Reopen();
            ShowCalibration();
            yield return null;
        }

        void ShowCalibration()
        {
            if (calibration == null)
            {
                panel.SetCalibration(skippedCalibration ? "ללא כיול - סימולטור בלבד" : "השביל לא מכויל", skippedCalibration);
                return;
            }
            bool enough = calibration.HasRoomFor(config.pathLength);
            string status = $"נמדדו {RtlNumber(calibration.Distance)} מטר";
            panel.SetCalibration(enough ? status + ". השביל מכויל"
                : status + $". אין מספיק מקום, נדרשים {RtlNumber(config.pathLength)}", enough);
        }

        // Right-to-left text is drawn in reverse, so digits must be reversed to read correctly
        static string RtlNumber(float value)
        {
            var digits = value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).ToCharArray();
            Array.Reverse(digits);
            return new string(digits);
        }

        // If the headset is recentred, the calibration no longer matches the room
        void WatchTrackingOrigin()
        {
            StopWatchingTrackingOrigin();
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            trackingSubsystem = subsystems.Find(s => s.running);
            if (trackingSubsystem != null) trackingSubsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
        }

        void StopWatchingTrackingOrigin()
        {
            if (trackingSubsystem != null) trackingSubsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
            trackingSubsystem = null;
        }

        void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
        {
            Debug.LogWarning("The headset was recentred. The path must be calibrated again before the next session.");
            calibration = null;
            if (CurrentPhase == Phase.Setup) ShowCalibration();
            if (metrics != null) MarkInterrupted("tracking_recentred");
        }

        void OnDestroy() => StopWatchingTrackingOrigin();

        IEnumerator RunSession(int participant, int order, char firstCode, bool testMode)
        {
            char otherCode = firstCode == 'A' ? 'B' : 'A';
            string codes = config.conditionPlan == ConditionPlan.OneCondition ? firstCode.ToString() : $"{firstCode}{otherCode}";
            logger = new TelemetryLogger(
                new SessionInfo { participant = participant, order = order, codes = codes, testMode = testMode,
                    calibratedDistance = calibration != null ? calibration.Distance : float.NaN },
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
            if (calibration != null) calibration.Apply(origin.transform, origin.CameraFloorOffsetObject.transform);
            while (!stopped)
            {
                bool ready = IsTracked() && (calibration == null || StandsAtStart());
                ShowMessage(text, ready ? OperatorText : NotAtStartText);
                yield return null;
                if (ready && operatorInput.ConfirmPressed) break;
            }
            if (calibration == null) AlignStartToParticipant();
            ShowMessage(null);
        }

        bool StandsAtStart() => Mathf.Abs(Head.position.x) <= config.startSideTolerance
            && Mathf.Abs(Head.position.z) <= config.startZone && IsFacing(Vector3.forward);

        bool IsFacing(Vector3 direction) =>
            Vector3.Angle(Vector3.ProjectOnPlane(Head.forward, Vector3.up), direction) <= config.facingTolerance;

        /// <summary>
        /// Without calibration (simulator): the participant's position becomes the start line, and the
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
            yield return WaitUnlessStopped(config.greetingDelay);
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
            metrics = new PassMetrics(animals.Count, config.nearRadius);
            openedAt = double.NaN;
            foreach (var animal in animals) animal.row.startedAt = DateTime.Now;
            yield return Listen();

            if (!stopped)
            {
                yield return fader.FadeIn(config.fadeDuration);
                openedAt = Time.timeAsDouble;
                foreach (var animal in animals) animal.row.startedAt = DateTime.Now;
                CurrentPhase = Phase.Walking;
                yield return MeasurePass(code, block);
            }
            if (stopped) MarkInterrupted("operator_stop");

            FinishRows();
            logger.SaveTrial(Rows());
            metrics = null;
            CurrentPhase = Phase.Turning;
            avatar.StopSpeaking();
            if (!fader.IsDark) yield return fader.FadeOut(config.fadeDuration);
            RemoveAnimals();
        }

        /// <summary>
        /// Plays the sentence in the dark. The wait depends only on the configured window, never on the
        /// recording, so the screen opens after the same time in every pass and condition.
        /// </summary>
        IEnumerator Listen()
        {
            CurrentPhase = Phase.Listening;
            ShowMessage(ListenText);
            double start = Time.timeAsDouble;
            for (int i = 0; i < animals.Count && !stopped; i++)
            {
                double now = Time.timeAsDouble;
                if (i > 0 && animals[i - 1].speechEnd > now)
                {
                    animals[i - 1].speechEnd = now;
                    animals[i - 1].speechCut = true;
                }
                animals[i].speechStart = now;
                animals[i].speechEnd = now + avatar.Speak(animals[i].sentence.clip, config.placeholderClipLength);
                while (Time.timeAsDouble < start + (i + 1) * config.sentenceWindow && !stopped) yield return null;
            }
            ShowMessage(null);
        }

        /// <summary>Waits in the dark until the participant stands near the start line and faces the walking direction.</summary>
        IEnumerator WaitUntilReady()
        {
            float held = 0f;
            var walking = WalkingForward ? Vector3.forward : Vector3.back;
            while (held < config.readyHoldTime && !stopped)
            {
                bool facing = IsFacing(walking);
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

                if (tracked && Progress() >= config.pathLength - config.endMargin) break;
                yield return null;
            }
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
            double now = Time.timeAsDouble;
            bool opened = !double.IsNaN(openedAt);
            for (int i = 0; i < animals.Count; i++)
            {
                var row = animals[i].row;
                var result = metrics.animals[i];
                row.minCenter = result.minCenter;
                row.minSurface = result.minSurface;
                row.timeAtMin = result.timeAtMinCenter;
                // No measures when the pass was stopped before the screen opened
                row.timeNear = opened ? result.timeNear : float.NaN;
                row.meanSpeed = opened ? metrics.MeanSpeed : float.NaN;
                row.walked = opened ? metrics.WalkedDistance : float.NaN;
                row.audioStart = (float)(animals[i].speechStart - openedAt);
                row.audioEnd = (float)(Math.Min(animals[i].speechEnd, now) - openedAt);
                row.audioCompleted = animals[i].speechEnd <= now && !animals[i].speechCut;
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
