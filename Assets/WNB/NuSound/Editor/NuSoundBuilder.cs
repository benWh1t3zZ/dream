using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using WNB.NuCombat;
namespace WNB.NuSound {
 public static class NuSoundBuilder {
    [MenuItem("Tools/WNB/Nu/Build sound prefab")]
    public static void Build(){
        const string input="Assets/WNB/NuFX/NuEnemyFX.prefab",root="Assets/WNB/NuSound/";
        if(!AssetDatabase.LoadAssetAtPath<GameObject>(input))throw new FileNotFoundException("先执行 Build FX prefab",input);
        var table=AssetDatabase.LoadAssetAtPath<TextAsset>(root+"Cues.csv");
        if(!table)throw new FileNotFoundException("Cues.csv");
        var clips=new List<AudioClip>();
        foreach(var p in Directory.GetFiles(root+"Audio","Nu_*.wav")){
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(p.Replace('\\','/'));
            if(!clip)throw new FileNotFoundException(p);
            clips.Add(clip);
        }
        new NuCueClock(table.text,key=>clips.Exists(c=>c.name=="Nu_"+key));
        var go=PrefabUtility.LoadPrefabContents(input);
        try{
            if(!go.GetComponent<NuEnemy>())throw new System.InvalidOperationException("缺少 NuEnemy");
            var s=go.GetComponent<NuSoundPlayer>();
            if(!s)s=go.AddComponent<NuSoundPlayer>();
            s.cueTable=table;s.library=clips.ToArray();
            var result=PrefabUtility.SaveAsPrefabAsset(go,root+"NuEnemySound.prefab");
            if(!result)throw new IOException("保存失败");
            Selection.activeObject=result;
        }finally{PrefabUtility.UnloadPrefabContents(go);}
    }
 }
}
