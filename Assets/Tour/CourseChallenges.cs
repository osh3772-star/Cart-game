using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    // The course builder and the moving driver read the same marker positions.
    public static class CourseChallenges
    {
        public const string SealFinish="Collectible enamel", HoopFinish="Flight enamel";
        public enum Kind { Letter, Mailbox, Bubble, Page, Music, Star, Kite, Pearl, Shell, Pinwheel }
        public readonly struct Target
        {
            public readonly Kind kind;
            public readonly float station, lane, height, reach;
            public Target(Kind kind,float station,float lane,float height,float reach)
            {
                this.kind=kind; this.station=station; this.lane=lane; this.height=height; this.reach=reach;
            }
            public bool Air => kind==Kind.Page || kind==Kind.Star || kind==Kind.Kite || kind==Kind.Shell;
            public bool Dive => kind==Kind.Pearl || kind==Kind.Bubble;
        }
        static readonly Target[] letters={
            new Target(Kind.Letter,163,2.27f,1.51f,2.34f),
            new Target(Kind.Mailbox,227,-2.36f,1.66f,2.45f)};
        static readonly Target[] bubbles={new Target(Kind.Bubble,115,2.46f,1.65f,2.24f)};
        static readonly Target[] books={new Target(Kind.Page,115,1.36f,3.91f,2.63f)};
        static readonly Target[] music={
            new Target(Kind.Music,73,0,0,5.95f), new Target(Kind.Music,165,0,0,5.95f),
            new Target(Kind.Music,359,0,0,5.95f)};
        static readonly Target[] stars={
            new Target(Kind.Star,451,1.9f,4.61f,2.84f),
            new Target(Kind.Star,477,-1.35f,4.19f,2.88f)};
        static readonly Target[] kites={
            new Target(Kind.Pinwheel,126,5.94f,1.47f,1.78f),
            new Target(Kind.Pinwheel,156,4.68f,1.47f,1.62f),
            new Target(Kind.Kite,374,-1.46f,3.83f,2.83f)};
        static readonly Target[] reef={
            new Target(Kind.Pearl,167,-1.96f,1.63f,2.72f),
            new Target(Kind.Shell,477,1.51f,4.22f,2.93f)};
        public static Target[] For(int n)=>n switch {
            1=>letters,4=>bubbles,6=>books,7=>music,8=>stars,9=>kites,11=>reef,
            _=>System.Array.Empty<Target>()
        };
        public const int CurrentGoal=29;
        public const float CurrentStart=161,CurrentEnd=227;
        public static float CurrentX(float station)=>2.67f*Cos((station-CurrentStart)*PI/32);
        public static bool InCurrent(float s,float x)=>s>CurrentStart && s<CurrentEnd && Abs(x-CurrentX(s))<=1.76f;
        public const float BeatWindow=5.6f;
        public static bool OnKeys(float s)
        {
            foreach(var beat in music)
                if(Abs(s-beat.station)<BeatWindow+1) return true;
            return false;
        }
    }
}
