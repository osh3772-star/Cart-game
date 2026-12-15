using KartUnity.Courses;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using Species=KartUnity.Courses.TourMotion.Species;
using Actor=KartUnity.Courses.TourMotion.Actor;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Named, local-space pivots. Only the parts that articulate independently
        // cost a renderer. Details such as cheeks and catch lights are baked in.
        sealed partial class Creature
        {
            const int cream=0xFFF2D0,eye=0x392436,rose=0xFF998D,honey=0xFFBB35,chestnut=0x8A5039;
            readonly TourBuilder scene;
            readonly Transform anchor;
            readonly string name;
            readonly Actor actor;
            readonly InkMesh skin=new InkMesh();
            static readonly int[] sides={-1,1};

            Transform Bone(string label,V point,InkMesh part,Transform parent=null,bool cast=true)
            {
                string key=name+" "+label;
                var tr=scene.Layer(key,part.Bake(key),scene.enamel,parent?parent:actor.body,cast);
                tr.localPosition=point;
                return tr;
            }

            void Face(InkMesh head,Transform pivot,V c,float gap,float r,bool smile=true)
            {
                var pupils=new InkMesh();
                foreach(int side in sides)
                {
                    V p=V.right*(gap*side);
                    pupils.Oval(p,new V(.86f,1.19f,.7f)*r,eye,10,6);
                    pupils.Oval(p+new V(.16f,.46f,.606f)*r,V.one*(.322f*r),0xFFFFF5,7,4);
                    pupils.Oval(p+new V(-.28f,-.48f,.61f)*r,V.one*(.157f*r),cream,6,3);
                    head.Oval(c+p+new V(.59f*side,-1.22f,-.35f)*r,new V(1.18f,.59f,.51f)*r,rose,9,5);
                    if(!smile) continue;
                    V mouth=c+new V(0,-.76f,.98f)*r;
                    V basePoint=mouth+new V(side*.521f,-.38f,-.035f)*r;
                    head.Rod(mouth,basePoint,r*.112f,r*.108f,eye,6);
                    head.Rod(basePoint,mouth+new V(.97f*side,-.12f,-.08f)*r,r*.113f,r*.094f,eye,6);
                }
                actor.eyes=Bone("blink",c,pupils,pivot,false);
            }

            // Create a pivot before baking its mesh, so eye geometry can be
            // positioned in head space with one independent eyelid channel.
            Transform Head(V p)
            {
                actor.head=scene.Node(name+" neck",actor.body);
                actor.head.localPosition=p;
                return actor.head;
            }
            void Arm(int side,Transform joint)
            {
                if(side<0) actor.left=joint;
                else actor.right=joint;
            }
            void Tip(int side,Transform joint)
            {
                if(side<0) actor.leftTip=joint;
                else actor.rightTip=joint;
            }

            public Creature(TourBuilder builder,Actor rig,Transform placement,string id)
            {
                scene=builder; actor=rig; anchor=placement; name=id;
                actor.body=scene.Node(id+" spine",anchor);
                switch(rig.kind)
                {
                    case Species.PostBee: case Species.Bat: case Species.Butterfly: case Species.Swift: Flyer(); break;
                    case Species.Mallard: Duck(); break;
                    case Species.Chipmunk: Squirrel(); break;
                    case Species.DrumCat: Drummer(); break;
                    case Species.SkyWhale: case Species.Porpoise: Cetacean(); break;
                    case Species.Lamb: Sheep(); break;
                    case Species.Owl: Owl(); break;
                    case Species.SandCrab: Crab(); break;
                }
                Bone("coat",V.zero,skin);
                actor.Pose(0);
            }
        }

        void Wildlife()
        {
            var cast=new System.Collections.Generic.List<Actor>();
            void Place(Species kind,float s,float x,float altitude,float size,float yaw=0,float tempo=1,bool plinth=false)
            {
                int index=cast.Count;
                var rig=new Actor {kind=kind,station=s,phase=Repeat(index*2.41f+s*.341f,2*PI),
                    tempo=tempo,side=x<0?-1:1};
                if(kind==Species.Porpoise)
                {
                    float breach=s<143?9.17f:s<220?9.73f:s<484?28.89f:29.45f;
                    rig.phase=Repeat(.825f-breach*tempo,3.35f);
                }
                cast.Add(rig);
                string key=kind.ToString()+" "+index;
                var place=Node(key);
                V ground=At(s,x);
                if(kind==Species.Mallard || kind==Species.Porpoise) ground.y=TravelProfile.For(n).Level;
                place.SetPositionAndRotation(ground+up*altitude,Face(s)*Q.Euler(0,180+yaw,0));
                place.localScale=V.one*size;
                if(plinth)
                {
                    Part(key+" perch",Habitat(kind,altitude/size,index),place);
                }
                new Creature(this,rig,place,key);
            }
            switch(n)
            {
                case 1:
                    Place(Species.PostBee,49,-7.19f,3.8f,1.05f,-18,1.35f);
                    Place(Species.PostBee,154,7.58f,4.08f,1.11f,21,1.47f);
                    Place(Species.PostBee,219,-7.69f,4.39f,1.18f,-34,1.26f);
                    Place(Species.PostBee,385,7.53f,4.18f,1.17f,37,1.69f);
                    break;
                case 2:
                    Place(Species.Mallard,154,8.06f,.11f,.88f,0,1.3f);
                    Place(Species.Mallard,157,7.92f,.061f,.51f,0,1.7f);
                    Place(Species.Mallard,159,7.95f,.054f,.46f,0,1.66f);
                    Place(Species.Mallard,230,-8.17f,.13f,1,-6,1.19f);
                    Place(Species.Mallard,234,-8.13f,.072f,.62f,5,1.54f);
                    Place(Species.Butterfly,277,-7.96f,3.68f,.91f,-21,1.29f);
                    break;
                case 3:
                    Place(Species.Chipmunk,73,8.33f,1.28f,1.03f,28,1,true);
                    Place(Species.Chipmunk,220,8.1f,1.05f,.84f,40,1.15f,true);
                    Place(Species.Chipmunk,313,-8.28f,1.42f,1.05f,-24,1.05f,true);
                    Place(Species.Chipmunk,421,8.19f,1.15f,1.12f,24,1.3f,true);
                    break;
                case 4:
                    Place(Species.Swift,63,0,6.1f,1.07f,0,1.35f);
                    Place(Species.Swift,190,.4f,5.85f,1.14f,0,1.46f);
                    Place(Species.Swift,414,.74f,6.94f,1.03f,0,1.27f);
                    break;
                case 5:
                    Place(Species.Bat,69,.75f,5.64f,.97f,0,1.12f);
                    Place(Species.Bat,72,.11f,6.56f,.74f,0,1.65f);
                    Place(Species.Bat,218,-.29f,5.91f,1,0,1.39f);
                    Place(Species.Bat,340,0,5.73f,.95f,0,1.23f);
                    Place(Species.Bat,465,-1,5.97f,.89f,0,1.68f);
                    break;
                case 6:
                    Place(Species.Butterfly,72,-7.77f,4.1f,1.12f,-27,1.69f);
                    Place(Species.Butterfly,103,-8.2f,4.27f,1.02f,-21,1.3f);
                    Place(Species.Butterfly,131,8.16f,4.8f,1.18f,20,1.27f);
                    Place(Species.Butterfly,259,7.92f,3.4f,.89f,38,1.49f);
                    Place(Species.Butterfly,312,-8.31f,3.86f,.93f,-18,1.48f);
                    Place(Species.Butterfly,471,8.27f,3.44f,.98f,14,1.52f);
                    break;
                case 7:
                    Place(Species.DrumCat,80,8.52f,1.16f,1.22f,32,PI,true);
                    Place(Species.DrumCat,170,-8.37f,1.47f,1.21f,-21,PI,true);
                    Place(Species.DrumCat,364,8.46f,1.42f,1.36f,25,PI,true);
                    break;
                case 8:
                    Place(Species.SkyWhale,110,-20.5f,6.29f,3.61f,-52,.6f);
                    Place(Species.SkyWhale,195,15.6f,5.68f,2.97f,61,.72f);
                    Place(Species.SkyWhale,446,-21.73f,8.37f,3.63f,-61,.71f);
                    Place(Species.SkyWhale,439,-15.2f,5.71f,1.94f,-51,.91f);
                    break;
                case 9:
                    Place(Species.Lamb,74,-8.48f,.87f,1.01f,-38,1.31f,true);
                    Place(Species.Lamb,146,-10.98f,.74f,1.11f,-29,1.27f,true);
                    Place(Species.Lamb,267,8.43f,.79f,1.22f,42,1.18f,true);
                    Place(Species.Lamb,374,9.97f,.88f,1.08f,33,1.46f,true);
                    break;
                case 10:
                    Place(Species.Owl,59,-7.62f,2.76f,1.13f,-32,1.08f,true);
                    Place(Species.Owl,188,7.97f,2.53f,1.22f,21,1.23f,true);
                    Place(Species.Owl,264,8.78f,2.89f,1.04f,33,1.03f,true);
                    Place(Species.Owl,371,-6.68f,2.17f,1.27f,-23,1.3f,true);
                    break;
                case 11:
                    Place(Species.SandCrab,28,8.52f,1.04f,1.02f,25,1.48f,true);
                    Place(Species.Porpoise,141,13.15f,0,1.37f,52,.69f);
                    Place(Species.Porpoise,146,-13.67f,0,1.19f,-55,.74f);
                    Place(Species.SandCrab,278,-8.58f,.92f,.93f,-28,1.6f,true);
                    Place(Species.Porpoise,481,16.38f,0,1.58f,46,.67f);
                    Place(Species.Porpoise,489,14.46f,0,1.21f,55,.78f);
                    Place(Species.SandCrab,519,8.51f,.84f,1,24,1.39f,true);
                    break;
            }
            stage.performance.actors=cast.ToArray();
        }
    }
}
