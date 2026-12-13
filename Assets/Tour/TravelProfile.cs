using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    // Metres measured on the same centreline as the road importer, CPU and lap gates.
    // An unset interval is dry. A signed takeoff lane leaves the other side on the road.
    public readonly struct TravelProfile
    {
        public readonly int Number;
        public readonly float Start, End, Lip, Centre, Half, Kick, Span;
        public const float Run=8;
        public bool Water => End>Start;
        public bool Flight => Lip>0;
        public bool Ocean => Number==11;
        public float Level => Ocean?0:-.24f;
        TravelProfile(int n,float start=0,float end=0,float lip=0,float centre=0,float half=5.86f,
                      float kick=5.2f,float span=84f)
        {
            Number=n; Start=start; End=end; Lip=lip; Centre=centre; Half=half; Kick=kick; Span=span;
        }
        public static TravelProfile For(int n) => n switch
        {
            2=>new TravelProfile(2,143,245),
            4=>new TravelProfile(4,73,159),
            6=>new TravelProfile(6,lip:92,centre:2.98f,half:2.66f,kick:4.35f,span:60),
            8=>new TravelProfile(8,lip:432,span:89),
            9=>new TravelProfile(9,lip:356,centre:-2.97f,half:2.67f,kick:4.85f,span:66),
            11=>new TravelProfile(11,124,218,450,kick:5.75f,span:67),
            _=>default
        };

        // These are actual lake beds. The coastal channel is baked into the island guide.
        public float Basin(float s)
        {
            if(!Water || Ocean) return 0;
            return SmoothStep(0,1,Clamp01(Min(s-Start,End-s)/(Number==2?28f:22.5f)));
        }
        public float Bed => Number==2?-4.48f:-4.78f;
        public float Depth(float s,float roadY) => s>Start && s<End ? Max(0,Level-roadY) : 0;
        public float Ramp(float s,float x)
        {
            if(!Flight || s>Lip || s<Lip-Run) return 0;
            float side=Centre==0?1:SmoothStep(0,1,InverseLerp(Half,Half-.78f,Abs(x-Centre)));
            float u=InverseLerp(Lip-Run,Lip,s);
            return .68f*u*u*side;
        }
        public bool InAirspace(float s) => Flight && s>Lip && s<Lip+Span;
    }
}
