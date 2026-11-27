using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class CourseStateVerification
{
    static int assertions;
    static void Check(bool value, string name)
    {
        assertions++;
        if (!value) throw new Exception(name);
    }
    static void Near(double value, double expected, string name) => Check(Math.Abs(value - expected) < .000001, name);
    static CourseResult Result(int score = 1010000) => new CourseResult {
        score = score, exScore = 300, noteCount = 100, counts = new[] { 100,0,0,0,0 },
        maxCombo = 100, accuracy = 100, xAccuracy = 100, timingCount = 2, delay = 10, deviation = 5
    };
    public static void Main(string[] args)
    {
        try { Verify(args[0]); Console.WriteLine("PASS: " + assertions + " course state assertions, no Unity/game launch."); }
        catch (Exception error) { Console.WriteLine("FAIL: " + error); Environment.ExitCode = 1; }
    }
    static void Verify(string project)
    {
        var library = new JavaScriptSerializer().Deserialize<CourseLibrary>(File.ReadAllText(
            Path.Combine(project,"Assets/StreamingAssets/Courses/courses.json")));
        Check(library.courses.Length == 24, "24 source menu courses");
        foreach (var source in library.courses)
        {
            var course = source.ForProfile(0,0);
            var run = new CourseRun(course);
            Near(run.Health, course.horizon ? course.life + course.regen : 100, "entry health " + course.id);
            Check(run.CanPause, "first song pause available");
            Check(!run.Advance(), "cannot advance unplayed song");
            for (int i = 0; i < course.songs.Length; i++)
            {
                Check(run.Index == i && run.Track.id == course.songs[i].id && run.Track.difficulty == course.songs[i].difficulty,
                    "source track order " + course.id);
                var chart = new Chart { total=1, notes=new[] { new Note { kind=0,lane=0,time=0,index=0 } } };
                var play = new PlaySession(chart);
                play.onJudge = (note,judge,timing,sound) => run.Judge(judge,false);
                play.Update(0,1,1,false);
                Check(play.Complete && play.Score == 1010000, "actual perfect judgement");
                run.Finish(CourseResult.Capture(play,"test","OPENING",run.Health));
                run.Finish(Result());
                Check(run.results.Count == i + 1, "finish is idempotent");
                double health = run.Health;
                run.Judge(Judge.Failed,false);
                Near(run.Health,health,"results cannot receive extra judgements");
                if (i + 1 < course.songs.Length) {
                    Check(run.Advance(), "continue to next song");
                    Check(!run.CanPause, "later course songs cannot pause/retry");
                    Near(run.Health,health + (course.horizon ? course.regen : 0),"life carry with source regen");
                }
                else { Check(run.Status == CourseStatus.Cleared,"last song clears course"); Check(!run.Advance(),"cleared course cannot advance"); }
            }
            Check(run.TotalScore == course.songs.Length * 1010000,"sum actual scores");
            Check(run.Overall().counts[0] == course.songs.Length,"overall counters");
            Check(run.Overall().maxCombo == 1,"overall maximum is not sum");
            var failure = new CourseRun(course);
            for (int i = 0; i < 10000 && failure.Status == CourseStatus.Running; i++) failure.Judge(Judge.Failed,false);
            Check(failure.Status == CourseStatus.Failed && failure.Health == 0,"life depletion " + course.id);
            failure.Finish(Result(100));
            Check(!failure.Advance(),"failed course stops " + course.id);
        }
        var normal = new CourseRun(library.courses.First(course => course.id == "class1v"));
        normal.Judge(Judge.Critical,false); Near(normal.Health,100.4,"normal critical gain");
        normal.Judge(Judge.Great,false); Near(normal.Health,100.68,"normal great gain");
        normal.Judge(Judge.Good,false); Near(normal.Health,100.84,"normal good gain");
        normal.Judge(Judge.Failed,false); Near(normal.Health,80.84,"first miss");
        normal.Judge(Judge.Failed,false); Near(normal.Health,62.84,"miss chain");
        normal.Judge(Judge.ACritical,true); Near(normal.Health,63.04,"hold gains halved");
        normal.Judge(Judge.Failed,true); Near(normal.Health,53.04,"hold misses halved and chain reset");
        normal.RestartSong(); Near(normal.Health,100,"first song retry resets health");
        normal.Abandon(); Check(normal.Status == CourseStatus.Abandoned && !normal.Advance(),"quit cannot become clear");
        var horizon = new CourseRun(library.courses.First(course => course.id == "horizon1v"));
        horizon.Judge(Judge.Critical,false); Near(horizon.Health,300,"horizon critical loss is zero");
        horizon.Judge(Judge.Great,true); Near(horizon.Health,295,"horizon hold loss is not halved");
        horizon.Judge(Judge.Good,false); Near(horizon.Health,290,"horizon good loss");
        horizon.Judge(Judge.Failed,false); Near(horizon.Health,280,"horizon failed loss");
        horizon.RestartSong(); Near(horizon.Health,300,"horizon retry does not add regen twice");
        var bloodGate = library.courses.First(course => course.id == "scarlettrial1");
        Near(bloodGate.ForProfile(16999,0).life,100,"blood gate lower tier");
        Near(bloodGate.ForProfile(17000,0).life,75,"blood gate threshold");
        Near(bloodGate.ForProfile(21500,0).life,10,"blood gate highest tier");
        Near(bloodGate.ForProfile(21500,0).regen,0,"blood gate regen");
        var trial = library.courses.First(course => course.id == "scarlettrial2");
        Near(trial.ForProfile(0,0).life,1200,"blood trial rating clamp");
        Near(trial.ForProfile(21500,4).life,630,"blood trial death multiplier");
        Near(trial.ForProfile(20000,8).life,1320,"blood trial low rating deaths");
        Check(trial.ForProfile(0,0).losses.SequenceEqual(new[] { 0d,1,5,25 }),"blood trial source losses");
        var aggregate = new CourseRun(library.courses[0]);
        aggregate.Finish(Result(100)); aggregate.Advance();
        var second = Result(200); second.delay = 30; second.deviation = 15;
        aggregate.Finish(second);
        var summary = aggregate.Overall();
        Near(summary.delay,20,"merged timing mean");
        Near(summary.deviation,15,"merged standard deviation");
        Check(summary.score == 300 && summary.exScore == 600 && summary.maxCombo == 100,"summary arithmetic");
    }
}
