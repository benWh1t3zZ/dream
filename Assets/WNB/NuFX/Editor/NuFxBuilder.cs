using UnityEngine;
using UnityEditor;
using WNB.NuCombat;
namespace WNB.NuFX {
 public static class NuFxBuilder {
    [MenuItem("Tools/WNB/Nu/Build FX prefab")]
    public static void Build(){
        const string input="Assets/WNB/NuCombat/NuEnemy.prefab";
        if(!AssetDatabase.LoadAssetAtPath<GameObject>(input))throw new System.IO.FileNotFoundException("请先执行 Build combat prefab",input);
        var go=PrefabUtility.LoadPrefabContents(input);
        try{
            if(!go.GetComponent<NuEnemy>())throw new System.InvalidOperationException("缺少 NuEnemy");
            if(!go.GetComponent<NuFx>())go.AddComponent<NuFx>();
            var asset=PrefabUtility.SaveAsPrefabAsset(go,"Assets/WNB/NuFX/NuEnemyFX.prefab");
            if(!asset)throw new System.IO.IOException("生成失败");
            Selection.activeObject=asset;
        }finally{PrefabUtility.UnloadPrefabContents(go);}
    }
 }
}
