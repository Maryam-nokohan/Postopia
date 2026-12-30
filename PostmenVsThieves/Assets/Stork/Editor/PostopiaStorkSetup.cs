using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace PostopiaStorkTools
{
    public static class PostopiaStorkSetup
    {
        const string Folder="Assets/Stork/Models/";
        static readonly string[] Actions={"Idle","Run","Jump","Peck","Carry_Idle","Carry_Sprint","OneHand_Idle","OneHand_Sprint","NeckStretch","Tug"};
        [MenuItem("Tools/Postopia/Build Stork Legacy Prefabs")]
        static void Build()
        {
            foreach(bool arms in new[]{false,true})
            {
                string prefix=arms?"Stork_Arms_":"Stork_";
                string name=arms?"Stork_Arms":"Stork_Character";
                string path=Folder+name+".fbx";
                Configure(path,false);
                foreach(string action in Actions)Configure(Folder+prefix+action+".fbx",true);
                var obj=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    obj.name=name;
                    var legacy=obj.GetComponent<Animation>() ?? obj.AddComponent<Animation>();
                    var nodes=obj.GetComponentsInChildren<Transform>(true);
                    foreach(string side in new[]{"Left","Right"})
                    foreach(string joint in new[]{"Arm","ForeArm","Hand","HandIndex1","HandMiddle1","HandRing1"})
                        if(!nodes.Any(t=>t.name.EndsWith(side+joint,StringComparison.Ordinal)))
                            throw new Exception("Missing joint "+side+joint);
                    if(!arms&&!nodes.Any(t=>t.name.EndsWith("Head",StringComparison.Ordinal)))throw new Exception("Missing head");
                    foreach(string action in Actions)
                    {
                        var clip=AssetDatabase.LoadAllAssetsAtPath(Folder+prefix+action+".fbx").OfType<AnimationClip>()
                            .FirstOrDefault(c=>!c.name.StartsWith("__preview__",StringComparison.Ordinal));
                        if(!clip || !clip.legacy)throw new Exception("Missing Legacy clip "+action);
                        var curves=AnimationUtility.GetCurveBindings(clip).Where(b=>b.type==typeof(Transform)&&b.path.Length>0).ToArray();
                        if(curves.Length==0)throw new Exception("No transform tracks for "+action);
                        foreach(var binding in curves)
                            if(!obj.transform.Find(binding.path))throw new Exception("Unbound "+action+" track "+binding.path);
                        legacy.AddClip(clip,action);
                        if(action=="Idle") legacy.clip=clip;
                    }
                    legacy.playAutomatically=true;
                    string output="Assets/Stork/"+name+".prefab"; // same path every time, so links to it survive a rebuild
                    if(!PrefabUtility.SaveAsPrefabAsset(obj,output)) throw new Exception("Failed to save "+output);
                    Debug.Log("Built "+output+" with all Legacy clips. Check materials and forward direction in your match scene.");
                }
                finally {UnityEngine.Object.DestroyImmediate(obj);}
            }
            LinkToPlayer();
        }
        const string PlayerPath="Assets/Prefabs/Player.prefab";
        static void LinkToPlayer()
        {
            var root=PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var visual=root.GetComponent<FrogVisual>();
                visual.storkBody=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stork/Stork_Character.prefab");
                visual.storkArms=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stork/Stork_Arms.prefab");
                PrefabUtility.SaveAsPrefabAsset(root,PlayerPath);
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        static void Configure(string path,bool animated)
        {
            var imp=AssetImporter.GetAtPath(path) as ModelImporter;
            if(imp==null)throw new FileNotFoundException(path);
            imp.animationType=ModelImporterAnimationType.Legacy;
            imp.preserveHierarchy=true;
            imp.importAnimation=animated;
            if(animated)
            {
                var clips=imp.defaultClipAnimations;
                if(clips.Length!=1) throw new Exception("Expected one take in "+path);
                var file=Path.GetFileNameWithoutExtension(path);
                clips[0].name=file.Substring(file.StartsWith("Stork_Arms_")?11:6);
                clips[0].wrapMode=path.EndsWith("_Peck.fbx")||path.EndsWith("_Jump.fbx")||path.EndsWith("_NeckStretch.fbx")?WrapMode.Once:WrapMode.Loop;
                imp.clipAnimations=clips;
            }
            imp.SaveAndReimport();
        }
    }
}
