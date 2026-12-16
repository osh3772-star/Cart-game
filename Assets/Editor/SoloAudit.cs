using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using KartUnity.Game;
using Medal = KartUnity.Game.TimeTrial.Medal;

public static class SoloAudit
{
    static void Check(bool condition, string note)
    {
        if (!condition) throw new InvalidOperationException("Solo progression: " + note);
    }

    static void Cups()
    {
        var visited = new HashSet<string>();
        for (int c = 0; c < CupRun.Count; c++)
        for (int l = 0; l < 3; l++)
        {
            var run = new CupRun(c,l);
            int driver = 1, vehicle = 3, paint = 123;
            run.KeepOpponent(1,ref driver,ref vehicle,ref paint);
            Check(!run.Advance() && !run.Score(new[]{0,0,2,3}) && !run.Score(new[]{0,1,2,-1}),"roster");
            for (int i = 0; i < CupRun.Rounds; i++)
            {
                Check(run.Round == i && CourseCatalog.Find(run.Course) != null,"course missing");
                visited.Add(run.Course);
                driver = 4; vehicle = paint = 0;
                run.KeepOpponent(1,ref driver,ref vehicle,ref paint);
                Check(driver == 1 && vehicle == 3 && paint == 123,"opponent changed");
                int[] order = { i, (i+1)%4, (i+2)%4, (i+3)%4 };
                Check(run.Score(order) && !run.Score(order),"duplicate points");
                Check(run.Advance() == (i < 3),"next race");
            }
            Check(run.Complete && run.Rank(3) == 1 && run.Rank(2) == 4,"tied standings");
            for (int i = 0; i < 4; i++) Check(run.Total[i] == 45,"total");
        }
        Check(visited.Count == 11, "tour coverage");
        for (int i = 0; i < 3; i++)
            Check(CourseCatalog.Find(SoloSeries.LessonCourse(i)) != null, "lesson");
    }

    static TrialTape.Frame Pose(float t) => new TrialTape.Frame(
        new Vector3(14f*t,.1f,-2f*t),Quaternion.Euler(0,45*t,0),14f,.55f);

    static void Ghost(float finish)
    {
        var tape = new TrialTape(4,8,Pose(0));
        for (float t = .037f; t < finish; t += .037f) tape.Sample(t,Pose(t),false);
        tape.Sample(finish,Pose(finish),true);
        tape.Sample(finish+.2f,Pose(finish+.2f),false);
        Check(tape.Duration == finish && tape.Count == Mathf.CeilToInt(finish * 10) + 1,"sampling");
        using (var data = new MemoryStream())
        {
            tape.Write(data,3,1);
            TrialTape Read(int course, int laps, float best)
            { data.Position = 0; return TrialTape.Read(data,course,laps,best); }
            var replay = Read(3,1,finish);
            Check(replay != null && replay.Vehicle == 8 && replay.Driver == 4, "identity");
            foreach (float t in new[] {0,.05f,.13f,.211f,finish-.001f,finish,finish+.3f})
            {
                var f = replay.At(t);
                var p = Pose(Mathf.Min(t,finish));
                Check(Vector3.Distance(f.pos,p.pos)<.002f && Quaternion.Angle(f.rotation,p.rotation)<.1f,"ghost alignment " + t);
            }
            Check(Read(2,1,finish)==null && Read(3,3,finish)==null && Read(3,1,finish+.1f)==null,"stale ghost");
            data.Position = 28; data.Write(BitConverter.GetBytes(float.NaN),0,4);
            Check(Read(3,1,finish)==null,"invalid position");
            data.SetLength(12);
            Check(Read(3,1,finish)==null,"short file");
        }
    }

    public static void Run()
    {
        Cups();
        foreach (var course in CourseCatalog.Courses)
        {
            float prior = 0;
            for (int i = 1; i <= 9; i++)
            {
                float gold = TimeTrial.Target(course.id,i,Medal.Gold);
                Check(gold > prior && TimeTrial.Award(course.id,i,0)==Medal.None,"target " + course.id);
                float silver = TimeTrial.Target(course.id,i,Medal.Silver);
                float bronze = TimeTrial.Target(course.id,i,Medal.Bronze);
                Check(Mathf.Abs(gold*1.06f-silver)<.012f && Mathf.Abs(gold*1.15f-bronze)<.012f, $"medal ratios {course.id} {i}");
                Check(TimeTrial.Award(course.id,i,gold)==Medal.Gold &&
                    TimeTrial.Award(course.id,i,gold+.01f)==Medal.Silver &&
                    TimeTrial.Award(course.id,i,silver)==Medal.Silver &&
                    TimeTrial.Award(course.id,i,silver+.01f)==Medal.Bronze &&
                    TimeTrial.Award(course.id,i,bronze)==Medal.Bronze &&
                    TimeTrial.Award(course.id,i,bronze+.01f)==Medal.None,$"medal thresholds {course.id} {i} {gold} {silver} {bronze}");
                prior = gold;
            }
        }
        Check(GameUi.Time(59.999f)=="1:00.00", "minute carry");
        Check(TimeTrial.Target("course02",2,Medal.Bronze) == 44.51f &&
              TimeTrial.Award("course02",2,38.7f*1.15f)==Medal.Bronze,"38.7 s x 115% cutoff");
        Ghost(2.3f);
        Ghost(23.061f);
        Debug.Log("SOLO_AUDIT_PASS 9 cups, 99 targets, exact and fractional finishes, stale/corrupt ghost data");
    }
}
