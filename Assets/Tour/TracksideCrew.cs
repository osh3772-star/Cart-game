using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    public sealed class TracksideCrew : MonoBehaviour
    {
        public int number;
        public static readonly float[] Stations={110,364,320,346,292,179,208,383,408,259};
        Vector3 rest;
        Transform head,left,right;

        public static Vector3 Anchor(Course03Track track,int n)
        {
            float s=Stations[n-1];
            float x=new[]{-10.6f,-10.8f,10.8f,-10.9f,-7.52f,9.6f,-10.8f,9.5f,10.9f,8.8f}[n-1];
            Vector3 f=Vector3.ProjectOnPlane(track.Forward(s),Vector3.up).normalized;
            Vector3 p=track.Sample(s)+Vector3.Cross(Vector3.up,f)*x;
            p.y=track.SurfaceHeight(s,x)+(n==5?2.42f:n==6?2.6f:n==8?2.4f:n==10?2.05f:1.04f);
            return p;
        }

        public static TracksideCrew Place(Course03Track track,Transform parent)
        {
            var crew=Instantiate(Resources.Load<TracksideCrew>("Crew/"+track.CourseId),parent,false);
            int n=crew.number;
            float s=Stations[n-1];
            Vector3 p=Anchor(track,n);
            crew.transform.SetPositionAndRotation(p,Quaternion.LookRotation(Vector3.ProjectOnPlane(p-track.Sample(s-12),Vector3.up)));
            crew.transform.localScale=Vector3.one*(n==5?1.36f:2.08f);
            crew.Bind();
            return crew;
        }

        public void Bind()
        {
            rest=transform.localPosition;
            head=transform.Find("Head");
            left=transform.Find("Left");
            right=transform.Find("Right");
        }

        public void Pose(float time)
        {
            float beat=time*(number==7?9f:4f)+number;
            bool flying=number==2 || number==5 || number==6 || number==8;
            float rise=flying?.39f*Sin(beat*.7f):number==1 || number==3?.32f*Max(0,Sin(beat)):0;
            transform.localPosition=rest+Vector3.up*rise;
            head.localRotation=Quaternion.Euler(number==7?8*Sin(beat*2):0,13*Sin(beat*.47f),6*Cos(beat));
            if(number==7)
            {
                left.localRotation=Quaternion.Euler(-12+22*Sin(beat),0,0);
                right.localRotation=Quaternion.Euler(-12-22*Sin(beat),0,0);
            }
            else
            {
                float a=flying?34*Sin(beat*(number==6?4:2)):21*Sin(beat);
                left.localRotation=Quaternion.Euler(0,0,-a);
                right.localRotation=Quaternion.Euler(0,0,flying?a:18-a);
            }
        }
    }
}
