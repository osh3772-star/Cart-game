using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Courses
{
    // One owner per stage, shared by all cameras. The lagoon can have both surfaces.
    public sealed class SkyTideCourse : MonoBehaviour
    {
        Mesh ramp, water;
        Material launchPaint, poolPaint;
        Transform[] school;
        V[] anchors;
        Quaternion[] bearings;
        static readonly int FinPhase=Shader.PropertyToID("_FinPhase");

        public static SkyTideCourse Mount(Course03Track track, TourStage stage)
        {
            TravelProfile route=stage.Travel;
            if(!route.Flight && !route.Water) return null;
            var root=new GameObject("Wind and water");
            root.transform.SetParent(stage.transform,false);
            var owner=root.AddComponent<SkyTideCourse>();
            if(route.Flight) owner.Ribbon(track,route,false);
            if(route.Water)
            {
                owner.Ribbon(track,route,true);
                owner.PlaceSchool(track,route);
            }
            return owner;
        }

        void Ribbon(Course03Track track,TravelProfile profile,bool pool)
        {
            bool ocean=pool && profile.Ocean;
            int count=ocean?1:pool?156:32;
            // Split launches taper over only 78 cm. Subdivide those shoulders
            // so their rendered edge follows the height the tyres sample.
            int width=ocean?2:pool?5:profile.Centre==0?17:41;
            var vertices=new V[(count+1)*width];
            var uv=new Vector2[vertices.Length];
            var indices=new int[count*(width-1)*6];
            int p=0;
            for(int i=0;i<=count;i++)
            {
                float u=i/(float)count;
                float s=pool?Lerp(profile.Start,profile.End,u):profile.Lip-TravelProfile.Run*(1-u);
                V side=V.Cross(V.up,track.Forward(s)).normalized;
                for(int j=0;j<width;j++)
                {
                    float v=j/(width-1f);
                    float x=pool?Lerp(-9.71f,9.71f,v):profile.Centre+profile.Half*(v*2-1);
                    V point=track.Sample(s)+side*x;
                    point.y=pool?profile.Level:track.SurfaceHeight(s,x)+profile.Ramp(s,x)+.051f;
                    if(ocean) point=new V((v*2-1)*470,0,(u*2-1)*470);
                    int a=i*width+j;
                    vertices[a]=transform.InverseTransformPoint(point);
                    uv[a]=new Vector2(pool?x:(v*2-1)*5.84f,u);
                    if(i==count || j==width-1) continue;
                    indices[p++]=a; indices[p++]=a+width; indices[p++]=a+1;
                    indices[p++]=a+1; indices[p++]=a+width; indices[p++]=a+width+1;
                }
            }
            // Give the sloping takeoff a closed lip and sides. The driving surface
            // follows TravelProfile exactly, including the tapered shoulder on splits.
            if(!pool)
            {
                int edgeCount=count*2+width-1;
                int top=vertices.Length;
                System.Array.Resize(ref vertices,top+2*(edgeCount+1));
                System.Array.Resize(ref uv,vertices.Length);
                System.Array.Resize(ref indices,p+edgeCount*6);
                for(int k=0;k<=edgeCount;k++)
                {
                    int at=k<=count?k*width:k<count+width?count*width+k-count:
                        (edgeCount-k)*width+width-1;
                    float u=uv[at].y,x=profile.Centre+uv[at].x*profile.Half/5.84f;
                    float s=profile.Lip-TravelProfile.Run*(1-u);
                    var bottom=vertices[at];
                    bottom.y-=profile.Ramp(s,x)+.093f;
                    int a=top+2*k;
                    vertices[a]=vertices[at]; vertices[a+1]=bottom;
                    uv[a]=new Vector2(k,-.01f);
                    uv[a+1]=new Vector2(k,-.4f);
                    if(k==0) continue;
                    indices[p++]=a-2; indices[p++]=a; indices[p++]=a+1;
                    indices[p++]=a+1; indices[p++]=a-1; indices[p++]=a-2;
                }
            }
            var go=new GameObject(pool?"Waterline":"Glide ramp");
            go.transform.SetParent(transform,false);
            var mesh=new Mesh{name=go.name,vertices=vertices,uv=uv,triangles=indices};
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var paint=new Material(Resources.Load<Shader>("SkyTide/Surface"));
            paint.SetFloat("_Pool",!pool?0:ocean?2:1);
            if(!pool)
            {
                paint.SetFloat("_Route",profile.Number);
                paint.SetFloat("_WriteDepth",1);
                paint.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Geometry+1;
            }
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=paint;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            if(pool) {water=mesh; poolPaint=paint;}
            else {ramp=mesh; launchPaint=paint;}
        }

        void PlaceSchool(Course03Track track,TravelProfile profile)
        {
            var fish=Resources.Load<GameObject>("SkyTide/Tangerine");
            int count=profile.Ocean?30:18;
            var block=new MaterialPropertyBlock();
            school=new Transform[count]; anchors=new V[count]; bearings=new Quaternion[count];
            for(int i=0;i<count;i++)
            {
                int shoal=i/3, member=i%3;
                float s=Lerp(profile.Start+23,profile.End-24,shoal/(count/3f-1))+member*1.23f;
                V f=track.Forward(s);
                float x=(shoal%2==0?1:-1)*(7.19f+.59f*member);
                var a=school[i]=Instantiate(fish,transform,false).transform;
                var paint=a.GetComponentInChildren<MeshRenderer>();
                paint.sharedMaterial=SkyTideRig.Enamel;
                block.SetFloat(FinPhase,1+Repeat(i*1.77f,PI*2));
                paint.SetPropertyBlock(block);
                float h=Min(profile.Level-.78f,track.Sample(s).y+1.92f+.64f*Sin(i*1.45f));
                anchors[i]=track.Sample(s)+V.Cross(V.up,f).normalized*x;
                anchors[i].y=h;
                bearings[i]=Quaternion.LookRotation(V.ProjectOnPlane(f,V.up))*Quaternion.Euler(0,shoal%3==0?180:0,0);
                a.localScale=V.one*(member==0?1.09f:.71f);
            }
            Swim(0);
        }

        public void Swim(float time)
        {
            if(school==null) return;
            for(int i=0;i<school.Length;i++)
            {
                int group=i/3;
                float speed=.84f+.12f*Sin(group*3.2f);
                float a=time*speed+group*2.74f-(i%3)*.38f;
                // A staggered shoal follows a closed path. The derivative gives
                // the heading at the turn instead of swimming backwards.
                var offset=new V(.52f*Cos(a),.251f*Sin(a*2),1.71f*Sin(a));
                var tangent=new V(-.52f*Sin(a),.502f*Cos(a*2),1.71f*Cos(a));
                var swivel=Quaternion.LookRotation(tangent)*Quaternion.Euler(0,5*Sin(time*8.46f+i),9*Cos(a));
                school[i].SetPositionAndRotation(anchors[i]+bearings[i]*offset,bearings[i]*swivel);
            }
        }

        void OnDestroy()
        {
            void Release(Object o)
            {
                if(!o) return;
                if(Application.isPlaying) Destroy(o);
                else DestroyImmediate(o);
            }
            Release(ramp); Release(water); Release(launchPaint); Release(poolPaint);
        }
    }
}
