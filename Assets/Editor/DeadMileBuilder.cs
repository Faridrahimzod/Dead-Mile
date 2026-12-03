using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using System.IO;

public static class DeadMileBuilder
{
    [InitializeOnLoadMethod]
    static void InitializeStarterWorld()
    {
        if (File.Exists("Assets/Scenes/DeadMile.unity")) return;
        EditorApplication.delayCall += () =>
        {
            if (!Application.isBatchMode && !File.Exists("Assets/Scenes/DeadMile.unity")) Build();
        };
    }

    static Material asphalt, sand, concrete, dark, rust, paint, glass;
    static System.Random random = new System.Random(17);
    static float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);

    static Material Mat(string name, Color color)
    {
        string path = "Assets/Materials/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var material = new Material(Shader.Find("Standard"));
        material.name = name;
        material.color = color;
        material.SetFloat("_Glossiness", 0.05f);
        AssetDatabase.CreateAsset(material, "Assets/Materials/" + name + ".mat");
        return material;
    }

    static GameObject Box(string name, Vector3 position, Vector3 size, Material material, Transform parent = null)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj;
    }

    static void Beam(string name, Vector3 a, Vector3 b, float thickness, Material material, Transform parent = null)
    {
        var obj = Box(name, (a + b) / 2, new Vector3(thickness, Vector3.Distance(a, b), thickness), material, parent);
        obj.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
    }

    [MenuItem("DEAD MILE/Rebuild starter world")]
    public static void Build()
    {
        random = new System.Random(17);
        Directory.CreateDirectory("Assets/Materials");
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        asphalt = Mat("Old asphalt", new Color(.13f,.14f,.135f));
        sand = Mat("Dust and dry earth", new Color(.37f,.31f,.22f));
        concrete = Mat("Weathered concrete", new Color(.32f,.31f,.27f));
        dark = Mat("Cabin charcoal", new Color(.035f,.042f,.04f));
        rust = Mat("Oxidized steel", new Color(.24f,.13f,.075f));
        paint = Mat("Faded lane paint", new Color(.64f,.56f,.33f));
        glass = Mat("Instrument face", new Color(.11f,.15f,.13f));
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(.53f,.51f,.43f);
        RenderSettings.fogDensity = .009f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.43f,.43f,.38f);
        var sun = new GameObject("Late afternoon sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f,.83f,.57f);
        sun.intensity = 1.1f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(24,-32,0);
        Box("Desolate land", new Vector3(0,-.18f,380), new Vector3(900,.3f,1400), sand);
        Box("Two lane highway", new Vector3(0,0,380), new Vector3(8,.08f,1000), asphalt);
        for (int i = -5; i < 100; i++)
        {
            float z = i * 9;
            Box("Worn center line", new Vector3(0,.046f,z), new Vector3(.12f,.008f,3.8f), paint);
            foreach (int side in new[]{-1,1})
                Box("Edge stripe",new Vector3(side * 3.65f,.046f,z),new Vector3(.1f,.008f,8.4f),paint);
        }
        for (int i = 0; i < 200; i++)
        {
            var crack = Box("Asphalt scar",new Vector3(Range(-3.4f,3.4f),.052f,Range(-15,850)),new Vector3(Range(.1f,.8f),.009f,Range(.015f,.05f)),dark);
            crack.transform.rotation = Quaternion.Euler(0,Range(-65,65),0);
        }
        for (int i=0;i<50;i++)
        {
            float z=i*18+20;
            int side=i%2==0?1:-1;
            float x=side*Range(19,65);
            float height=Range(4,18);
            float depth=Range(6,12);
            Box("Abandoned building",new Vector3(x,height/2,z),new Vector3(Range(6,12),height,depth),concrete);
            for(int floor=1;floor<height/2.8f;floor++)
                for(int col=-1;col<=1;col++)
                    Box("Empty window",new Vector3(x+col*1.8f,floor*2.6f,z-depth/2-.05f),new Vector3(.9f,1.3f,.08f),dark);
            Box("Broken rooftop",new Vector3(x+2,height+.6f,z),new Vector3(2,1.2f,3),rust);
        }
        for(int i=0;i<35;i++)
        {
            float z=i*25;
            Beam("Utility pole",new Vector3(-9,0,z),new Vector3(-9.4f,8,z),.18f,rust);
            Beam("Cross arm",new Vector3(-11,7.3f,z),new Vector3(-7.5f,7.3f,z),.12f,rust);
            if(i<34) Beam("Sagging power line",new Vector3(-10.5f,7.3f,z),new Vector3(-10.5f,6.3f,z+12.5f),.025f,dark);
            if(i<34) Beam("Sagging power line",new Vector3(-10.5f,6.3f,z+12.5f),new Vector3(-10.5f,7.3f,z+25),.025f,dark);
            Box("Roadside concrete barrier",new Vector3(5.5f,.45f,z+10),new Vector3(.6f,.9f,3),concrete);
        }
        for(int i=0;i<150;i++)
        {
            int side=i%2==0?1:-1;
            var rubble=Box("Roadside rubble",new Vector3(side*Range(5,35),.2f,Range(0,850)),new Vector3(Range(.2f,1.4f),Range(.2f,.8f),Range(.3f,1.5f)),concrete);
            rubble.transform.rotation=Quaternion.Euler(Range(0,30),Range(0,180),Range(0,20));
        }
        for(int i=0;i<30;i++)
        {
            float x=(i%2==0?1:-1)*Range(8,20), z=Range(10,850);
            Beam("Dead tree trunk",new Vector3(x,0,z),new Vector3(x+.3f,4,z),.16f,rust);
            Beam("Bare branch",new Vector3(x+.1f,2,z),new Vector3(x-1.2f,3.6f,z+.2f),.09f,rust);
            Beam("Bare branch",new Vector3(x+.2f,2.8f,z),new Vector3(x+1.3f,4.3f,z-.2f),.07f,rust);
        }
        var rig=new GameObject("Driver — W S A D");
        rig.transform.position=new Vector3(-1.7f,0,0);
        rig.AddComponent<DriverView>();
        var camera=new GameObject("Driver camera").AddComponent<Camera>();
        camera.tag="MainCamera";
        camera.transform.SetParent(rig.transform,false);
        camera.transform.localPosition=new Vector3(0,1.65f,0);
        camera.transform.localRotation=Quaternion.Euler(1.5f,0,0);
        camera.fieldOfView=66;
        camera.nearClipPlane=.03f;
        camera.farClipPlane=700;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=RenderSettings.fogColor;
        camera.gameObject.AddComponent<AudioListener>();
        var cabin=new GameObject("Cabin").transform;
        cabin.SetParent(rig.transform,false);
        Box("Dashboard",new Vector3(.25f,.97f,.67f),new Vector3(2.5f,.32f,.65f),dark,cabin);
        Box("Hood",new Vector3(.25f,.91f,1.75f),new Vector3(1.85f,.12f,1.65f),rust,cabin);
        Box("Roof edge",new Vector3(.25f,2.23f,.4f),new Vector3(2.7f,.12f,.35f),dark,cabin);
        Beam("Left windshield pillar",new Vector3(-1.05f,.95f,.75f),new Vector3(-1.12f,2.25f,.35f),.1f,dark,cabin);
        Beam("Right windshield pillar",new Vector3(1.45f,.95f,.75f),new Vector3(1.57f,2.25f,.35f),.1f,dark,cabin);
        Box("Mirror housing",new Vector3(.65f,2.02f,.67f),new Vector3(.46f,.16f,.07f),dark,cabin);
        Box("Dusty mirror",new Vector3(.65f,2.02f,.625f),new Vector3(.40f,.11f,.01f),glass,cabin);
        for(int i=0;i<40;i++)
        {
            float a=i*Mathf.PI*2/40,b=(i+1)*Mathf.PI*2/40;
            Beam("Steering wheel",new Vector3(Mathf.Cos(a)*.27f,1.07f+Mathf.Sin(a)*.27f,.36f),new Vector3(Mathf.Cos(b)*.27f,1.07f+Mathf.Sin(b)*.27f,.36f),.036f,dark,cabin);
        }
        for(int i=0;i<3;i++)
        {
            float a=i*Mathf.PI*2/3;
            Beam("Wheel spoke",new Vector3(0,1.07f,.36f),new Vector3(Mathf.Cos(a)*.26f,1.07f+Mathf.Sin(a)*.26f,.36f),.025f,rust,cabin);
        }
        Box("Instrument cluster",new Vector3(0,1.12f,.57f),new Vector3(.48f,.16f,.04f),glass,cabin);
        Beam("Resting wiper",new Vector3(-.85f,1.15f,.83f),new Vector3(-.15f,1.19f,.83f),.018f,dark,cabin);
        PlayerSettings.companyName="Dead Mile Studio";
        PlayerSettings.productName="DEAD MILE";
        PlayerSettings.defaultScreenWidth=1600;
        PlayerSettings.defaultScreenHeight=900;
        QualitySettings.shadows=ShadowQuality.All;
        QualitySettings.shadowDistance=100;
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/DeadMile.unity");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/DeadMile.unity",true)};
        AssetDatabase.SaveAssets();
        Debug.Log("DEAD MILE SCENE CREATED");
        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
        {
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            File.WriteAllBytes("../DEAD MILE preview.png", image.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
        }
    }
}
