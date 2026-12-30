using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace NotAlone
{
    public class SessionInfo
    {
        public int participant;
        public int order;
        /// <summary>"A", "B", "AB" or "BA".</summary>
        public string codes;
        public bool testMode;
        /// <summary>Distance between the calibrated marks; NaN when calibration was skipped in the simulator.</summary>
        public float calibratedDistance = float.NaN;
    }

    /// <summary>One CSV row: one animal in one pass.</summary>
    public class TrialRow
    {
        public char conditionCode;
        public Condition condition;
        public int block, seed, trial;
        public bool forward;
        public string animal;
        public Side side;
        public float animalX, animalZ;
        public float minCenter, minSurface, timeAtMin;
        public float meanSpeed, walked, timeNear, nearRadius, duration;
        public string sentence;
        // Relative to the moment the screen is fully open, so sentences played in the dark have negative times
        public float audioStart = float.NaN, audioEnd = float.NaN;
        public bool audioCompleted, audioPlaceholder;
        public bool interrupted;
        public string interruptReason = "";
        public float trackingLost;
        public DateTime startedAt;
    }

    /// <summary>
    /// Writes two CSV files per session: a summary (one row per animal) and raw position samples.
    /// Never overwrites the files of an earlier session.
    /// </summary>
    public class TelemetryLogger
    {
        const string SummaryHeader =
            "participant,condition_code,condition,block,order_number,seed,trial,direction,animal,side,animal_x,animal_z," +
            "min_distance_center_m,min_distance_surface_m,time_at_min_distance_s,mean_speed_mps,walked_distance_m," +
            "time_within_radius_s,radius_m,duration_s,sentence_id,audio_start_s,audio_end_s,audio_completed,audio_placeholder," +
            "status,interrupt_reason,tracking_lost,tracking_lost_s,calibrated,calibrated_distance_m,test_mode,started_at";
        const string SamplesHeader = "participant,condition_code,block,trial,time_s,head_x,head_y,head_z,head_yaw_deg,tracked";

        // The byte order mark lets Excel recognise UTF-8
        static readonly Encoding Utf8 = new UTF8Encoding(true);

        readonly SessionInfo session;
        readonly List<string> savedRows = new List<string>();
        readonly StringBuilder samples = new StringBuilder();

        public string SummaryPath { get; }
        public string SamplesPath { get; }

        public static string DefaultFolder => Path.Combine(Application.persistentDataPath, "ExperimentData");

        public TelemetryLogger(SessionInfo session, string folder)
        {
            this.session = session;
            Directory.CreateDirectory(folder);

            string baseName = string.Format(CultureInfo.InvariantCulture, "P{0:000}_{1}_order{2:000}_{3:yyyyMMdd-HHmmss}",
                session.participant, session.codes, session.order, DateTime.Now);
            string name = baseName;
            for (int copy = 2; File.Exists(Summary(folder, name)) || File.Exists(Samples(folder, name)); copy++)
                name = baseName + "_" + copy;

            SummaryPath = Summary(folder, name);
            SamplesPath = Samples(folder, name);
            CreateNew(SummaryPath, SummaryHeader);
            CreateNew(SamplesPath, SamplesHeader);
        }

        static string Summary(string folder, string name) => Path.Combine(folder, name + "_summary.csv");
        static string Samples(string folder, string name) => Path.Combine(folder, name + "_samples.csv");

        static void CreateNew(string path, string header)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew))
            using (var writer = new StreamWriter(stream, Utf8))
                writer.Write(header + "\n");
        }

        public static bool HasEarlierData(int participant, string folder) =>
            Directory.Exists(folder) && Directory.GetFiles(folder, $"P{participant:000}_*_summary.csv").Length > 0;

        public void AddSample(char code, int block, int trial, float time, Vector3 head, float yaw, bool tracked)
        {
            samples.Append(string.Join(",", session.participant.ToString(CultureInfo.InvariantCulture), code.ToString(),
                I(block), I(trial), F(time), F(head.x), F(head.y), F(head.z), F(yaw), B(tracked))).Append('\n');
        }

        /// <summary>Saves the finished trial. Called after every pass.</summary>
        public void SaveTrial(IEnumerable<TrialRow> rows)
        {
            foreach (var row in rows) savedRows.Add(Format(row));
            WriteSummary(savedRows);
            FlushSamples();
        }

        /// <summary>
        /// Saves an unfinished trial in case the headset closes the application. If the trial goes on,
        /// the next SaveTrial call replaces these rows.
        /// </summary>
        public void SaveUnfinishedTrial(IEnumerable<TrialRow> rows)
        {
            var all = new List<string>(savedRows);
            foreach (var row in rows) all.Add(Format(row));
            WriteSummary(all);
            FlushSamples();
        }

        void WriteSummary(List<string> rows)
        {
            // Write a full copy first, so a crash while saving cannot destroy earlier trials
            string temporary = SummaryPath + ".tmp";
            File.WriteAllText(temporary, SummaryHeader + "\n" + string.Join("\n", rows) + "\n", Utf8);
            File.Copy(temporary, SummaryPath, true);
            File.Delete(temporary);
        }

        void FlushSamples()
        {
            if (samples.Length == 0) return;
            File.AppendAllText(SamplesPath, samples.ToString());
            samples.Clear();
        }

        string Format(TrialRow r) => string.Join(",",
            I(session.participant), r.conditionCode.ToString(), r.condition.ToString(), I(r.block), I(session.order), I(r.seed),
            I(r.trial), r.forward ? "forward" : "backward", r.animal, r.side.ToString().ToLowerInvariant(), F(r.animalX), F(r.animalZ),
            F(r.minCenter), F(r.minSurface), F(r.timeAtMin), F(r.meanSpeed), F(r.walked),
            F(r.timeNear), F(r.nearRadius), F(r.duration), r.sentence, F(r.audioStart), F(r.audioEnd), B(r.audioCompleted), B(r.audioPlaceholder),
            r.interrupted ? "interrupted" : "completed", r.interruptReason, B(r.trackingLost > 0f), F(r.trackingLost),
            B(!float.IsNaN(session.calibratedDistance)), F(session.calibratedDistance), B(session.testMode),
            r.startedAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));

        static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
        static string B(bool value) => value ? "1" : "0";
        // Empty cell when there is no value (never measured, or audio never started)
        static string F(float value) =>
            float.IsInfinity(value) || float.IsNaN(value) ? "" : value.ToString("0.000", CultureInfo.InvariantCulture);
    }
}
