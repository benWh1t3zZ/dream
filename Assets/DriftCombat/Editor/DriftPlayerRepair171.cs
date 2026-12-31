using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DriftCombat.EditorTools
{
    public static class DriftPlayerRepair171
    {
        const string Controller = "MoonTrial.PlayerController2D";
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
        static MonoBehaviour FindPlayer(Scene scene)
        {
            var matches = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(m => m && m.name == "Player" && m.GetType().FullName == Controller).ToArray();
            Require(matches.Length == 1, "场景中需要唯一的 Player 和 MoonTrial.PlayerController2D。");
            return matches[0];
        }
        static FieldInfo Field(MonoBehaviour m, string name)
        {
            var f = m.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.IgnoreCase);
            Require(f != null, "当前脚本缺少字段 " + name + "。请提供 PlayerController2D.cs。");
            return f;
        }
        static void Inspect(MonoBehaviour m)
        {
            var kind = Field(m,"bodyCollider").FieldType;
            Require(kind == typeof(PolygonCollider2D) || kind == typeof(BoxCollider2D) || kind == typeof(CapsuleCollider2D) || kind == typeof(Collider2D),
                    "本地地形碰撞体需要 " + kind.Name + "，为避免改变形状，已停止。");
            Require(Field(m,"hurtbox").FieldType.IsAssignableFrom(typeof(CapsuleCollider2D)), "Hurtbox 需要其他类型。");
            Require(m.GetComponent<Rigidbody2D>() && m.GetComponent<CapsuleCollider2D>(), "Player 缺少刚体或原胶囊。");
            Require(m.GetComponents<Collider2D>().Length == 1, "请从原版 DriftCombat 场景运行。已有多个碰撞体，未重复添加。");
            Require(Field(m,"feet").GetValue(m) is Transform feet && feet &&
                    Field(m,"art").GetValue(m) is SpriteRenderer sprite && sprite &&
                    Field(m,"groundLayer").GetValue(m) is LayerMask mask && mask.value != 0,
                    "请检查 Feet、Art 和 Ground Layer。");
        }
        [MenuItem("Tools/Drift Combat/Repair Player 1.7.2 (Scene Copy)")]
        public static void Repair()
        {
            try
            {
                var s = SceneManager.GetActiveScene();
                Require(!EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.sceneCount == 1 &&
                        s.path == "Assets/DriftCombat/DriftCombat.unity",
                        "退出播放模式，只打开 Assets/DriftCombat/DriftCombat.unity，再运行修复。");
                Require(!s.isDirty,"请先保存或撤销当前修改，再运行修复。");
                Inspect(FindPlayer(s));
                var path = AssetDatabase.GenerateUniqueAssetPath("Assets/DriftCombat/DriftCombat_Fixed.unity");
                Require(EditorSceneManager.SaveScene(s,path,true),"场景副本保存失败。");
                var copy = EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
                Require(copy.path == path,"未打开副本。");
                var player = FindPlayer(copy);
                Inspect(player);
                var go = player.gameObject;
                var old = go.GetComponent<CapsuleCollider2D>();
                var type = Field(player,"bodyCollider").FieldType;
                Collider2D terrain;
                CapsuleCollider2D hurt;
                if (type == typeof(PolygonCollider2D))
                {
                    var poly = go.AddComponent<PolygonCollider2D>();
                    float x = old.size.x * .5f, y = old.size.y * .5f;
                    float cut = Mathf.Min(x,y) * .45f;
                    poly.offset = old.offset;
                    poly.sharedMaterial = old.sharedMaterial;
                    poly.pathCount = 1;
                    poly.SetPath(0, new Vector2[] {
                        new Vector2(-x+cut,-y), new Vector2(x-cut,-y),
                        new Vector2(x,-y+cut), new Vector2(x,y-cut),
                        new Vector2(x-cut,y), new Vector2(-x+cut,y),
                        new Vector2(-x,y-cut), new Vector2(-x,-y+cut)
                    });
                    terrain = poly;
                    hurt = old;
                }
                else if (type == typeof(BoxCollider2D))
                {
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = old.size;
                    box.offset = old.offset;
                    box.sharedMaterial = old.sharedMaterial;
                    terrain = box;
                    hurt = old;
                }
                else
                {
                    terrain = old;
                    hurt = go.AddComponent<CapsuleCollider2D>();
                    hurt.direction = old.direction;
                    hurt.size = old.size;
                    hurt.offset = old.offset;
                }
                terrain.isTrigger = false;
                terrain.enabled = true;
                hurt.isTrigger = true;
                hurt.enabled = true;
                var rb = go.GetComponent<Rigidbody2D>();
                Field(player,"body").SetValue(player,rb);
                Field(player,"bodyCollider").SetValue(player,terrain);
                Field(player,"hurtbox").SetValue(player,hurt);
                EditorUtility.SetDirty(player);
                EditorUtility.SetDirty(terrain);
                EditorUtility.SetDirty(hurt);
                EditorSceneManager.MarkSceneDirty(copy);
                Require(EditorSceneManager.SaveScene(copy),"无法保存修复后的副本。");
                var reopened = EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
                var check = FindPlayer(reopened);
                var ground = Field(check,"bodyCollider").GetValue(check) as Collider2D;
                var hit = Field(check,"hurtbox").GetValue(check) as CapsuleCollider2D;
                Require(ground && hit && ground != hit && ground.enabled && hit.enabled && !ground.isTrigger &&
                        hit.isTrigger && ground.attachedRigidbody && ground.attachedRigidbody == hit.attachedRigidbody &&
                        ground.attachedRigidbody == Field(check,"body").GetValue(check) as Rigidbody2D,
                        "重新打开后碰撞绑定未通过，请保留控制台信息。");
                if (type == typeof(PolygonCollider2D))
                {
                    var poly = ground as PolygonCollider2D;
                    Require(poly && poly.pathCount == 1 && poly.GetPath(0).Length == 8 &&
                        Mathf.Abs(poly.offset.y + poly.GetPath(0).Min(pt => pt.y) -
                            (hit.offset.y - hit.size.y*.5f)) < .0001f,
                        "多边形保存后脚底校验失败。");
                }
                Selection.activeGameObject = check.gameObject;
                Debug.Log("Drift 1.7.2 已修复副本 " + path + "，地形为 " + ground.GetType().Name + "，受击为独立胶囊触发器。",check);
            }
            catch(Exception e)
            {
                Debug.LogError("Drift 修复停止，原场景未改动。"+e.Message);
            }
        }
    }
}
