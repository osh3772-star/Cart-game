using System;
using System.Linq;
using UnityEngine;

namespace KartUnity.Garage
{
    public sealed class GarageRig : MonoBehaviour
    {
        public int Driver {get; private set;}
        public int Vehicle {get; private set;}
        public Transform[] Wheels {get; private set;}
        public Transform[] Forks {get; private set;}
        public Transform Bars {get; private set;}
        public float Bank {get; private set;}
        public bool Bike => Vehicle==3||Vehicle==4;
        public StarDrive Hover {get; private set;}
        public Transform geometry;
        public GameObject pilot;
        public GameObject body;
        Quaternion[] wheel0,fork0;
        Quaternion bars0;
        float[] angles,radii;
        float steering;
        public void Bind(int driver, int vehicle){
            Driver=driver;
            Vehicle=vehicle;
            Hover=body.GetComponent<StarDrive>();
            if(Hover){
                Wheels=Forks=Array.Empty<Transform>();
                Hover.Bind();
                ResetPose();
                return;
            }
            var all=body.GetComponentsInChildren<Transform>(true);
            Wheels=all.Where(t=>t.name.Contains("Wheel_")&&!t.GetComponent<MeshFilter>()).ToArray();
            Forks=all.Where(t=>t.name.Contains("Steer_Front_")&&!t.GetComponent<MeshFilter>()).ToArray();
            Bars=all.Single(t=>t.name.Contains("Steering_Pivot")&&!t.GetComponent<MeshFilter>());
            if(Wheels.Length!=(Bike?2:4)||Forks.Length!=(Bike?1:2))throw new InvalidOperationException("Incomplete wheels");
            wheel0=Wheels.Select(w=>w.localRotation).ToArray();
            fork0=Forks.Select(w=>w.localRotation).ToArray();
            bars0=Bars.localRotation;
            angles=new float[Wheels.Length];
            radii=Wheels.Select(t=>geometry.InverseTransformPoint(t.position).y).ToArray();
            if(radii.Any(r=>r<.20f||r>.32f))throw new InvalidOperationException("Invalid wheel radius");
            ResetPose();
        }
        static readonly int PaintId=Shader.PropertyToID("_GaragePaint");
        MaterialPropertyBlock paint;
        MeshRenderer[] panels;
        public Color BodyColor {get; private set;}
        public void SetBodyColor(Color rgb){
            if(Vehicle!=0)return;
            BodyColor=rgb;
            if(panels==null)panels=body.GetComponentsInChildren<MeshRenderer>();
            if(paint==null)paint=new MaterialPropertyBlock();
            foreach(var part in panels){
                part.GetPropertyBlock(paint);
                paint.SetVector(PaintId,new Vector4(rgb.r,rgb.g,rgb.b,1));
                part.SetPropertyBlock(paint);
            }
        }
        public void ResetPose(){
            Bank=steering=0;geometry.localRotation=Quaternion.identity;geometry.localPosition=Vector3.zero;
            if(Hover){Hover.Rest(geometry);return;}
            for(int i=0;i<Wheels.Length;i++){angles[i]=0;Wheels[i].localRotation=wheel0[i];}
            for(int i=0;i<Forks.Length;i++)Forks[i].localRotation=fork0[i];
            Bars.localRotation=bars0;
        }
        // Forward speed in metres per second, steering in [-1,1] with positive values turning right.
        public void Tick(float speed,float input,float dt){
            float turn=Mathf.Clamp(input,-1,1);
            if(Hover){Bank=Hover.Tick(geometry,speed,turn,dt);return;}
            float maxSteer=Bike?Mathf.Lerp(14,5,Mathf.InverseLerp(1,22,Mathf.Abs(speed))):25;
            steering=Mathf.MoveTowards(steering,turn*maxSteer,145f*dt);
            for(int j=0;j<Wheels.Length;j++){
                angles[j]=Mathf.Repeat(angles[j]+speed*dt/radii[j]*Mathf.Rad2Deg,360);
                Wheels[j].localRotation=wheel0[j]*Quaternion.AngleAxis(angles[j],Vector3.right);
            }
            for(int j=0;j<Forks.Length;j++)Forks[j].localRotation=fork0[j]*Quaternion.AngleAxis(steering,Vector3.forward);
            Bars.localRotation=bars0*Quaternion.AngleAxis(Bike?steering:-steering*2.1f,Vector3.forward);
            if(!Bike)return;
            float limit=Vehicle==3?33:28;
            float accel=turn*Mathf.Min(Mathf.Abs(speed)*11,88)*Mathf.Deg2Rad*Mathf.Abs(speed);
            float target=-Mathf.Clamp(Mathf.Atan2(accel,9.81f)*Mathf.Rad2Deg,-limit,limit);
            Bank=Mathf.Lerp(Bank,target,1-Mathf.Exp(-dt*8f));
            geometry.localRotation=Quaternion.AngleAxis(Bank,Vector3.forward);
            // Pivot about the tyre contact line. The lateral shift follows the rounded tread.
            geometry.localPosition=Vector3.up*(Vehicle==3?.115f:.10f)*(1-Mathf.Cos(Bank*Mathf.Deg2Rad));
        }
    }
}
