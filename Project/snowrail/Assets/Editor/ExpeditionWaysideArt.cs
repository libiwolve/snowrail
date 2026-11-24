using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Exploration;
using Object = UnityEngine.Object;

// Saved mesh prefabs: runtime uses ordinary replaceable assets, not an art generator every frame.
public static class ExpeditionWaysideArt
{
    const string Folder = "Assets/Art/ExpeditionWayside";
    static int meshIndex;
    static Material paper, ink, lightInk, darkInk, green, stem, snow;
    [MenuItem("Snowrail/探险/重建路边纸板与植被")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "ExpeditionWayside");
        paper = Material("Cardboard", new Color(.58f,.51f,.38f));
        ink = Material("BearInk", new Color(.22f,.25f,.25f));
        lightInk = Material("BearLightInk", new Color(.43f,.44f,.39f));
        darkInk = Material("BearDarkInk", new Color(.09f,.14f,.16f));
        green = Material("WinterLeaves", new Color(.22f,.32f,.31f));
        stem = Material("DryStems", new Color(.39f,.37f,.29f));
        snow = Material("MutedSnow", new Color(.64f,.71f,.71f));
        meshIndex = 0;
        var bear = new GameObject("Paper bear");
        Box(bear.transform,"Slotted wooden foot",new Vector3(0,.035f,0),new Vector3(1.75f,.07f,.26f),paper);
        var hinge = new GameObject("Hinge").transform; hinge.SetParent(bear.transform,false);
        // Side-on bear silhouette, with four feet, a hunched shoulder, ears and a low muzzle.
        Polygon(hinge,"Bear cutout",new [] {
            new Vector2(-1.08f,.08f),new Vector2(-1.12f,.23f),new Vector2(-.95f,.54f),
            new Vector2(-1.08f,1.02f),new Vector2(-.9f,1.34f),new Vector2(-.57f,1.48f),
            new Vector2(-.15f,1.5f),new Vector2(.18f,1.64f),new Vector2(.48f,1.58f),
            new Vector2(.54f,1.73f),new Vector2(.61f,1.78f),new Vector2(.72f,1.75f),
            new Vector2(.78f,1.66f),new Vector2(.76f,1.57f),new Vector2(.94f,1.46f),
            new Vector2(.99f,1.32f),new Vector2(1.14f,1.28f),new Vector2(1.17f,1.14f),
            new Vector2(1.03f,1.06f),new Vector2(.76f,1.08f),new Vector2(.64f,.73f),
            new Vector2(.69f,.22f),new Vector2(.87f,.13f),new Vector2(.86f,.06f),
            new Vector2(.33f,.06f),new Vector2(.23f,.72f),new Vector2(.08f,.74f),
            new Vector2(.06f,.2f),new Vector2(.2f,.12f),new Vector2(.17f,.06f),
            new Vector2(-.22f,.06f),new Vector2(-.33f,.72f),new Vector2(-.54f,.68f),
            new Vector2(-.65f,.2f),new Vector2(-.47f,.12f),new Vector2(-.5f,.06f)
        },.075f,ink,paper);
        Patch(hinge,"Shoulder printed shading",new [] {new Vector2(-.67f,1.34f),new Vector2(-.18f,1.4f),new Vector2(.19f,1.53f),new Vector2(.43f,1.38f),new Vector2(.26f,.93f),new Vector2(-.1f,.81f),new Vector2(-.63f,.93f)},lightInk);
        Patch(hinge,"Muzzle",new [] {new Vector2(.9f,1.32f),new Vector2(1.12f,1.25f),new Vector2(1.14f,1.14f),new Vector2(1.03f,1.1f),new Vector2(.87f,1.15f)},lightInk);
        Patch(hinge,"Nose",new [] {new Vector2(1.06f,1.27f),new Vector2(1.15f,1.25f),new Vector2(1.16f,1.18f),new Vector2(1.08f,1.18f)},darkInk);
        Patch(hinge,"Ear",new [] {new Vector2(.59f,1.64f),new Vector2(.59f,1.71f),new Vector2(.65f,1.73f),new Vector2(.71f,1.69f),new Vector2(.71f,1.62f)},darkInk);
        Patch(hinge,"Eye",new [] {new Vector2(.87f,1.4f),new Vector2(.93f,1.39f),new Vector2(.93f,1.35f),new Vector2(.87f,1.36f)},paper);
        var bearPrefab=PrefabUtility.SaveAsPrefabAsset(bear,Folder+"/PaperBear.prefab"); Object.DestroyImmediate(bear);

        var brush = new GameObject("Winter brush");
        for(int i=0;i<7;i++)
        {
            float a=i*2.39996f, height=.32f+(i%3)*.12f;
            var bottom=new Vector3(Mathf.Cos(a)*.06f,0,Mathf.Sin(a)*.06f);
            var top=new Vector3(Mathf.Cos(a)*.22f,height,Mathf.Sin(a)*.22f);
            var stalk=Box(brush.transform,"Dry stalk",(bottom+top)*.5f,new Vector3(.025f,(top-bottom).magnitude,.025f),stem);
            stalk.localRotation=Quaternion.FromToRotation(Vector3.up,top-bottom);
            var leaf=Box(brush.transform,"Folded evergreen",Vector3.Lerp(bottom,top,.7f),new Vector3(.08f,.28f,.045f),green);
            leaf.localRotation=Quaternion.Euler(12,i*137.5f,22*(i%2==0?1:-1));
            Box(brush.transform,"Seed head",top,new Vector3(.085f,.075f,.06f),i%3==0?snow:paper);
        }
        CombineBrush(brush);
        var brushPrefab=PrefabUtility.SaveAsPrefabAsset(brush,Folder+"/WinterBrush.prefab");Object.DestroyImmediate(brush);
        foreach(var station in new[]{"Industrial","Lakeside"})
        {
            string path=Folder+"/"+station+"Wayside.asset";
            var settings=AssetDatabase.LoadAssetAtPath<ExpeditionWaysideSettings>(path);
            if(!settings){settings=ScriptableObject.CreateInstance<ExpeditionWaysideSettings>();AssetDatabase.CreateAsset(settings,path);}
            settings.winterBrush=brushPrefab; settings.bearStandee=station=="Industrial"?bearPrefab:null;
            EditorUtility.SetDirty(settings);
            var profile=AssetDatabase.LoadAssetAtPath<ExpeditionStationProfile>("Assets/Resources/Expedition/Stations/"+station+".asset");
            profile.wayside=settings;EditorUtility.SetDirty(profile);
        }
        AssetDatabase.SaveAssets();
    }
    static Material Material(string name,Color color)
    {
        var path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
        m.color=color;m.SetFloat("_Smoothness",0);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
    }
    static void CombineBrush(GameObject root)
    {
        var filters=root.GetComponentsInChildren<MeshFilter>();
        var materials=filters.Select(f=>f.GetComponent<Renderer>().sharedMaterial).Distinct().ToArray();
        var parts=new List<Mesh>();
        foreach(var mat in materials)
        {
            var part=new Mesh();
            part.CombineMeshes(filters.Where(f=>f.GetComponent<Renderer>().sharedMaterial==mat)
                .Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=f.transform.localToWorldMatrix}).ToArray(),true,true);
            parts.Add(part);
        }
        string path=Folder+"/WinterBrush.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
        mesh.CombineMeshes(parts.Select(p=>new CombineInstance{mesh=p,transform=Matrix4x4.identity}).ToArray(),false,true);
        mesh.name="Winter brush";EditorUtility.SetDirty(mesh);
        foreach(var part in parts)Object.DestroyImmediate(part);
        foreach(var filter in filters)Object.DestroyImmediate(filter.gameObject);
        root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterials=materials;
    }
    static Transform Box(Transform parent,string name,Vector3 position,Vector3 scale,Material mat)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=mat;return go.transform;
    }
    static void Patch(Transform parent,string name,Vector2[] points,Material mat)
    {var go=Polygon(parent,name,points,.004f,mat,mat);go.localPosition=new Vector3(0,0,-.042f);}
    static Transform Polygon(Transform parent,string name,Vector2[] points,float depth,Material front,Material edge)
    {
        var vertices=new List<Vector3>();var face=new List<int>();var sides=new List<int>();
        float area=0;for(int i=0;i<points.Length;i++)area+=Cross(points[i],points[(i+1)%points.Length]);
        if(area<0)Array.Reverse(points);
        int n=points.Length;
        foreach(var p in points)vertices.Add(new Vector3(p.x,p.y,-depth*.5f));
        foreach(var p in points)vertices.Add(new Vector3(p.x,p.y,depth*.5f));
        var ring=new List<int>();for(int i=0;i<n;i++)ring.Add(i);
        while(ring.Count>2)
        {
            bool clipped=false;
            for(int i=0;i<ring.Count;i++)
            {
                int a=ring[(i+ring.Count-1)%ring.Count],b=ring[i],c=ring[(i+1)%ring.Count];
                if(Cross(points[b]-points[a],points[c]-points[b])<=0)continue;
                bool inside=false;foreach(int j in ring)
                    if(j!=a&&j!=b&&j!=c&&Cross(points[b]-points[a],points[j]-points[a])>=0&&
                        Cross(points[c]-points[b],points[j]-points[b])>=0&&Cross(points[a]-points[c],points[j]-points[c])>=0){inside=true;break;}
                if(inside)continue;
                face.AddRange(new[]{c,b,a,a+n,b+n,c+n});ring.RemoveAt(i);clipped=true;break;
            }
            if(!clipped)throw new InvalidOperationException("Invalid cutout polygon: "+name);
        }
        for(int i=0;i<n;i++)
        {
            int j=(i+1)%n,k=vertices.Count;
            vertices.AddRange(new[]{vertices[i],vertices[j],vertices[j+n],vertices[i+n]});
            sides.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        string path=Folder+"/Cutout-"+(meshIndex++)+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
        mesh.name=name;mesh.SetVertices(vertices);mesh.subMeshCount=2;mesh.SetTriangles(face,0);mesh.SetTriangles(sides,1);
        mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);
        go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterials=new[]{front,edge};return go.transform;
    }
    static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
}
