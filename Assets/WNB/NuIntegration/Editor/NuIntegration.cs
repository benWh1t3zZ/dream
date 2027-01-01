using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using MoonTrial;
using WNB.NuCombat;
using WNB.NuFX;
using WNB.NuSound;
namespace WNB.NuIntegration {
 public static class NuIntegration {
    const string Menu="Tools/WNB/Nu/";
    const string Path="Assets/WNB/NuSound/NuEnemySound.prefab";
    static GameObject Validate(){
        var root=AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        if(!root)throw new InvalidOperationException("先执行 Build integrated enemy");
        var e=root.GetComponent<NuEnemy>();
        var s=root.GetComponent<NuSoundPlayer>();
        if(!e||!s||!root.GetComponent<NuFx>()||!root.GetComponent<CapsuleCollider2D>())
            throw new InvalidOperationException("怒的预制体组件缺失");
        if(e.tracks==null||e.tracks.Length!=24||e.tracks.Any(t=>t==null||t.images==null||t.offsets==null||
            t.images.Length==0||t.images.Length!=t.offsets.Length||t.images.Any(x=>!x)))
            throw new InvalidOperationException("检查 NuMotion 图集切片和动作绑定");
        if(!s.cueTable||s.library==null||s.library.Length!=14||s.library.Any(x=>!x))
            throw new InvalidOperationException("请检查 NuSound 音源");
        new NuCueClock(s.cueTable.text,k=>s.library.Any(x=>x.name=="Nu_"+k));
        foreach(string n in new[]{"NuBackdrop","NuInk","NuLens"}){
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/WNB/NuFX/Resources/"+n+".shader");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("检查着色器 "+n);
        }
        return root;
    }
    [MenuItem(Menu+"Build integrated enemy")]
    public static void Build(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请退出播放再构建");
        WNB.NuMotion.Editor.NuMotionBuilder.Build();
        NuCombatBuilder.Build();
        NuFxBuilder.Build();
        NuSoundBuilder.Build();
        AssetDatabase.SaveAssets();
        Selection.activeObject=Validate();
        Debug.Log("怒已生成，24 条战斗轨道、14 个音效及特效引用已检查。");
    }
    [MenuItem(Menu+"Spawn test enemy in Play Mode")]
    public static void Spawn(){
        if(!EditorApplication.isPlaying)throw new InvalidOperationException("请先在玩家所在场景按 Play");
        var prefab=Validate();
        var p=UnityEngine.Object.FindObjectOfType<PlayerController2D>();
        if(!p||!p.hurtbox||p.IsDead)throw new InvalidOperationException("需要存活的玩家及其 hurtbox");
        var attack=p.GetComponent<PlayerAttack2D>();
        if(!attack||p.groundLayer.value==0)throw new InvalidOperationException("检查 PlayerAttack2D 和 groundLayer");
        int layers=attack.hitLayers.value & ~p.groundLayer.value;
        var cam=Camera.main;
        if(cam)layers &= cam.cullingMask;
        if(!cam||!cam.orthographic||UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
            Debug.LogWarning("完整折射和镜震需要内置管线及正交主相机");
        int layer=0;
        while(layer<32&&(layers&(1<<layer))==0)layer++;
        if(layer==32)throw new InvalidOperationException("hitLayers 需要包含相机可见的非地形层");
        var center=p.hurtbox.bounds.center;
        var size=prefab.GetComponent<CapsuleCollider2D>().size;
        foreach(float x in new[]{4f,-4f,2.5f,-2.5f}){
            Vector3 pos=center+Vector3.right*x;
            pos.z=p.transform.position.z;
            if(Physics2D.Linecast(center,pos,p.groundLayer)||Physics2D.OverlapCapsule(pos,size,CapsuleDirection2D.Vertical,0,p.groundLayer))continue;
            if(Physics2D.OverlapCircleAll(pos,.55f).Any(c=>c.GetComponentInParent<NuEnemy>()!=null))continue;
            var go=UnityEngine.Object.Instantiate(prefab,pos,Quaternion.identity);
            go.layer=layer;
            foreach(var c in go.GetComponentsInChildren<Transform>(true))c.gameObject.layer=layer;
            var e=go.GetComponent<NuEnemy>();
            e.player=p;e.walls=p.groundLayer;e.logHits=true;
            Selection.activeGameObject=go;
            Debug.Log("已生成测试用的怒。退出播放模式可移除。",go);
            return;
        }
        Debug.LogWarning("玩家两侧没有合适的生成位置，请移动到开阔区域。");
    }
 }
}
