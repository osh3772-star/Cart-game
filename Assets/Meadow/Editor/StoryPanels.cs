using System;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Station and lateral are metres on the driving line. Height is an absolute
        // ground datum, independent of nearby banked roads, bridges and drops.
        [Serializable] class Stop
        {
            public string id;
            public float station, lateral, height, approach, scale;
        }

        Material print;
        const int coffee=0x482B32, paper=0xFFF8EF, cedar=0x965536;
        static readonly V front=V.back;

        void Story(Stop[] stops)
        {
            if(stops==null) return;
            foreach(var stop in stops)
            {
                float s=stop.station;
                V p=At(s,stop.lateral);
                p.y=stop.height;
                var root=Node(stop.id);
                var gaze=V.ProjectOnPlane(p-t.Sample(s-stop.approach),up);
                root.SetPositionAndRotation(p,Quaternion.LookRotation(gaze));
                root.localScale=V.one*stop.scale;
                var m=new InkMesh();
                switch(stop.id)
                {
                    case "C001": Guardian(m,root); break;
                    case "S007": Clearing(m); break;
                    case "S010": Treasure(m,root); break;
                    case "S015": TileHouse(m); break;
                    case "S012": Dispatch(m); break;
                    case "S016": LampTable(m); break;
                    case "C010-A": case "C010-B": case "C010-C": Watchers(m,root,s); break;
                    case "C046": Gallery(m,root); break;
                    case "S002": Books(m,root); break;
                    case "S005": PicnicTable(m); break;
                    case "S004": Stage(m,root); break;
                    case "S014-A": case "S014-B": Booth(m,root,stop.id=="S014-B"); break;
                    case "C045":
                        m.Rod(-up,up*3+V.forward*.11f,.14f,.14f,coffee);
                        Panel(root,"C045 badge",up*4.1f,3.72f,3.72f,826,653,508,508);
                        break;
                    default: throw new ArgumentException("Unknown decoration "+stop.id);
                }
                Part(stop.id+" relief",m,root);
            }
        }

        // Orthographic artwork stays single-sided. No inferred backs, camera-facing
        // scripts or mirrored text. Coordinates are in pixels from the top left.
        void Panel(Transform parent,string key,V center,float w,float h,int x,int y,int width,int height)
        {
            if(!print)
            {
                print=new Material(Shader.Find("Unlit/Transparent Cutout")){
                    name="Screen print",mainTexture=Source<Texture2D>("Assets/Tour/StoryPanels.png")};
                ctx.AddObjectToAsset("Print",print);
            }
            Vector2 UV(int a,int b)=>new Vector2((x+width*a)/2048f,1-(y+height*b)/2048f);
            V u=V.right*(w*.5f),v=up*(h*.5f);
            var mesh=new Mesh{name=key,
                vertices=new[]{center-u-v,center-u+v,center+u+v,center+u-v},
                uv=new[]{UV(0,1),UV(0,0),UV(1,0),UV(1,1)},
                triangles=new[]{0,1,2,0,2,3}};
            mesh.RecalculateNormals();
            Layer(key,mesh,print,parent,false);
        }
    }
}
