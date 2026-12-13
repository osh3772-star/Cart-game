using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Estimate submissions for the pursuit camera with renderer bounds. This is a
// consistency and partitioning test, not a GPU timer or an occlusion query.
internal sealed class CourseVisibility
{
    readonly List<(MeshRenderer renderer,int triangles)> scene=new List<(MeshRenderer,int)>();
    readonly List<int> totals=new List<int>(), draws=new List<int>();
    readonly Plane[] planes=new Plane[6];
    readonly string course;

    internal CourseVisibility(string id,Transform track)
    {
        course=id;
        foreach(var r in track.GetComponentsInChildren<MeshRenderer>())
        {
            var f=r.GetComponent<MeshFilter>();
            if(!f || !f.sharedMesh) continue;
            var mesh=f.sharedMesh;
            int cost=0;
            for(int i=0;i<mesh.subMeshCount;i++) cost+=(int)mesh.GetIndexCount(i)/3;
            scene.Add((r,cost));
        }
        foreach(var part in scene.Where(x=>x.triangles>42000).OrderByDescending(x=>x.triangles))
            Debug.Log($"LARGE {id} {part.renderer.name} {part.triangles} span={part.renderer.bounds.size}");
    }

    internal void Sample(Camera cam)
    {
        GeometryUtility.CalculateFrustumPlanes(cam,planes);
        int cost=0,visible=0;
        foreach(var pair in scene)
        {
            var r=pair.renderer;
            if(!r.enabled || !r.gameObject.activeInHierarchy || !GeometryUtility.TestPlanesAABB(planes,r.bounds)) continue;
            cost+=pair.triangles;
            visible++;
        }
        totals.Add(cost);
        draws.Add(visible);
    }

    internal void Report()
    {
        totals.Sort();
        Debug.Log($"SUBMISSION {course} samples={totals.Count} tris={scene.Sum(r=>r.triangles)} mean={totals.Average():F0} " +
                  $"p95={totals[(totals.Count-1)*95/100]} max={totals.Max()} renderers={draws.Average():F1}");
    }
}