using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Game;
using KartUnity.Online;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using Object=UnityEngine.Object;
using static UnityEngine.Mathf;

// Independent of driving speed: probe the edges and center of the playable
// ribbon against the animated geometry at 48 non-synchronous samples.
public static class MotionAudit
{
    static void Require(bool value,string message)
    {
        if(!value) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        bool backfaces=Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces=true;
        int total=0,errors=0;
        try
        {
            foreach(var entry in CourseCatalog.Courses)
            {
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(entry.id));
                var track=Object.FindFirstObjectByType<OnlineRace>().course;
                var stage=TourStage.Mount(track);
                var motion=stage.performance;
                Require(motion && motion.actors.Length>0,"Missing actors "+entry.id);
                if(stage.number==4) Require(motion.express.train && motion.express.wheels.Length==6,"Locomotive rig missing");
                if(stage.number==5) Require(motion.lines.Length==4,"Ore trains missing");
                var moving=new List<Transform>();
                int count=0;
                void Register(Transform root)
                {
                    foreach(var piece in root.GetComponentsInChildren<MeshFilter>())
                    {
                        var go=new GameObject(piece.name){layer=28};
                        go.transform.SetParent(piece.transform,false);
                        go.AddComponent<MeshCollider>().sharedMesh=piece.sharedMesh;
                        count++;
                    }
                    moving.AddRange(root.GetComponentsInChildren<Transform>());
                }
                foreach(var actor in motion.actors) Register(actor.body.parent);
                if(stage.number==4) Register(motion.express.train);
                if(stage.number==7)
                {
                    Require(motion.gondolas.Length==12,"Festival gondolas missing");
                    Register(motion.gondolas[0].parent);
                }
                if(stage.number==11)
                {
                    Require(motion.shells.Length==3,"Missing pearl beds");
                    foreach(var shell in motion.shells) Register(shell.fan.parent);
                }
                if(stage.number==5)
                    foreach(var line in motion.lines) foreach(var cart in line.carts) Register(cart);
                var tank=stage.GetComponentInChildren<SkyTideCourse>();
                int fish=0;
                if(tank)
                foreach(Transform part in tank.transform)
                {
                    if(!part.name.StartsWith("Tangerine")) continue;
                    fish++;
                    var mesh=part.GetComponentInChildren<MeshFilter>();
                    var mat=part.worldToLocalMatrix*mesh.transform.localToWorldMatrix;
                    Require(mat.MultiplyVector(V.forward).normalized.z>.999f &&
                            mesh.sharedMesh.bounds.extents.z>mesh.sharedMesh.bounds.extents.x,
                            "The tail must bend about the local forward axis "+part.name);
                    var block=new MaterialPropertyBlock();
                    mesh.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                    Require(block.GetFloat("_FinPhase")>0,"Missing swim phase "+entry.id);
                    Register(part);
                }
                Require(fish==(stage.number==11?30:stage.Travel.Water?18:0),"Missing school "+entry.id);
                var a=new Matrix4x4[moving.Count];
                stage.Pose(7.65f);
                for(int j=0;j<a.Length;j++) a[j]=moving[j].localToWorldMatrix;
                var poses=new Dictionary<Transform,Quaternion>();
                foreach(var actor in motion.actors)
                    foreach(var joint in actor.body.GetComponentsInChildren<Transform>())
                        if(joint!=actor.body) poses[joint]=joint.localRotation;
                stage.Pose(17.83f);
                foreach(var actor in motion.actors)
                {
                    bool animated=false;
                    foreach(var joint in actor.body.GetComponentsInChildren<Transform>())
                        if(joint!=actor.body && Q.Angle(poses[joint],joint.localRotation)>.1f) animated=true;
                    Require(animated,"No independent joint motion "+entry.id+" "+actor.kind+" at "+actor.station);
                }
                int changes=0;
                for(int j=0;j<a.Length;j++) if(a[j]!=moving[j].localToWorldMatrix) changes++;
                Require(changes>motion.actors.Length,"Missing secondary animation "+entry.id);
                stage.Pose(7.65f);
                for(int j=0;j<a.Length;j++)
                    Require(a[j]==moving[j].localToWorldMatrix,"Non-deterministic animation "+entry.id+" "+moving[j].name);

                var probes=new List<(float station,V centre,Q rot,V target)>();
                for(float s=.3f; s<track.Length;s+=.92f)
                {
                    V f=track.Forward(s),r=V.Cross(V.up,f).normalized;
                    float w=track.HalfWidth(s)-.98f;
                    void Probe(float x)
                    {
                        var q=Q.LookRotation(f,track.SurfaceNormal(s,x));
                        V p=track.Sample(s)+r*x;
                        p.y=track.SurfaceHeight(s,x)+stage.Jump.Height(s,x)+stage.Travel.Ramp(s,x);
                        probes.Add((s,p+q*V.up*.94f,q,p+V.up*2.43f-V.ProjectOnPlane(f,V.up).normalized*4.8f));
                    }
                    Probe(w); Probe(-w);
                    if(!track.HasFork || !HillFork.Active(s)) Probe(0);
                    if(stage.Cut.Divided(s)) Probe(stage.Cut.X(s)+(stage.Cut.Half-.95f)*stage.Cut.Side);
                }
                var hits=new Collider[8];
                var seen=new HashSet<string>();
                for(int step=0;step<48;step++)
                {
                    float time=step*.7234f;
                    stage.Pose(time);
                    Physics.SyncTransforms();
                    if(stage.number==4)
                    {
                        var line=motion.express;
                        Require(Abs(line.train.localPosition.x-TourMotion.Railway.Position(time))<.001f,"Missed timetable");
                        foreach(var wheel in line.wheels)
                            Require(Abs(wheel.localPosition.y-.74f)<.001f,"Wheel off rail");
                    }
                    if(stage.number==7)
                        foreach(var car in motion.gondolas)
                            Require(V.Dot(car.up,V.up)>.9999f,"Upside down gondola");
                    if(stage.number==5)
                    foreach(var line in motion.lines)
                    foreach(var wagon in line.carts)
                    {
                        float best=1e6f;
                        foreach(var point in line.rail) best=Min(best,(point-wagon.localPosition).sqrMagnitude);
                        Require(best<.0324f,"Truck off rail "+wagon.name+" "+Sqrt(best));
                    }
                    foreach(var probe in probes)
                    {
                        int body=Physics.OverlapBoxNonAlloc(probe.centre,new V(.76f,.86f,1.09f),hits,probe.rot,1<<28);
                        int intersections=body>0?body:Physics.OverlapCapsuleNonAlloc(probe.centre,probe.target,.13f,hits,1<<28);
                        for(int i=0;i<intersections;i++)
                        {
                            var label=hits[i].name+(body>0?" body":" lens");
                            if(seen.Add(label)) Debug.LogWarning($"SWEEP HIT {entry.id} {label} s={probe.station:F1} t={time:F2}");
                        }
                    }
                }
                total+=motion.actors.Length;
                errors+=seen.Count;
                Debug.Log($"ANIMATION {entry.id} actors={motion.actors.Length} fish={fish} meshes={count} moved={changes} probes={48*probes.Count} overlaps={seen.Count}");
            }
            Require(errors==0,"Animated obstructions "+errors);
            Debug.Log("ANIMATION VERIFIED actors="+total);
        }
        finally
        {
            Physics.queriesHitBackfaces=backfaces;
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
    }
}
