using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEditor.AddressableAssets;
using ZombieWar.Bomb;
using ZombieWar.UI;
using ZombieWar.Enemy;
using Object=UnityEngine.Object;
using System.Linq;
using System.IO;

static class ZombieWarAssembly
{
    const string Art="Assets/_Game/Art/";
    const string Pref="Assets/_Game/Prefabs/";
    const string Fx=Pref+"Vfx/ZombieWar/";
    const string Level=Pref+"ZombieWar/Levels/";
    const string Data="Assets/_Game/Data/ZombieWar/";
    const string Gameplay="Assets/_SDK/Template/Scenes/Gameplay.unity";
    static void Set(Object o,string key,Object value)
    {
        if(!o||!value)throw new System.Exception(key);
        var so=new SerializedObject(o);
        so.FindProperty(key).objectReferenceValue=value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(o);
    }
    static Material MaterialFor(string name,Color color)
    {
        string path=Art+"Materials/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){
            mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat,path);
        }
        mat.color=color;
        EditorUtility.SetDirty(mat);
        return mat;
    }
    static GameObject Burst(string name,bool pulse)
    {
        var o=new GameObject(name);
        var ps=o.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var m=ps.main;
        m.loop=false; m.playOnAwake=false; m.duration=.65f;
        m.startSpeed=new ParticleSystem.MinMaxCurve(pulse?6:1,pulse?13:4);
        m.startLifetime=new ParticleSystem.MinMaxCurve(.18f,pulse?.52f:.31f);
        m.startSize=new ParticleSystem.MinMaxCurve(pulse?.15f:.04f,pulse?.48f:.15f);
        m.gravityModifier=pulse?1:.65f;
        var shape=ps.shape;shape.shapeType=pulse?ParticleSystemShapeType.Sphere:ParticleSystemShapeType.Cone;shape.radius=.08f;
        var emission=ps.emission;emission.rateOverTime=0;
        emission.SetBursts(new[]{new ParticleSystem.Burst(0,(short)(pulse?95:14))});
        var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
        var renderer=o.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial=MaterialFor(name,pulse?new Color(1f,.85f,.04f):new Color(1,.68f,.16f));
        renderer.renderMode=ParticleSystemRenderMode.Stretch;
        renderer.lengthScale=1;renderer.velocityScale=.075f;
        var prefab=PrefabUtility.SaveAsPrefabAsset(o,Fx+name+".prefab");
        Object.DestroyImmediate(o);
        return prefab;
    }

    [MenuItem("Tools/ZombieWar/Assemble")]
    static void Assemble()
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().isDirty)return;
        var scene=EditorSceneManager.OpenScene(Gameplay,OpenSceneMode.Additive);
        try{
            var player=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ZombieWar.Player.PlayerHealth>(true)).First().gameObject;
            var hud=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ZombieWarHud>(true)).First();
            if(!player.GetComponent<BombThrower>()){
                var pulse=Burst("PulseBurst",true);
                var data=ScriptableObject.CreateInstance<BombData>();
                AssetDatabase.CreateAsset(data,Data+"Pulse.asset");
                var so=new SerializedObject(data);
                so.FindProperty("damageMask").intValue=1<<3;
                so.ApplyModifiedPropertiesWithoutUndo();
                Set(data,"explosionVfxPrefab",pulse);
                Set(data,"explosionClip",AssetDatabase.LoadAssetAtPath<AudioClip>(Art+"Audio/Pulse.wav"));
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Pref+"ZombieWar/PulseOrb.prefab");
                var ability=player.AddComponent<BombThrower>();
                var point=new GameObject("PulseOrigin").transform;
                point.SetParent(player.transform,false);point.position=player.transform.position+Vector3.up*1.4f+player.transform.forward*1.25f;
                Set(ability,"throwPoint",point);Set(ability,"bombData",data);Set(ability,"bombPrefab",prefab.GetComponent<BombController>());
                var b=new GameObject("PulseButton",typeof(RectTransform),typeof(Image),typeof(Button));
                var rt=b.GetComponent<RectTransform>();rt.SetParent(hud.transform,false);
                rt.anchorMin=rt.anchorMax=new Vector2(1,0);
                rt.anchoredPosition=new Vector2(-215,405);rt.sizeDelta=new Vector2(216,128);
                var image=b.GetComponent<Image>();image.color=new Color32(92,243,218,255);
                var btn=b.GetComponent<Button>();btn.targetGraphic=image;
                var text=new GameObject("PulseLabel",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(rt,false);
                text.rectTransform.anchorMin=Vector2.zero;text.rectTransform.anchorMax=Vector2.one;text.rectTransform.sizeDelta=Vector2.zero;
                text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=40;text.fontStyle=FontStyle.Bold;
                text.color=new Color32(11,25,34,255);text.text="PULSE";text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
                Set(hud,"bombThrower",ability);Set(hud,"bombButton",btn);Set(hud,"bombLabel",text);
            }
            EditorSceneManager.SaveScene(scene);
            Debug.Log("ZombieWar 1 pulse");
        }finally{EditorSceneManager.CloseScene(scene,true);}
        var impact=Burst("ImpactSparks",false);
        var settings=AddressableAssetSettingsDefaultObject.Settings;
        var entry=settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(impact)),settings.DefaultGroup);
        entry.address="ZombieWar/Vfx/ImpactSparks";
        EditorUtility.SetDirty(settings.DefaultGroup);
        Debug.Log("ZombieWar 2 impact");
        string z="Assets/_Game/Resources_moved/ZombieWar/Zombie/";
        var zombie=PrefabUtility.LoadPrefabContents(z+"Zombie.prefab");
        try{
            Set(zombie.GetComponent<ZombieDissolve>(),"dissolveShader",Shader.Find("ZombieWar/URP/ZombieDissolve"));
            PrefabUtility.SaveAsPrefabAsset(zombie,z+"Zombie.prefab");
        }finally{PrefabUtility.UnloadPrefabContents(zombie);}
        Debug.Log("ZombieWar 3 shader");
        var boss=PrefabUtility.LoadPrefabContents(z+"ShirtlessBoss.prefab");
        try{
            boss.transform.localScale=Vector3.one*2.6f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(boss.transform);
            PrefabUtility.SaveAsPrefabAsset(boss,z+"ShirtlessBoss.prefab");
        }finally{PrefabUtility.UnloadPrefabContents(boss);}
        Debug.Log("ZombieWar 4 giant");
        string path=Level+"Checkpoint.prefab";
        var map=PrefabUtility.LoadPrefabContents(path);
        try{
            if(!map.transform.Find("West ramp")){
                foreach(int side in new[]{-1,1}){
                    for(int i=-1;i<=1;i++){
                        var deck=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        deck.name=i==0?(side<0?"West ramp":"East ramp"):"Approach";
                        deck.transform.SetParent(map.transform,false);
                        deck.transform.localPosition=new Vector3(side*11.8f,i==0?.83f:.35f,i*2.65f);
                        deck.transform.localScale=new Vector3(4.6f,.24f,i==0?2.5f:3.08f);
                        deck.transform.localRotation=Quaternion.Euler(i*19,0,0);
                        deck.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"Materials/CheckpointConcrete.mat");
                        foreach(int edge in new[]{-1,1}){
                            var stripe=GameObject.CreatePrimitive(PrimitiveType.Cube);
                            Object.DestroyImmediate(stripe.GetComponent<Collider>());
                            stripe.name="Safety stripe";stripe.transform.SetParent(deck.transform,false);
                            stripe.transform.localPosition=new Vector3(.46f*edge,.51f,0);
                            stripe.transform.localScale=new Vector3(.035f,.04f,1);
                            stripe.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"Materials/CheckpointAmber.mat");
                        }
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(map,path);
            }
        }finally{PrefabUtility.UnloadPrefabContents(map);}
        var obj=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        try{
            var surf=obj.GetComponentInChildren<NavMeshSurface>();
            var old=surf.navMeshData;
            Physics.SyncTransforms();
            surf.BuildNavMesh();
            EditorUtility.CopySerialized(surf.navMeshData,old);
            old.name="NavMesh-Checkpoint";
            EditorUtility.SetDirty(old);
            AssetDatabase.SaveAssets();
        }finally{Object.DestroyImmediate(obj);}
        Debug.Log("ZombieWar 5 nav baked");
    }
}