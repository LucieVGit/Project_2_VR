using System;

/// <summary>
/// One trial of the list. C# version of the MATLAB struct
///   struct('emb',..., 'cat',..., 'persp',..., 'digit',..., 'catch',...)
/// built in buildTraining / buildMain (run_embodiment_task.m).
///
/// A "class" in C# is like a struct in MATLAB with named fields, plus functions that belong to it.
/// [Serializable] lets Unity show it in the Inspector if you ever put a Trial (or a List of them) in a field.
/// </summary>
[Serializable]
public class Trial
{
    public string emb;    // "robot_humanoid" | "robot_nonhumanoid"   (MATLAB: emb)
    public string cat;    // "humanoid"       | "nonhumanoid"         (MATLAB: cat)
    public string persp;  // "You"            | "Other"               (MATLAB: persp)
    public int digit;     // 6 or 9 -> logged as shownDigit           (MATLAB: digit)
    public bool isCatch;  // MATLAB: catch  ("catch" is a reserved word in C#, like in MATLAB)

    public Trial(string emb, string cat, string persp, int digit, bool isCatch)
    {
        this.emb = emb;
        this.cat = cat;
        this.persp = persp;
        this.digit = digit;
        this.isCatch = isCatch;
    }

    /// <summary>
    /// Same scoring rule as runTrial in MATLAB:
    ///   "You"   -> correctDigit = 15 - digit  (6 <-> 9)
    ///   "Other" -> correctDigit = digit
    /// </summary>
    public int CorrectDigit => persp == "You" ? 15 - digit : digit;
}

/// <summary>
/// What happened during one trial. C# version of the MATLAB struct "r" in runTrial
/// (+ the catch fields filled by runCatch). NaN = no value, exactly like in MATLAB.
/// </summary>
public class TrialResult
{
    public double resp = double.NaN;          // 6 or 9
    public double rt = double.NaN;            // seconds from the response screen onset
    public double correct = double.NaN;       // 1 / 0 (0 when timeout)
    public bool timeout = false;
    public double confidence = double.NaN;    // 1..9
    public string catchResp = "";             // "humanoid" | "nonhumanoid" | "timeout" | "" (not a catch trial)
    public double catchCorrect = double.NaN;
    public double catchRT = double.NaN;
    public double catchConfidence = double.NaN;
    public int correctDigit;
}
