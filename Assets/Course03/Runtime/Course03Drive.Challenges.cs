using UnityEngine;
using static UnityEngine.Mathf;
using static KartUnity.Courses.CourseChallenges;

namespace KartUnity.Courses
{
    public partial class Course03Drive
    {
        // Progress belongs to one kart. Leave shared scenery intact in split screen.
        int touched, stamps, forestChain, trail, centred;
        public int Shortcuts { get; private set; }
        public int TrailMarks => trail;
        bool enteredTrail, pageDraft;
        float currentMetres, leafMetres, furthest;
        bool closeShave;
        float openedAt;
        public float TreasureAge => stamps==3 && course.Tour && course.Tour.number==3 ? SimTime-openedAt : 0;
        public int RouteRewards { get; private set; }
        public int TargetsReached { get; private set; }

        void BeginCircuit()
        {
            enteredTrail=pageDraft=false;
            centred=trail=touched=stamps=forestChain=0;
            currentMetres=leafMetres=furthest=0;
            closeShave=false;
        }

        void Award(string text,Color colour,float seconds=0,float kick=4f)
        {
            RouteRewards++;
            Cue(KartCue.Marker);
            if(seconds>0)
            {
                Boost(seconds,topSpeed*.23f,kick);
                fovKick=Max(fovKick,3);
            }
            if(humanInput || showHud) Flash(text,colour,1.1f);
            if(Application.isPlaying) Course03Fx.Burst(transform.position+Vector3.up,colour,16,2.4f,.19f,.47f,2);
        }

        void Challenge(float previous,float time,bool press,bool wasFlying)
        {
            int n=course.Tour.number;
            if(!LapStarted) return;
            if(wasFlying && !Airborne && pageDraft)
            {
                // A paper gate has its own tailwind, never a trick credit.
                pageDraft=false;
                if(!trick && !Spinning && Speed>0) Boost(.38f,topSpeed*.12f,2);
            }
            if(n==10 && wasFlying && !Airborne && (Spinning || Speed<=0 || !trick)) forestChain=0;
            // Only count new metres. Reversing over leaves or the current cannot farm rewards.
            float step=Distance-Max(furthest,previous);
            if(step<=0 || step>5 || Speed<=0 || Distance-previous>5) return;
            furthest=Distance;
            if(Spinning) return;
            bool Cross(float at)=>previous<at && Distance>=at;
            var cut=course.Tour.Cut;
            if(cut.Enabled && Distance>=cut.Split && previous<=cut.Join)
            {
                if(Cross(cut.Split)) enteredTrail=cut.Inside(Distance,Lateral);
                if(enteredTrail && trail<3 && Cross(cut.Gate(trail)) && Abs(Lateral-cut.X(Distance))<cut.Half-.63f &&
                   !Airborne && (n!=11 || Submerged))
                {
                    trail++;
                    Cue(KartCue.Marker);
                    if(Abs(Lateral-cut.X(Distance))<.58f) centred++;
                    if(Application.isPlaying)
                        Course03Fx.Burst(transform.position+Vector3.up*.5f,StarColor,6,1.6f,.2f,.25f,1.8f);
                    if(trail==3)
                    {
                        Shortcuts++;
                        float boost=n==6?1.34f:n==9?1.68f:n==1?0:n==11?.53f:.42f;
                        // Rub a rail and the line is still shorter. Hold all
                        // three stars under the chassis for a stronger exit.
                        if(centred==3) boost+=.29f;
                        if(boost>0) Boost(boost,topSpeed*.23f,(n==6 || n==9?6:3)+(centred==3?1.15f:0));
                    }
                }
            }
            if(n==2)
            {
                if(Submerged && InCurrent(Distance,Lateral)) currentMetres+=step;
                if(Cross(CurrentEnd) && currentMetres>=CurrentGoal && touched==0)
                {
                    touched=1;
                    Award("달빛 물살 완주!",BalloonColor,1.05f);
                }
            }
            if(n==3)
            {
                int bit=Distance<360?1:2;
                if(Cross(360)) leafMetres=0;
                if((stamps&bit)==0 && Drifting && TourStage.Apex(Distance,Lateral))
                {
                    leafMetres+=step;
                    if(leafMetres>=4.5f)
                    {
                        stamps|=bit;
                        if(stamps==3) openedAt=SimTime;
                        driftCharge+=.49f;
                        Award(stamps==3?"보물상자 열기 성공!":"단풍 열쇠 1 / 2",HoneyColor,stamps==3?.97f:0);
                    }
                }
            }
            if(n==5)
            {
                if(Cross(TourStage.Rock))
                {
                    float clearance=Abs(Lateral-TourStage.RockX(time));
                    closeShave=clearance>=1.86f && clearance<3.92f;
                }
                if(Cross(TourStage.Rock+4) && closeShave && touched==0 && !Slowed && !Rocket && immunity<=0)
                {
                    touched=1;
                    Award("아슬아슬 바위 돌파!",BalloonColor,1.13f);
                }
            }
            if(n==10 && wasFlying && !Airborne)
            {
                if(trick && ++forestChain==3) Award("세 번 연속 착지!",StarColor,1.35f,6);
            }
            // The low trail has one small acceleration strip after the pods.
            // The boardwalk still requires two windmills for its longer boost.
            if(n==9 && Cross(HillFork.Runout) && Abs(Lateral-HillFork.DraftX)<=HillFork.DraftHalf)
                Boost(.97f,topSpeed*.23f,5.1f);
            var list=For(n);
            for(int i=0;i<list.Length;i++)
            {
                var target=list[i];
                int bit=1<<i;
                if((touched&bit)!=0) continue;
                if(target.kind==Kind.Music)
                {
                    if(!press || Abs(Distance-target.station)>BeatWindow) continue;
                }
                else if(!Cross(target.station)) continue;
                touched|=bit; // reversing across a marker never pays out twice
                if(Abs(Lateral-target.lane)>target.reach || (target.Dive && !Submerged) ||
                   (target.Air && (!Gliding || Abs(glideHeight+.95f-target.height)>2.52f))) continue;
                if(target.kind==Kind.Mailbox && stamps==0) continue;
                TargetsReached++;
                stamps++;
                switch(target.kind)
                {
                    case Kind.Letter:
                        Award("편지를 왼쪽 우체통으로!",StarColor);
                        break;
                    case Kind.Mailbox:
                        Award("배달 성공!",RocketColor,1.28f,7);
                        break;
                    case Kind.Bubble:
                        shieldRemaining=Max(shieldRemaining,6f);
                        Award("개울의 보호막!",BalloonColor);
                        break;
                    case Kind.Page:
                        pageDraft=true;
                        Award("종이비행기 · 착지 가속 준비!",StarColor,.63f);
                        break;
                    case Kind.Music:
                        Award(stamps==3?"앙코르!":"박자 성공  "+stamps+" / 3",RocketColor,stamps==3?1.35f:.53f);
                        break;
                    case Kind.Star:
                        if(i==0) lift=Max(lift,.75f);
                        StarGates++;
                        Award(stamps==2?"별자리 완성!":"별바람!",StarColor,stamps==2?1.12f:.65f);
                        break;
                    case Kind.Pinwheel:
                        if((touched&3)==3 && stamps==2) Award("바람개비 두 개!",HoneyColor,1.15f);
                        else Award("바람개비  1 / 2",HoneyColor);
                        break;
                    case Kind.Kite:
                        lift=Max(lift,1.6f);
                        Award("연을 따라 상승!",HoneyColor,.78f);
                        break;
                    case Kind.Pearl:
                        Award("진주 발견 · 조개를 찾아요!",BalloonColor,.55f);
                        break;
                    case Kind.Shell:
                        Award(stamps==2?"바다와 하늘 완주!":"조개 활공!",RocketColor,stamps==2?1.44f:.56f,6);
                        break;
                }
            }
        }

        string CourseHint()
        {
            if(!course.Tour || !LapStarted) return null;
            float s=Distance;
            switch(course.Tour.number)
            {
                case 1:
                    if(s>127 && s<163) return "오른쪽 편지를 받아요";
                    if(s<227 && stamps==1) return "왼쪽 우체통에 배달";
                    break;
                case 2:
                    if(Submerged && s<CurrentEnd)
                    {
                        if(currentMetres>=CurrentGoal) return "물살 성공! 출구에서 가속";
                        if(s<CurrentStart) return "푸른 물살을 따라가세요";
                        return (InCurrent(s,Lateral)?"물살 속  ":"물살로 이동  ")+FloorToInt(currentMetres)+" / "+CurrentGoal+" m";
                    }
                    break;
                case 3:
                    if(s>278 && s<343 && (stamps&1)==0) return "왼쪽 낙엽에서 드리프트!";
                    if(s>358 && s<418 && (stamps&2)==0) return "오른쪽 낙엽에서 드리프트!";
                    break;
                case 4:
                    if(Submerged && s<115) return "오른쪽 비눗방울 · 보호막";
                    break;
                case 5:
                    if(s>252 && s<291) return "바위 옆을 스치면 가속!";
                    break;
                case 6:
                    if(s>56 && s<92) return "오른쪽 활공 · 왼쪽 아이템";
                    break;
                case 7:
                    foreach(var beat in For(7))
                        if(s>beat.station-32 && s<beat.station+BeatWindow)
                            return s<beat.station-BeatWindow?"건반에서 드리프트 키":"지금! 드리프트 키";
                    break;
                case 8:
                    if(Gliding && s<451) return "활공 · 오른쪽 별 고리";
                    if(Gliding && s<477) return "활공 · 왼쪽 별 고리";
                    break;
                case 9:
                    if(s>70 && s<109) return "왼쪽 아이템 · 오른쪽 바람개비";
                    if(s>=109 && s<156 && Lateral>0) return "나무 데크에서 바람개비 두 개!";
                    if(s>321 && s<356) return "왼쪽 활공 · 오른쪽 내리막";
                    break;
                case 10:
                    if(forestChain>0 && s<346 && !Airborne) return "연속 착지  "+forestChain+" / 3";
                    break;
                case 11:
                    if(Submerged && s<167) return "잠수 · 왼쪽 진주를 잡아요";
                    if(Gliding && s<477) return Lateral>0?"활공 · 조개 고리를 통과하세요":"활공 · 오른쪽 조개 고리";
                    break;
            }
            return null;
        }
    }
}
