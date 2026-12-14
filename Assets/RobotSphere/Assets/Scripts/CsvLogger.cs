using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Incremental CSV logger with the same columns as writeResults / packResult in run_embodiment_task.m.
/// The header is written when the file is created (like the empty table MATLAB writes at the start),
/// then one line is appended and flushed to disk after every trial, so a crash loses at most one trial.
///
/// File: <persistentDataPath>/data_exp/sub-<ID>_<yyyyMMdd_HHmmss>.csv
/// (persistentDataPath is the folder Unity is always allowed to write in, on PC and on the headset.)
/// </summary>
public class CsvLogger : IDisposable
{
    public static readonly string[] Columns =
    {
        "subject", "block", "trial", "embodiment", "category", "perspective",
        "shownDigit", "correctDigit", "response", "rt", "correct", "timeout",
        "confidence", "isCatch", "catchResp", "catchCorrect", "catchRT", "catchConfidence"
    };

    public string FilePath { get; }
    private StreamWriter writer;

    private static string DataFolder => Path.Combine(Application.persistentDataPath, "data_exp");
    private const string LastSubjectKey = "LastSubject";

    /// <summary>
    /// Next participant number: "01", "02", ... = highest number already used on this device + 1.
    /// We look at the data files AND at a number saved in PlayerPrefs (small settings Unity keeps
    /// between two launches), so numbers are not reused even if the CSV files are moved away.
    /// </summary>
    public static string NextSubject()
    {
        int last = PlayerPrefs.GetInt(LastSubjectKey, 0);
        if (Directory.Exists(DataFolder))
            foreach (string file in Directory.GetFiles(DataFolder, "sub-*.csv"))
            {
                Match m = Regex.Match(Path.GetFileName(file), @"^sub-(\d+)_");
                if (m.Success && int.TryParse(m.Groups[1].Value, out int n))
                    last = Math.Max(last, n);
            }

        int next = last + 1;
        PlayerPrefs.SetInt(LastSubjectKey, next);
        PlayerPrefs.Save();
        return next.ToString("00", CultureInfo.InvariantCulture);
    }

    public CsvLogger(string subject)
    {
        string dir = DataFolder;
        Directory.CreateDirectory(dir);                          // like mkdir if it does not exist
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        FilePath = Path.Combine(dir, $"sub-{subject}_{timestamp}.csv");

        writer = new StreamWriter(FilePath, false, new UTF8Encoding(false)) { AutoFlush = true };
        writer.WriteLine(string.Join(",", Columns));
    }

    /// <summary>Appends one row: same order and content as packResult(subj, block, idx, tr, r).</summary>
    public void WriteTrial(string subject, string block, int idx, Trial tr, TrialResult r)
    {
        string[] values =
        {
            Text(subject), block, idx.ToString(CultureInfo.InvariantCulture),
            tr.emb, tr.cat, tr.persp,
            Num(tr.digit), Num(r.correctDigit), Num(r.resp), Num(r.rt), Num(r.correct), Bool(r.timeout),
            Num(r.confidence), Bool(tr.isCatch), r.catchResp,
            Num(r.catchCorrect), Num(r.catchRT), Num(r.catchConfidence)
        };
        writer.WriteLine(string.Join(",", values));
    }

    public void Dispose()
    {
        writer?.Dispose();
        writer = null;
    }

    // InvariantCulture = always a "." as decimal separator, even on a French Windows (otherwise 0,523 breaks the CSV).
    private static string Num(double v) =>
        double.IsNaN(v) ? "NaN" : v.ToString("0.######", CultureInfo.InvariantCulture);

    private static string Bool(bool b) => b ? "1" : "0";

    // Quote free text (the participant ID) in case it contains a comma or a quote.
    private static string Text(string s) =>
        s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
