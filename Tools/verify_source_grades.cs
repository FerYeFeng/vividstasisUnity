using System;
using VividUnity;

public static class VerifySourceGrades
{
    public static void Main()
    {
        // Golden boundaries from gml_GlobalScript_grade_shit.gml.
        int[] boundaries = { 1, 600000, 800000, 850000, 900000, 950000, 980000, 990000, 1000000, 1004000, 1008000, 1009000, 1010000 };
        string[] grades = { "E", "D", "C", "B", "A", "AA", "S", "S+", "SS", "SS+", "V", "V+", "VS" };
        try
        {
            Check(RhythmApp.Grade(0) == "", "unplayed chart");
            for (int i = 0; i < boundaries.Length; i++)
            {
                Check(RhythmApp.Grade(boundaries[i]) == grades[i], "boundary " + boundaries[i]);
                if (i > 0) Check(RhythmApp.Grade(boundaries[i] - 1) == grades[i - 1], "below boundary " + boundaries[i]);
            }
            Console.WriteLine("PASS: source score grade thresholds, including SS at 1,000,000 and V+ at 1,009,000.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: " + error); Environment.ExitCode = 1; }
    }
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
