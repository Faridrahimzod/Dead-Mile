using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadMile
{
    public sealed class WorldView : MonoBehaviour
    {
        readonly List<Material> materials = new List<Material>();
        readonly List<UnityEngine.Object> generatedAssets = new List<UnityEngine.Object>();
        public RoadGraph Graph { get; private set; }
        public Material BaseMaterial;
        public Material Asphalt, Earth, Metal, Rust, Dark, Paint, Skin, Cloth, Leaves;
        public Material Material(string name, Color color)
        {
            var material = BaseMaterial != null ? new Material(BaseMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = name; material.color = color; material.SetFloat("_Smoothness", .12f);
            materials.Add(material); return material;
        }
        public static GameObject Shape(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 size, Material material, bool collision = false)
        {
            var o = GameObject.CreatePrimitive(type); o.name = name; o.transform.SetParent(parent, false);
            o.transform.localPosition = position; o.transform.localScale = size; o.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) { var c = o.GetComponent<Collider>(); c.enabled = false; if(Application.isPlaying)Destroy(c);else DestroyImmediate(c); }
            return o;
        }
        public GameObject Box(string name, Vector3 p, Vector3 scale, Material mat, bool collision = false, Transform parent = null)
            => Shape(name, PrimitiveType.Cube, parent == null ? transform : parent, p, scale, mat, collision);
        public void Build(int seed)
        {
            Graph = new RoadGraph(seed);
            Asphalt = Material("Cracked charcoal asphalt", new Color(.14f,.16f,.16f));
            Earth = Material("Moss earth", new Color(.19f,.23f,.17f));
            Metal = Material("Faded olive steel", new Color(.28f,.32f,.23f));
            Rust = Material("Rust", new Color(.34f,.19f,.11f));
            Dark = Material("Charcoal", new Color(.035f,.045f,.045f));
            Paint = Material("Faded ivory", new Color(.65f,.62f,.41f));
            Skin = Material("Infected skin", new Color(.43f,.49f,.34f));
            Cloth = Material("Torn clothes", new Color(.23f,.28f,.29f));
            Leaves = Material("Pine foliage", new Color(.12f,.21f,.16f));
            Box("Ground", new Vector3(480,-.3f,480), new Vector3(1400,.5f,1400), Earth, true).AddComponent<DriveableSurface>();
            Asphalt.mainTexture=NoiseTexture(117,new Color(.5f,.5f,.5f),.23f,true);Asphalt.mainTextureScale=new Vector2(2,30);
            Earth.mainTexture=NoiseTexture(213,new Color(.6f,.65f,.5f),.3f,false);Earth.mainTextureScale=new Vector2(90,90);
            var rng = new System.Random(seed ^ 7163);
            foreach (var edge in Graph.edges)
            {
                Vector3 a = Graph.nodes[edge.a], b = Graph.nodes[edge.b], direction = (b-a).normalized;
                var road = Box("Road", (a+b)/2, new Vector3(15,.1f,RoadGraph.Spacing), Asphalt, true);
                road.AddComponent<DriveableSurface>().IsRoad = true;
                road.transform.rotation = Quaternion.LookRotation(direction);
                Vector3 side = Vector3.Cross(Vector3.up,direction);
                for (float d = 14; d < RoadGraph.Spacing-12; d += 12)
                {
                    var line = Box("Centre stripe",a+direction*d+Vector3.up*.06f,new Vector3(.16f,.015f,4),Paint);
                    line.transform.rotation = road.transform.rotation;
                }
                for (int i=0;i<28;i++)
                {
                    float d = 20 + (float)rng.NextDouble() * 200;
                    float offset = (rng.Next(2)==0 ? -1 : 1) * (17 + (float)rng.NextDouble()*35);
                    Tree(a+direction*d+side*offset, 5+(float)rng.NextDouble()*7);
                }
                // Half-width obstacles always leave a truck-wide passage.
                if(rng.NextDouble()<.65)
                {
                    var wreck = new GameObject("Abandoned car").transform; wreck.SetParent(transform);
                    wreck.position = Vector3.Lerp(a,b,.4f+(float)rng.NextDouble()*.2f)+side*(rng.Next(2)==0?-4.5f:4.5f);
                    wreck.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0,rng.Next(-15,16),0);
                    Box("Wreck body",new Vector3(0,.55f,0),new Vector3(1.8f,1,4.3f),Rust,true,wreck);
                    Box("Wreck roof",new Vector3(0,1.3f,-.2f),new Vector3(1.5f,.65f,2),Dark,true,wreck);
                }
            }
            for(int i=0;i<Graph.nodes.Count;i++)
            {
                Vector3 p = Graph.nodes[i];
                Box("Junction",p,new Vector3(24,.11f,24),Asphalt,true).AddComponent<DriveableSurface>().IsRoad = true;
                Box("Sector post",p+new Vector3(-10,1.7f,-10),new Vector3(.16f,3.4f,.16f),Rust);
                Label(RoadGraph.Sector(i),p+new Vector3(-10,3.3f,-10),.65f,Paint.color);
            }
            Facility(0,"HOME / A1",false);
            Facility(Graph.Goal,"CARGO / E5",false);
            foreach(int node in Graph.supplies) Facility(node,"AMMO / "+RoadGraph.Sector(node),true);
            for(int i=0;i<70;i++)
            {
                Vector3 p = new Vector3(rng.Next(4)*240+60+rng.Next(120),0,rng.Next(4)*240+60+rng.Next(120));
                if(i%3==0)
                {
                    float h=5+rng.Next(8);
                    Box("Derelict building",p+Vector3.up*h/2,new Vector3(10,h,12),Metal,true);
                    for(int floor=0;floor<3;floor++) for(int col=-1;col<=1;col++)
                        Box("Broken window",p+new Vector3(col*2.8f,2+floor*2.4f,-6.01f),new Vector3(1.5f,1.4f,.05f),Dark);
                }
                else Tree(p,8+rng.Next(6));
            }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.34f,.40f,.39f); RenderSettings.fogDensity = .009f;
            RenderSettings.ambientLight = new Color(.48f,.52f,.5f);
            var light = new GameObject("Overcast sun").AddComponent<Light>(); light.transform.SetParent(transform);
            light.type=LightType.Directional; light.intensity=1.5f; light.color=new Color(.86f,.91f,1);
            light.shadows=LightShadows.Soft; light.transform.rotation=Quaternion.Euler(35,-35,0);
        }
        void Tree(Vector3 p,float height)
        {
            Shape("Pine trunk",PrimitiveType.Cylinder,transform,p+Vector3.up*height/2,new Vector3(.45f,height/2,.45f),Rust,true);
            for(int i=0;i<3;i++)
                Cone(p+Vector3.up*(height*.27f+i*height*.2f),height*(.28f-i*.055f),height*.5f);
            if(((int)p.x+(int)p.z)%4==0)
            {
                var rock=Shape("Mossy rock",PrimitiveType.Sphere,transform,p+new Vector3(2,.4f,1),new Vector3(2,1,1.4f),Metal,true);
                rock.AddComponent<RockObstacle>();
                rock.transform.rotation=Quaternion.Euler(12,37,8);
            }
        }
        Texture2D NoiseTexture(int seed,Color baseColor,float variation,bool cracks)
        {
            var rng=new System.Random(seed);const int size=128;var texture=new Texture2D(size,size,TextureFormat.RGB24,true);
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float shade=1+((float)rng.NextDouble()-.5f)*variation;
                if(cracks&&(x==(int)(45+14*Mathf.Sin(y*.06f))||y==(int)(78+10*Mathf.Sin(x*.12f))))shade*=.35f;
                pixels[y*size+x]=baseColor*shade;
            }
            texture.SetPixels(pixels);texture.Apply();texture.wrapMode=TextureWrapMode.Repeat;generatedAssets.Add(texture);return texture;
        }
        void Cone(Vector3 p,float radius,float height)
        {
            const int sides=7;var vertices=new Vector3[sides*3];var triangles=new int[sides*3];
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;
                vertices[i*3]=new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                vertices[i*3+1]=Vector3.up*height;
                vertices[i*3+2]=new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);
                triangles[i*3]=i*3;triangles[i*3+1]=i*3+1;triangles[i*3+2]=i*3+2;
            }
            var mesh=new Mesh{vertices=vertices,triangles=triangles};mesh.RecalculateNormals();generatedAssets.Add(mesh);
            var o=new GameObject("Pine branches");o.transform.SetParent(transform);o.transform.position=p;
            o.AddComponent<MeshFilter>().sharedMesh=mesh;o.AddComponent<MeshRenderer>().sharedMaterial=Leaves;
        }
        void Facility(int node,string title,bool ammo)
        {
            Vector3 p=Graph.nodes[node];
            Box(title+" loading pad",p+Vector3.up*.08f,new Vector3(20,.05f,20),Metal);
            Box(title+" warehouse",p+new Vector3(26,4,26),new Vector3(14,8,20),Metal,true);
            Box("Loading doors",p+new Vector3(18.95f,2.5f,26),new Vector3(.1f,5,7),Dark);
            Label(title,p+new Vector3(0,6,0),1,ammo?new Color(.9f,.72f,.35f):Color.white);
            for(int i=0;i<3;i++) Box("Supply crate",p+new Vector3(14,.6f,16+i*2),new Vector3(1.2f,1.2f,1.2f),Rust,true);
        }
        void Label(string text,Vector3 p,float scale,Color color)
        {
            var o=new GameObject(text); o.transform.SetParent(transform); o.transform.position=p;
            var label=o.AddComponent<TextMesh>(); label.text=text; label.characterSize=.22f*scale;
            label.fontSize=48; label.anchor=TextAnchor.MiddleCenter; label.color=color;
        }
        void OnDestroy() { foreach(var m in materials) if(m!=null) Destroy(m);foreach(var a in generatedAssets)if(a!=null)Destroy(a); }
    }
}
