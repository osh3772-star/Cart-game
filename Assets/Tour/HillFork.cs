using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    // Both trails share the lap coordinate. A 1.95 m rise separates the boardwalk
    // from the low item route without letting projection jump across the median.
    public static class HillFork
    {
        public const float Start=96, Divide=108, Join=173, End=187;
        public const float Rise=1.95f;
        public const float Runout=153, DraftX=-5.27f, DraftHalf=1.36f;
        static float Window(float s,float a,float b,float c,float d)=>
            SmoothStep(0,1,InverseLerp(a,b,s)) * SmoothStep(1,0,InverseLerp(c,d,s));

        public static bool Active(float s)=>s>Start && s<End;
        public static float Extra(float s)=>2.53f*Window(s,Start,119,161,End);
        public static float Median(float s)=>1.89f*Window(s,Divide,121,159,Join);
        public static float Clearance(float s)=>3.19f*Window(s,Divide-4,118,162,Join+4);
        public static float Deck(float s)=>Rise*Window(s,114,137,141,166);
        public static float Height(float s,float x,float halfWidth)
            => Deck(s)*InverseLerp(-halfWidth/3,halfWidth/3,x);

        public static float KeepSide(float s,float lateral,float previous)
        {
            float keep=Clearance(s);
            if(keep<=0) return lateral;
            // Commit on entering the divider. Crossing traffic, rockets, bumps
            // and reversing all honour the same side until the grass tapers away.
            float sign=Abs(previous)<.01f?(lateral>0?1:-1):Sign(previous);
            return sign*Max(keep,sign*lateral);
        }

        public static float Aim(float s,int slot,float lane)
        {
            float right=5.88f-1.26f*Window(s,132,154,159,172);
            return Lerp(lane,slot%2==0?right:-5.47f,Window(s,82,116,160,190));
        }
    }
}
