using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Exploration
{
    public sealed class ExpeditionWalkSurface : MonoBehaviour
    {
        ExpeditionWalkGrid grid;
        float radius, centreZ;
        Func<float,float,float> ground;
        Mesh hitMesh, inkMesh;
        MeshCollider hit;
        Material ink, routeMaterial;
        LineRenderer route;
        Vector2Int[] cellOrder;
        LineRenderer guideLine;
        LineRenderer guideRoute;
        Material guideRouteMaterial;
        GuidePathArrowMesh guideArrows;
        public void Build(ExpeditionWalkGrid data,float cellRadius,Func<float,float,float> height,float z)
        {
            grid=data; radius=cellRadius; ground=height; centreZ=z;
            cellOrder=grid.Cells.Keys.ToArray();
            var vertices=new List<Vector3>(); var triangles=new List<int>();
            foreach (var c in cellOrder)
            {
                var centre=grid.Cells[c];
                for (int i=0;i<6;i++)
                    Triangle(vertices,triangles,centre,Corner(c,i+1,.96f),Corner(c,i,.96f));
            }
            hitMesh=new Mesh { name="Walk cells picking" }; hitMesh.SetVertices(vertices); hitMesh.SetTriangles(triangles,0);
            hitMesh.RecalculateBounds(); hit=gameObject.AddComponent<MeshCollider>(); hit.sharedMesh=hitMesh;
            inkMesh=new Mesh {name="Known hex outlines"}; gameObject.AddComponent<MeshFilter>().sharedMesh=inkMesh;
            ink=new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color=new Color(.38f,.46f,.48f) };
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=ink;
            var line=new GameObject("Walking preview"); line.transform.SetParent(transform,false);
            route=line.AddComponent<LineRenderer>(); route.positionCount=0; route.widthMultiplier=.045f;
            routeMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")) {color=new Color(.69f,.57f,.34f)};
            route.sharedMaterial=routeMaterial; route.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Vector3 Corner(Vector2Int c,int i,float scale)
        {
            float a=(30+60*i)*Mathf.Deg2Rad; var p=grid.Cells[c]+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius*scale;
            if (!grid.Streets.Contains(c)) p.y=ground(p.x,p.z-centreZ)+.045f;
            else p.y+=.012f;
            return p;
        }
        public void ShowKnown(IEnumerable<Vector2Int> known)
        {
            var vertices=new List<Vector3>(); var indices=new List<int>();
            foreach (var c in known)
            {
                if (!grid.Cells.ContainsKey(c) || grid.Streets.Contains(c)) continue;
                for (int i=0;i<6;i++)
                {
                    var a=Corner(c,i,.94f); var b=Corner(c,i+1,.94f);
                    var ai=Corner(c,i,.92f); var bi=Corner(c,i+1,.92f);
                    Triangle(vertices,indices,a,b,bi); Triangle(vertices,indices,a,bi,ai);
                }
            }
            inkMesh.Clear(); inkMesh.SetVertices(vertices); inkMesh.SetTriangles(indices,0); inkMesh.RecalculateBounds();
        }
        public bool TryHit(Ray ray,out Vector2Int cell)
        {
            cell=default;
            if (!hit.Raycast(ray,out var result,200)) return false;
            int index=result.triangleIndex/6;
            if (index<0 || index>=cellOrder.Length) return false;
            cell=cellOrder[index]; return true;
        }

        public bool TryGetCellCentre(Vector2Int cell, out Vector3 centre)
        {
            centre = default;
            if (grid == null || !grid.Cells.TryGetValue(cell, out centre)) return false;
            return true;
        }

        public void ShowGuideCell(Vector2Int cell)
        {
            if (grid == null || !grid.Cells.ContainsKey(cell)) return;
            if (guideLine == null)
            {
                var go = new GameObject("Guide highlight");
                go.transform.SetParent(transform, false);
                guideLine = go.AddComponent<LineRenderer>();
                guideLine.loop = true;
                guideLine.useWorldSpace = true;
                guideLine.widthMultiplier = .07f;
                guideLine.positionCount = 6;
                guideLine.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                {
                    color = new Color(1f, .78f, .2f, 1f),
                };
            }
            guideLine.gameObject.SetActive(true);
            for (int i = 0; i < 6; i++)
                guideLine.SetPosition(i, Corner(cell, i, .96f) + Vector3.up * .08f);
        }

        public void ClearGuideCell()
        {
            if (guideLine != null) guideLine.gameObject.SetActive(false);
        }

        public void ShowGuideRoute(IReadOnlyList<Vector2Int> path)
        {
            if (grid == null || path == null || path.Count < 2)
            {
                ClearGuideRoute();
                return;
            }

            var points = new List<Vector3>(path.Count);
            for (int i = 0; i < path.Count; i++)
            {
                if (!grid.Cells.TryGetValue(path[i], out var centre)) continue;
                points.Add(centre + Vector3.up * .14f);
            }
            if (points.Count < 2)
            {
                ClearGuideRoute();
                return;
            }

            if (guideRoute == null)
            {
                var go = new GameObject("Guide route");
                go.transform.SetParent(transform, false);
                guideRoute = go.AddComponent<LineRenderer>();
                guideRoute.useWorldSpace = true;
                guideRoute.widthMultiplier = .11f;
                guideRoute.positionCount = 0;
                guideRoute.loop = false;
                guideRoute.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                guideRoute.receiveShadows = false;
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                guideRouteMaterial = new Material(shader) { color = new Color(1f, .78f, .2f, 1f) };
                guideRoute.sharedMaterial = guideRouteMaterial;
            }

            guideRoute.gameObject.SetActive(true);
            guideRoute.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) guideRoute.SetPosition(i, points[i]);

            if (guideArrows == null)
            {
                var go = new GameObject("Guide route arrows");
                go.transform.SetParent(transform, false);
                guideArrows = go.AddComponent<GuidePathArrowMesh>();
            }
            guideArrows.Show(points, new Color(1f, .78f, .2f, 1f));
        }

        public void ClearGuideRoute()
        {
            if (guideRoute != null)
            {
                guideRoute.positionCount = 0;
                guideRoute.gameObject.SetActive(false);
            }
            if (guideArrows != null) guideArrows.Clear();
        }

        public void Preview(List<Vector2Int> path,Vector2Int current,int completed=0)
        {
            if (path==null || completed>=path.Count) { route.positionCount=0; return; }
            route.positionCount=path.Count-completed+1; route.SetPosition(0,grid.Cells[current]+Vector3.up*.09f);
            for (int i=completed;i<path.Count;i++) route.SetPosition(i-completed+1,grid.Cells[path[i]]+Vector3.up*.09f);
        }
        static void Triangle(List<Vector3> vertices,List<int> indices,Vector3 a,Vector3 b,Vector3 c)
        { int n=vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); indices.Add(n); indices.Add(n+1); indices.Add(n+2); }
        void OnDestroy() { Destroy(hitMesh); Destroy(inkMesh); Destroy(ink); Destroy(routeMaterial); Destroy(guideRouteMaterial); }
    }
}
