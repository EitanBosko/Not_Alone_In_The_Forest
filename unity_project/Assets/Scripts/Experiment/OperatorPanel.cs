using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NotAlone
{
    /// <summary>The start screen for the experimenter. Shows only the masked condition codes A and B.</summary>
    public class OperatorPanel : MonoBehaviour
    {
        const float Distance = 1.6f;
        const float RecenterAngle = 60f;

        [SerializeField] TMP_Text participantText, orderText, testModeText, notice, calibrationText;
        [SerializeField] Button participantMinus10, participantMinus, participantPlus, participantPlus10;
        [SerializeField] Button orderMinus, orderPlus, conditionA, conditionB, testMode, start, calibrate, skipCalibration;
        [SerializeField] Color selected = new Color(0.15f, 0.55f, 0.3f), idle = new Color(0.25f, 0.28f, 0.32f);

        Button[] buttons;
        Transform head;
        bool pathReady;
        string warning;

        public int Participant { get; private set; }
        public int Order { get; private set; }
        /// <summary>'A', 'B', or '\0' until the operator chooses.</summary>
        public char Code { get; private set; }
        public bool TestMode { get; private set; }
        public bool Started { get; private set; }
        public bool CalibrationRequested { get; private set; }
        /// <summary>Only possible in the Editor, where there is no real room.</summary>
        public bool SkipRequested { get; private set; }
        public Button[] Buttons => buttons;

        void Awake()
        {
            buttons = GetComponentsInChildren<Button>(true);
            participantMinus10.onClick.AddListener(() => ChangeParticipant(-10));
            participantMinus.onClick.AddListener(() => ChangeParticipant(-1));
            participantPlus.onClick.AddListener(() => ChangeParticipant(1));
            participantPlus10.onClick.AddListener(() => ChangeParticipant(10));
            orderMinus.onClick.AddListener(() => { Order = Mathf.Max(1, Order - 1); Refresh(); });
            orderPlus.onClick.AddListener(() => { Order = Mathf.Min(999, Order + 1); Refresh(); });
            conditionA.onClick.AddListener(() => { Code = 'A'; Refresh(); });
            conditionB.onClick.AddListener(() => { Code = 'B'; Refresh(); });
            testMode.onClick.AddListener(() => { TestMode = !TestMode; Refresh(); });
            start.onClick.AddListener(() => Started = true);
            calibrate.onClick.AddListener(() => CalibrationRequested = true);
            skipCalibration.onClick.AddListener(() => SkipRequested = true);
            skipCalibration.gameObject.SetActive(Application.isEditor);
        }

        void ChangeParticipant(int change)
        {
            Participant = Mathf.Clamp(Participant + change, 1, 999);
            Refresh();
        }

        public void Show(Transform viewer, int participant, int order, bool testModeOn, string configWarning)
        {
            warning = configWarning;
            gameObject.SetActive(true);
            head = viewer;
            Participant = participant;
            Order = order;
            TestMode = testModeOn;
            // Chosen again for every participant, so a condition cannot carry over by mistake
            Code = '\0';
            Started = false;
            PlaceInFront();
            Refresh();
        }

        /// <summary>Opens the screen again after calibration, keeping the operator's choices.</summary>
        public void Reopen()
        {
            gameObject.SetActive(true);
            PlaceInFront();
        }

        /// <param name="ready">Whether a session may start with this calibration.</param>
        public void SetCalibration(string status, bool ready)
        {
            CalibrationRequested = SkipRequested = false;
            calibrationText.text = status;
            calibrationText.color = ready ? new Color(0.5f, 0.9f, 0.6f) : new Color(1f, 0.6f, 0.4f);
            pathReady = ready;
            Refresh();
        }

        public void Hide() => gameObject.SetActive(false);

        void Update()
        {
            var direction = transform.position - head.position;
            direction.y = 0f;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (Vector3.Angle(direction, forward) > RecenterAngle || direction.magnitude > Distance * 2f) PlaceInFront();
        }

        void PlaceInFront()
        {
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward == Vector3.zero) forward = Vector3.forward;
            transform.SetPositionAndRotation(head.position + forward * Distance, Quaternion.LookRotation(forward));
        }

        void Refresh()
        {
            participantText.text = Participant.ToString();
            orderText.text = Order.ToString();
            testModeText.text = TestMode ? "מצב בדיקה: פועל" : "מצב בדיקה: כבוי";
            SetColor(conditionA, Code == 'A');
            SetColor(conditionB, Code == 'B');
            SetColor(testMode, TestMode);
            bool canStart = Code != '\0' && pathReady;
            SetColor(start, canStart);
            SetColor(calibrate, false);
            SetColor(skipCalibration, false);
            start.interactable = canStart;
            notice.text = warning != null ? warning
                : !pathReady ? "יש לכייל את השביל"
                : Code == '\0' ? "יש לבחור תנאי"
                : TelemetryLogger.HasEarlierData(Participant, TelemetryLogger.DefaultFolder)
                    ? "למשתתף זה כבר יש נתונים. הקובץ הקיים לא יימחק, וייפתח קובץ חדש" : "";
        }

        void SetColor(Button button, bool on) => button.image.color = on ? selected : idle;
    }
}
