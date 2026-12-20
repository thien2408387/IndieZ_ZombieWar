using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using System.IO;
using System.Linq;

static class ZombieWarLocalBuild
{
    [MenuItem("Tools/ZombieWar/AndroidLocal")]
    static void Queue()
    {
        if(EditorApplication.isPlaying||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)return;
        Debug.Log("ZombieWar APK queued "+Directory.GetCurrentDirectory());
        EditorApplication.update+=Build;
    }

    static void Build()
    {
        EditorApplication.update-=Build;
        var settings=AddressableAssetSettingsDefaultObject.Settings;
        var previous=settings.BuildAddressablesWithPlayerBuild;
        var bundle=EditorUserBuildSettings.buildAppBundle;
        string path="Builds/ZombieWar.apk";
        Directory.CreateDirectory("Builds");
        if(File.Exists(path))throw new System.Exception("APK exists");
        Debug.Log("ZombieWar APK begin");
        try{
            EditorUserBuildSettings.buildAppBundle=false;
            settings.BuildAddressablesWithPlayerBuild=AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer;
            AddressableAssetSettings.BuildPlayerContent(out UnityEditor.AddressableAssets.Build.AddressablesPlayerBuildResult content);
            if(!string.IsNullOrEmpty(content.Error))throw new System.Exception(content.Error);
            Debug.Log("ZombieWar APK content ready");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                locationPathName=path,target=BuildTarget.Android,options=BuildOptions.None
            });
            Debug.Log($"ZombieWar APK {report.summary.result} errors={report.summary.totalErrors} bytes={report.summary.totalSize}");
        }catch(System.Exception ex){Debug.LogError("ZombieWar APK failed "+ex);}
        finally{
            settings.BuildAddressablesWithPlayerBuild=previous;
            EditorUtility.SetDirty(settings);
            EditorUserBuildSettings.buildAppBundle=bundle;
            AssetDatabase.SaveAssets();
        }
    }
}