using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        // Shape transitions on the existing station grid. Keep the timing gates, lower
        // bridge approaches and fixed jump lips aligned with the course definition.
        void Contour(float s,V tangent,ref V point,ref float bank)
        {
            float Crest(float start,float end)
            {
                float u=InverseLerp(start,end,s);
                return .5f-.5f*Cos(2*PI*u);
            }
            V side=V.Cross(up,tangent).normalized;
            if(Lake)
            {
                // Up onto the pier, then skim across the water, with a left kink off the quay.
                point.y+=2.18f*Crest(51,133)+1.38f*Crest(397,464);
                point-=side*3.35f*Crest(401,463);
            }
            else if(Valley)
            {
                point.y+=2.38f*Crest(153,231);
                point+=side*(2.15f*Crest(219,259)-3.07f*Crest(290,342));
            }
            else if(Hollow)
            {
                // Dip between the mine workings. Keep the full clearance at the crossing.
                point.y-=2.94f*Crest(399,470);
                point+=side*3.9f*Crest(397,459);
            }
            else if(Picnic)
            {
                // Two garden terraces before the path curls back under the start bridge.
                point.y+=3.1f*Crest(197,285)+1.34f*Crest(270,325);
                bank+=.09f*Crest(209,281)-.058f*Crest(272,323);
            }
            else if(Festival)
            {
                float bowl=Crest(145,198);
                point.y+=1.04f*bowl;
                bank+=.105f*bowl;
            }
            else if(Sky)
            {
                // Tilt into the outer orbit and flatten before the star gates.
                bank+=.157f*Crest(214,284)-.102f*Crest(278,340);
            }
            else if(Ranch)
            {
                point-=side*3.65f*Crest(261,347);
                bank-=.062f*Crest(267,336);
            }
            else if(Forest)
            {
                point+=side*4.21f*Crest(403,468);
                point.y+=1.75f*Crest(418,468);
            }
            else
            {
                // Give beginners room to correct before passing beneath the start line.
                point.y+=2.36f*Crest(135,218);
                point+=side*(3.08f*Crest(209,263)-2.94f*Crest(287,344));
            }
            if(Lake || Valley)
            {
                var travel=Courses.TravelProfile.For(Lake?2:4);
                float w=travel.Basin(s);
                point.y=Lerp(point.y,travel.Bed,w);
                bank*=1-w;
            }
        }
    }
}
