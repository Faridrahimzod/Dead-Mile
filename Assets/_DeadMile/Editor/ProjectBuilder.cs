using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadMile.Editor
{
    public static class ProjectBuilder
    {
        [MenuItem("DEAD MILE/Prepare cooperative game")]
        public static void Prepare()
        {
            Directory.CreateDirectory("Assets/_DeadMile/Settings");Directory.CreateDirectory("Assets/_DeadMile/Scenes");
            var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/_DeadMile/Settings/Renderer.asset");
            if(renderer==null){renderer=ScriptableObject.CreateInstance<UniversalRendererData>();AssetDatabase.CreateAsset(renderer,"Assets/_DeadMile/Settings/Renderer.asset");}
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/_DeadMile/Settings/RenderPipeline.asset");
            if(pipeline==null){pipeline=UniversalRenderPipelineAsset.Create(renderer);AssetDatabase.CreateAsset(pipeline,"Assets/_DeadMile/Settings/RenderPipeline.asset");}
            pipeline.shadowDistance=90;pipeline.msaaSampleCount=2;
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            var balance=AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_DeadMile/Settings/GameBalance.asset");
            if(balance==null){balance=ScriptableObject.CreateInstance<GameBalance>();AssetDatabase.CreateAsset(balance,"Assets/_DeadMile/Settings/GameBalance.asset");}
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/_DeadMile/Settings/WorldMaterial.mat");
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,"Assets/_DeadMile/Settings/WorldMaterial.mat");}
            balance.worldMaterial=material;CreateZombiePrefabs(balance,material);EditorUtility.SetDirty(balance);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("DEAD MILE").AddComponent<GameSession>().balance=balance;
            const string scenePath="Assets/_DeadMile/Scenes/Bootstrap.unity";
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.009f;
            EditorSceneManager.SaveScene(scene,scenePath);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scenePath,true)};
            PlayerSettings.productName="DEAD MILE";PlayerSettings.companyName="Dead Mile";
            PlayerSettings.defaultScreenWidth=1600;PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.runInBackground=true;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input=settings.FindProperty("activeInputHandler");if(input!=null){input.intValue=0;settings.ApplyModifiedProperties();}
            AssetDatabase.SaveAssets();Debug.Log("DEAD_MILE_PREPARED");
        }
        static Material ModelMaterial(string name,Color color,Material source)
        {
            string path="Assets/_DeadMile/Settings/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null){material=new Material(source);material.color=color;AssetDatabase.CreateAsset(material,path);}
            return material;
        }
        static void CreateZombiePrefabs(GameBalance balance,Material material)
        {
            Directory.CreateDirectory("Assets/_DeadMile/Prefabs");
            var palette=new GameObject("Model palette").AddComponent<WorldView>();
            palette.Skin=ModelMaterial("Infected skin",new Color(.43f,.49f,.34f),material);
            palette.Cloth=ModelMaterial("Torn uniform",new Color(.23f,.28f,.29f),material);
            palette.Dark=ModelMaterial("Dark eyes",new Color(.035f,.045f,.045f),material);
            palette.Rust=ModelMaterial("Brute jacket",new Color(.34f,.19f,.11f),material);
            balance.zombiePrefabs=new GameObject[3];
            string[] names={"Walker","Runner","Brute"};
            for(int kind=0;kind<3;kind++)
            {
                var view=new GameObject(names[kind]).AddComponent<ZombieView>();view.Build(palette,0,kind);
                balance.zombiePrefabs[kind]=PrefabUtility.SaveAsPrefabAsset(view.gameObject,"Assets/_DeadMile/Prefabs/"+names[kind]+".prefab");
                Object.DestroyImmediate(view.gameObject);
            }
            Object.DestroyImmediate(palette.gameObject);
        }
        public static void BuildMac()
        {
            Prepare();Directory.CreateDirectory("Artifacts");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/_DeadMile/Scenes/Bootstrap.unity"},locationPathName="Artifacts/DeadMile.app",target=BuildTarget.StandaloneOSX,options=BuildOptions.Development});
            if(report.summary.result!=BuildResult.Succeeded)throw new System.Exception("Build failed: "+report.summary.result);
            Debug.Log("DEAD_MILE_BUILD_SUCCESS");
        }
        public static void BuildWindows()
        {
            Prepare();var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/_DeadMile/Scenes/Bootstrap.unity"},locationPathName="Artifacts/Windows/DeadMile.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new System.Exception("Windows build failed: "+report.summary.result);
        }
    }
}
