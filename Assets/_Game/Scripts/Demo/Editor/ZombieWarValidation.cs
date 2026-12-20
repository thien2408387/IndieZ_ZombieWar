using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using ZombieWar.Level;
using ZombieWar.Enemy;
using ZombieWar.Player;
using ZombieWar.Bomb;
using ZombieWar.UI;
using System.Linq;
using Object=UnityEngine.Object;

[InitializeOnLoad]
static class ZombieWarValidation
{
    const string Key="ZombieWarGameplayTest";
    [MenuItem("Tools/ZombieWar/FitHud")]
    static void Fit()
    {
        Debug.Log("ZombieWar target "+EditorUserBuildSettings.activeBuildTarget);
        foreach(string name in new[]{"Menu","Gameplay"}){
            var scene=EditorSceneManager.OpenScene("Assets/_SDK/Template/Scenes/"+name+".unity",OpenSceneMode.Additive);
            try{
                var canvas=scene.GetRootGameObjects().SelectMany(a=>a.GetComponentsInChildren<Canvas>(true)).First(a=>a.name=="Canvas");
                var root=canvas.transform;
                if(root.Find("SafeArea"))continue;
                var controls=root.Cast<Transform>().Where(t=>!new[]{"Background","Shade","DamageTint"}.Contains(t.name)).ToArray();
                var area=new GameObject("SafeArea",typeof(RectTransform),typeof(HudSafeArea));
                SceneManager.MoveGameObjectToScene(area,scene);
                var rect=(RectTransform)area.transform;
                rect.SetParent(root,false);
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.sizeDelta=Vector2.zero;
                foreach(var t in controls)t.SetParent(rect,false);
                Debug.Log("ZombieWar safe "+name+" "+string.Join(",",controls.Select(t=>t.name)));
                EditorSceneManager.SaveScene(scene);
            }finally{EditorSceneManager.CloseScene(scene,true);}
        }
    }

    static ZombieWarValidation(){EditorApplication.update+=Tick;}
    [MenuItem("Tools/ZombieWar/GameplayTest")]
    static void Run()
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().name!="Loading")return;
        SessionState.SetBool(Key,true);
        EditorApplication.isPlaying=true;
    }
    static int phase,last,level;
    static bool pulse,giant,burst;
    static double next;
    static readonly System.Reflection.FieldInfo input=typeof(Joystick).GetField("input",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||!EditorApplication.isPlaying||next>EditorApplication.timeSinceStartup)return;
        next=EditorApplication.timeSinceStartup+.08;
        Application.runInBackground=true;
        if(phase==0){
            var play=GameObject.Find("PlayButton");
            if(!play||Time.timeSinceLevelLoad<1)return;
            play.GetComponent<Button>().onClick.Invoke();
            phase=1;return;
        }
        var boot=Object.FindFirstObjectByType<LevelMapBootstrap>();
        var wave=Object.FindFirstObjectByType<WaveManager>();
        var flow=Object.FindFirstObjectByType<ZombieWarGameFlow>();
        var hp=Object.FindFirstObjectByType<PlayerHealth>();
        if(!boot||!boot.IsMapReady||!wave||!flow||!hp||Time.timeSinceLevelLoad<1)return;
        if(phase==1){
            level=boot.LevelNumber;
            Debug.Log($"ZombieWar start {boot.CurrentMap.name} {Screen.width}x{Screen.height} safe={Screen.safeArea} shader={Shader.Find("ZombieWar/URP/ZombieDissolve")}");
            foreach(float x in new[]{-11.8f,11.8f}){
                var path=new NavMeshPath();
                NavMesh.CalculatePath(new Vector3(x,0,-5),new Vector3(x,0,5),NavMesh.AllAreas,path);
                NavMesh.SamplePosition(new Vector3(x,1,0),out var top,1,NavMesh.AllAreas);
                Debug.Log("ZombieWar ramp "+x+" "+path.status+" top="+top.position+" corners="+string.Join(" ",path.corners.Select(v=>v.ToString())));
            }
            phase=2;last=-1;
        }
        if(phase==2){
            if(flow.IsFinished){
                Debug.Log($"ZombieWar finish {level} win={flow.HasWon} t={flow.SurvivalSeconds} kills={wave.KillCount} giant={giant}");
                phase=3;return;
            }
            float t=flow.SurvivalSeconds;
            if(t>114&&t<115&&!System.IO.File.Exists("WaveBanner.png"))ScreenCapture.CaptureScreenshot("WaveBanner.png");
            if(!pulse&&t>3){
                var button=GameObject.Find("PulseButton").GetComponent<Button>();
                button.onClick.Invoke();
                Debug.Log("ZombieWar pulse="+(Object.FindFirstObjectByType<BombController>()!=null)+" disabled="+!button.interactable);
                pulse=true;
            }
            if(!burst&&GameObject.Find("PulseBurst(Clone)")){
                Debug.Log("ZombieWar burst ok");burst=true;
            }
            if(t>5&&Time.timeScale==1){
                ScreenCapture.CaptureScreenshot("GameplayHud.png");
                Time.timeScale=4;
            }
            if(!giant&&t>120){
                var big=Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault(e=>e.transform.localScale.x>2);
                if(big&&Vector3.Distance(big.transform.position,hp.transform.position)<7){giant=true;Debug.Log("ZombieWar giant "+big.transform.localScale);ScreenCapture.CaptureScreenshot("GiantWave.png");}
            }
            var stick=Object.FindFirstObjectByType<Joystick>();
            var pos=hp.transform.position;
            Vector2 desired=new Vector2(Mathf.Cos(t*.78f),Mathf.Sin(t*.78f))*3.6f;
            input.SetValue(stick,(desired-new Vector2(pos.x,pos.z)).normalized);
            if(t>8 && hp.GetComponent<BombThrower>().SecondsRemaining==0)GameObject.Find("PulseButton").GetComponent<Button>().onClick.Invoke();
            if((int)t/20!=last){
                last=(int)t/20;
                Debug.Log($"ZombieWar play {t:F1} {wave.KillCount} alive={wave.AliveCount} hp={hp.NormalizedHealth} memMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} gcMB={UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong()/1048576}");
            }
            if(t>245){
                Debug.LogError("Wave validation timed out.");
                Time.timeScale=1;
                SessionState.SetBool(Key,false);
                EditorApplication.isPlaying=false;
            }
        }else if(phase==3){
            var retry=GameObject.Find("ReplayButton");
            if(!retry)return;
            Time.timeScale=1;
            retry.GetComponent<Button>().onClick.Invoke();
            phase=4;return;
        }else if(phase==4&&!flow.IsFinished&&wave.ElapsedTime>1){
            Debug.Log("ZombieWar retry "+boot.CurrentMap.name+" hp="+hp.NormalizedHealth+" count="+wave.KillCount+" scale="+Time.timeScale);
            Time.timeScale=1;
            SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;
        }
    }
}