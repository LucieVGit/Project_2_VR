using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the trial lists exactly like buildTraining / buildMain in run_embodiment_task.m.
/// "static" = you call it without creating an object: TrialListBuilder.BuildTraining().
/// </summary>
public static class TrialListBuilder
{
    // P.embodiments and P.category in MATLAB
    public static readonly string[] Embodiments = { "robot_humanoid", "robot_nonhumanoid" };
    public static readonly string[] Categories  = { "humanoid", "nonhumanoid" };

    /// <summary>
    /// 2 robot types x 4 (You6, You9, Other6, Other9) = 8 normal trials
    /// + 2 catch trials (humanoid/You/6 and non-humanoid/Other/9) = 10, shuffled.
    /// </summary>
    public static List<Trial> BuildTraining()
    {
        var trials = new List<Trial>();
        string[] persp = { "You", "You", "Other", "Other" };
        int[] digit    = { 6, 9, 6, 9 };

        for (int f = 0; f < Embodiments.Length; f++)
            for (int k = 0; k < 4; k++)
                trials.Add(new Trial(Embodiments[f], Categories[f], persp[k], digit[k], false));

        trials.Add(new Trial(Embodiments[0], Categories[0], "You",   6, true));
        trials.Add(new Trial(Embodiments[1], Categories[1], "Other", 9, true));

        Shuffle(trials);                       // trials = trials(randperm(numel(trials)))
        return trials;
    }

    /// <summary>
    /// 2 embodiments x (5 You + 5 Other) = 20 trials. Digits counterbalanced within each embodiment
    /// (5 sixes / 5 nines over its 10 trials, split randomly between You and Other), shuffled,
    /// then nCatch random trials are marked as catch trials.
    /// </summary>
    public static List<Trial> BuildMain(int nCatch)
    {
        var trials = new List<Trial>();
        for (int e = 0; e < Embodiments.Length; e++)
        {
            int[] dYou, dOth;
            if (Random.value < 0.5f) { dYou = new[] { 6, 6, 6, 9, 9 }; dOth = new[] { 6, 6, 9, 9, 9 }; }
            else                     { dYou = new[] { 6, 6, 9, 9, 9 }; dOth = new[] { 6, 6, 6, 9, 9 }; }

            for (int k = 0; k < 5; k++)        // P.nRepPerPersp = 5 (the digit vectors above have 5 values)
            {
                trials.Add(new Trial(Embodiments[e], Categories[e], "You",   dYou[k], false));
                trials.Add(new Trial(Embodiments[e], Categories[e], "Other", dOth[k], false));
            }
        }
        Shuffle(trials);

        // catchIdx = randperm(numel(mainTrials), P.nCatch)
        var indices = new List<int>();
        for (int i = 0; i < trials.Count; i++) indices.Add(i);
        Shuffle(indices);
        for (int k = 0; k < Mathf.Min(nCatch, trials.Count); k++)
            trials[indices[k]].isCatch = true;

        return trials;
    }

    /// <summary>Fisher–Yates shuffle: the C# equivalent of x(randperm(numel(x))).</summary>
    public static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);    // int version: max is exclusive -> 0..i
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
