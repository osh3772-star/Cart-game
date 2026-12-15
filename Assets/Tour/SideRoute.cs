using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    // A short parallel ribbon, parameterized by the original checkpoint metre.
    // U is positive toward the shortcut, X is the signed world-road offset.
    public readonly struct SideRoute
    {
        public readonly int Number, Side;
        public readonly float Start, End, Outside, Rise;
        public float Half => Number==10 ? 1.59f : (Outside>5f ? 1.97f : 1.8f);
        public float Entry => Number==10 ? 2.82f : 3.66f;
        public float Split => Start+5;
        public float Join => End-5;
        public float Distance => End-Start;
        public bool Enabled => End>Start;
        public bool Active(float s) => s>Start && s<End;
        public bool Divided(float s) => s>Split && s<Join;
        public bool UsesGround => Number==6 || Number==9;
        public bool Chooses(int slot) => (slot%2!=0)==UsesGround;
        public float Gate(int j) => Lerp(Split,Join,Number==8?.49f+.18f*j:Number==11?.16f+.20f*j:.24f+.26f*j);
        SideRoute(int n,float start,float end,float x,float rise)
        {
            Number=n; Start=start; End=end; Side=x<0?-1:1; Outside=Abs(x); Rise=rise;
        }

        public static SideRoute For(int number) => number switch
        {
            1=>new SideRoute(1,71,122,7.07f,.37f),
            2=>new SideRoute(2,282,326,-5.66f,.54f),
            3=>new SideRoute(3,183,225,-6.53f,.88f),
            4=>new SideRoute(4,165,218,-5.48f,.46f),
            5=>new SideRoute(5,207,259,3.82f,.88f),
            6=>new SideRoute(6,84,145,-3.56f,.33f),
            7=>new SideRoute(7,418,468,3.89f,.55f),
            8=>new SideRoute(8,487,542,-3.88f,.48f),
            9=>new SideRoute(9,348,399,6.38f,.76f),
            10=>new SideRoute(10,349,402,-2.88f,.4f),
            11=>new SideRoute(11,173,214,-3.8f,.26f),
            _=>default
        };

        // The nose and tail are flush with the through lane. The grass verge
        // drops 32 cm beyond the kerb; the outer bridge must clear it.
        float Blend(float s) => SmoothStep(0,1,Clamp01(Min(s-Start,End-s)/Min(18,Distance*.4f)));
        public float Centre(float s) => Lerp(Entry,Outside,Blend(s));
        public float Median(float s) => Centre(s)-Half;
        public float Margin(float s) => SmoothStep(0,1,Clamp01(Min(s-Split,Join-s)/6));
        public float X(float s) => Side*Centre(s);
        public bool Inside(float s,float x) => Active(s) && x*Side>Median(s) && x*Side<=Centre(s)+Half;

        public float Height(float s,float x)
        {
            if(!Active(s)) return 0;
            float u=x*Side;
            if(u<0) return 0;
            float v=u-Centre(s);
            if(Abs(v)>Half) return 0;
            float crest=Blend(s);
            float undulation=Number==3?.13f*Sin((s-Start)*.38f):Number==4?.072f*Cos(s*.75f):0;
            float level=(Rise+undulation)*crest;
            // Cancel only the off-road falloff outside the kerb, never the bank.
            level+=Course03Track.VergeDrop*InverseLerp(6,7.45f,u)*crest;
            return level*SmoothStep(0,1,InverseLerp(Half,Half-.42f,Abs(v)));
        }

        public float Contain(float s,float proposed,float previous,float lastX)
        {
            if(!Divided(s)) return proposed;
            // The previous *driving* coordinate selects a side even under knockback
            // and while reversing. At a taper the two lanes meet without a snap.
            bool cut=lastX*Side>Median(previous);
            float u=proposed*Side, wall=Median(s), clearance=.95f*Margin(s);
            if(cut) u=Clamp(u,wall+clearance,Centre(s)+Half-clearance);
            else u=Min(u,wall-clearance);
            return Side*u;
        }

        public float Aim(float s,float through,int slot)
        {
            // The last forest ledge launches fast karts toward the left fork.
            // Set up the through lane before takeoff so the landing clears its nose.
            float lead=Number==11?6:Number==8?10:Number==10 && !Chooses(slot)?28:20;
            if(!Enabled || s<Start-lead || s>End+12) return through;
            float t=SmoothStep(0,1,Clamp01(Min((s-Start+lead)/(lead+3),(End+12-s)/14)));
            if(Number==3 && Chooses(slot) && s>End-4) return through;
            float aim=Chooses(slot)?X(s):-Side*1.72f;
            if(Number==10 && !Chooses(slot)) aim+=1.15f*SmoothStep(1,0,InverseLerp(Split+6,Split+19,s));
            // Leave the glider lip completely free for the opposite line.
            if(UsesGround && !Chooses(slot)) return through;
            return Lerp(through,aim,t);
        }
    }
}
