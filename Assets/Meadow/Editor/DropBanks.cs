using KartUnity.Courses;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        bool Gap(float s, int side, float margin = 0) => CourseDrop.Open(route.CourseId, s, side, margin);

        // Cut the terrain under the exposed deck, including the otherwise solid
        // mesh under the forest and the high pasture. Evaluated at import only.
        float Ravine(float s, V p, float original)
        {
            foreach (var edge in CourseDrop.For(route.CourseId))
            {
                float a = edge.Exposure(s);
                if (a == 0) continue;
                float x = V.Dot(p - route.Sample(s), Right(s)) * edge.Side;
                float depth = Ease(2.8f, 5.65f, x) * (1 - Ease(11, 20, x));
                return original - a * depth * (Forest ? 5.4f : 4.8f);
            }
            return original;
        }

        // The open edge retains a hand-painted lip, but no drivable grass,
        // invisible shoulder or guardrail spans the gap.
        void CutBank(InkMesh m, float s, float e, int side)
        {
            V A(float t, float x) => At(t, side * (route.HalfWidth(t) + x));
            V a = A(s, 0), b = A(e, 0);
            V c = A(e, CourseDrop.Shoulder), d = A(s, CourseDrop.Shoulder);
            void Face(V p, V q, V r, V t, int rgb)
            {
                if (side > 0) m.Face(p, q, r, t, rgb);
                else m.Face(p, t, r, q, rgb);
            }
            int wall = Sky ? 0x413774 : Hollow ? 0x424064 : Forest ? 0x604237 : Island ? 0xBC6947 : 0x814B39;
            Face(a, b, c, d, wall);
            float depth = (Outing || Sky) ? .46f : Island ? 15 : 6.2f;
            V drop = up * depth;
            // Underside of the lip catches the light. Darker strakes below it
            // read as depth both in the chase camera and during the catch.
            int trim = Sky ? 0xFFDC80 : Hollow ? 0x8A89CE : Island ? 0xFFBD73 : 0xCA8654;
            int shade = Sky ? 0x221C51 : Hollow ? 0x2C2A58 : Island ? 0x854431 : 0x412D38;
            void Band(float y, float z, int color) =>
                Face(d-up*y, c-up*y, c-up*z, d-up*z, color);
            Band(0, .18f, wall);
            Band(.18f, .26f, trim);
            Band(.26f, Min(depth, 1.19f), shade);
            if (depth > 1.19f)
            {
                Band(1.19f, 1.28f, trim);
                Band(1.28f, 2.21f, wall);
                Band(2.21f, depth, shade);
            }
            // Edge of the shoulder before and after the opening.
            if (!Gap(s - (e-s)*.5f, side))
                Face(A(s,1.45f), d, d-drop, A(s,1.45f)-drop, wall);
            if (!Gap(e + (e-s)*.5f, side))
                Face(c, A(e,1.45f), A(e,1.45f)-drop, c-drop, wall);
        }

        void DropProtection(InkMesh timber)
        {
            if (CourseDrop.For(route.CourseId).Length == 0) return;
            var warnings = new InkMesh();
            var rails = new InkMesh();
            var markings = new InkMesh();
            DangerMarks(warnings, markings, timber);
            SafetyRails(rails);
            var signs = Register(warnings.Bake("Drop warnings"), false, true);
            var paint = Register(markings.Bake("Drop markings"), false, false);
            paint.transform.SetParent(signs.transform, false);
            route.BindDropLayers(signs, Register(rails.Bake("Safety rails"), false, true));
        }

        void SafetyRails(InkMesh m)
        {
            // A continuous double rail follows the bank and closes the same
            // openings used for rescue. The existing fence ends stay in place.
            int post = Sky ? 0x514389 : Hollow ? 0x393552 : Island ? 0xA15A36 : bark;
            int stripe = Sky ? 0x89E9FF : Hollow ? 0xF7BD5A : Island ? 0x33BCC2 :
                Forest || Ranch ? 0xF2C078 : Festival ? 0xF7695D : 0x55C5AA;
            foreach (var edge in CourseDrop.For(route.CourseId))
            {
                int bays = CeilToInt((edge.End-edge.Start+1)/2.1f);
                V Point(int i)
                {
                    float s = Lerp(edge.Start-.62f, edge.End+.62f, i/(float)bays);
                    return At(s,edge.Side*(route.HalfWidth(s)+.17f));
                }
                for (int i=0; i<=bays; ++i)
                {
                    V p = Point(i);
                    m.Rod(p-up*.17f,p+up*.97f,.143f,.116f,post,8);
                    m.Rod(p+up*.77f,p+up*.91f,.146f,.146f,cream,8);
                    m.Oval(p+up*.985f,V.one*.148f,i%3==0?gold:stripe,8,4);
                    if (i==bays) continue;
                    V q = Point(i+1);
                    m.Beam(p+up*.32f,q+up*.32f,.141f,.132f,post);
                    m.Beam(p+up*.691f,q+up*.691f,.188f,.184f,stripe);
                    m.Beam(p+up*.798f,q+up*.798f,.157f,.045f,cream);
                }
            }
        }

        void DangerMarks(InkMesh m, InkMesh paint, InkMesh timber)
        {
            const int coral = 0xF85544, dark = 0x3D2946, light = 0xFFED98;
            foreach (var edge in CourseDrop.For(route.CourseId))
            {
                int side = edge.Side;
                V P(float s,float x,float h) => At(s,side*(route.HalfWidth(s)+x),h);
                // High-contrast diagonal enamel and recurring inboard arrows.
                int segments = CeilToInt((edge.End-edge.Start)/1.3f);
                for (int i = 0; i < segments; i++)
                {
                    float a = Lerp(edge.Start,edge.End,i/(float)segments);
                    float b = Lerp(edge.Start,edge.End,(i+1f)/segments);
                    V p = P(a,-.76f,.042f), q = P(b,-.76f,.042f);
                    V r = P(b-.51f,.04f,.042f), t = P(a-.51f,.04f,.042f);
                    int color = i%2 == 0 ? light : coral;
                    if (side > 0) paint.Face(p,q,r,t,color);
                    else paint.Face(t,r,q,p,color);
                    m.Beam(P(a,.09f,-.1f),P(b,.09f,-.1f),.24f,.16f,i%2 == 0 ? dark : coral);
                    if (i%5 != 2) continue;
                    foreach (int sign in new[]{-1,1})
                    {
                        V tip = P(a,-1.61f,.034f), heel = P(a,-1.3f,.034f);
                        V wing = P(a+sign*.7f,-.95f,.034f), inner = P(a+sign*.43f,-.95f,.034f);
                        if (side == sign) paint.Face(tip,wing,inner,heel,light);
                        else paint.Face(heel,inner,wing,tip,light);
                    }
                }
                // The warning can be read from either direction. Set it back
                // from the opening so it cannot mask a falling kart.
                foreach (int dir in new[]{-1,1})
                {
                    float end = dir < 0 ? edge.Start : edge.End;
                    V foot = P(end+dir*.5f,.32f,.06f);
                    for (int i = 0; i < 4; ++i)
                        m.Rod(foot+up*(.31f*i-.12f),foot+up*(.31f*i+.19f),.176f,.176f,i%2==0?coral:cream,10);
                    m.Oval(foot+up*1.19f,V.one*.236f,gold,10,6);
                    float s = end+dir*4.8f;
                    V basePoint = P(s,1.01f,.05f);
                    V sign = basePoint + up*2.12f;
                    Quaternion look = Quaternion.LookRotation(Flat(route.Forward(s-6)) * -dir);
                    Quaternion tilt = look * Quaternion.Euler(0,0,45);
                    m.Rod(basePoint-up*.34f,sign,.107f,.09f,dark);
                    m.Box(sign,new V(1.27f,1.27f,.177f),dark,tilt);
                    m.Box(sign,new V(1.13f,1.13f,.196f),gold,tilt);
                    m.Box(sign+up*.16f,new V(.177f,.532f,.216f),dark,look);
                    m.Oval(sign-up*.266f,V.one*.153f,dark,10,6);
                    if (!Ranch) continue;
                    for (int j=0; j<=6; ++j)
                    {
                        V Post(int k) => P(end+dir*(k*2+.45f),.32f+k*.52f,0);
                        V p = Post(j);
                        timber.Rod(p-up*.72f,p+up*.98f,.159f,.149f,bark);
                        if (j<6) timber.Beam(p+up*.61f,Post(j+1)+up*.61f,.15f,.19f,cream);
                    }
                }
            }
        }
    }
}
