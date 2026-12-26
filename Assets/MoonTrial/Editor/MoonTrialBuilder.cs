#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using P = MoonTrial.PlayerController2D;

namespace MoonTrial
{
    // 只配置随包的贴图。每次新建输出目录，保留之前的关卡。
    public static class MoonTrialBuilder
    {
        const string Root = "Assets/MoonTrial";
        static string output;
        static Material material;
        static int ground;
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        [MenuItem("Tools/Moon Trial/Build Test Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ground = LayerMask.NameToLayer("Ground");
            if (ground < 0)
            {
                EditorUtility.DisplayDialog("Moon Trial", "请在 Tags and Layers 新增 Ground 层，再运行此菜单。", "确定");
                return;
            }
            if (!AssetDatabase.IsValidFolder(Root + "/Frames") ||
                !AssetDatabase.IsValidFolder(Root + "/Scenery"))
            {
                EditorUtility.DisplayDialog("Moon Trial", "请将完整资源放到 Assets/MoonTrial 下。", "确定");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            sprites.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Frames" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Import(path, 120, 0.1f);
            }
            foreach (string name in new[] { "Twilight", "Floor", "Ledge", "Target" })
                Import(Root + "/Scenery/" + name + ".png",
                    name == "Ledge" || name == "Target" ? 200 : 100, name == "Ledge" ? 1f : 0.5f);

            output = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Root, "Level"));
            if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("无法创建关卡目录");
            Shader shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                ? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") : null;
            if (!shader) shader = Shader.Find("Sprites/Default");
            material = shader ? new Material(shader) : null;
            if (material) AssetDatabase.CreateAsset(material, output + "/Unlit.mat");
            var friction = new PhysicsMaterial2D("Slide") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(friction, output + "/Slide.physicsMaterial2D");
            var controller = MakeAnimator();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Transform world = Node("World", null, 0f, 0f);
            Art(Node("Background", world, 0f, 6f), "Twilight", -20);
            Transform platforms = Node("Platforms", world, 0f, 0f);
            Transform floor = Node("Floor", platforms, 0f, -1f);
            Art(floor, "Floor", 0);
            Box(floor, 36f, 2f, ground);
            for (int i = 0; i < 4; i++)
            {
                Transform ledge = Node("Ledge" + (i + 1), platforms, -7f + 5.2f * i, 2.2f * (i + 1));
                Art(ledge, "Ledge", 0);
                Box(ledge, 3.6f, 0.5f, ground).offset = new Vector2(0f, -0.25f);
            }
            Transform walls = Node("Bounds", world, 0f, 0f);
            Box(Node("Left", walls, -18.5f, 6f), 1f, 18f, ground);
            Box(Node("Right", walls, 18.5f, 6f), 1f, 18f, ground);
            Box(Node("Ceiling", walls, 0f, 14.5f), 36f, 1f, ground);
            Transform spawn = Node("Spawn", world, -12.5f, 0.03f);
            Transform dummy = Node("Dummy", world, -11.1f, 0.75f);
            var dummyArt = Art(dummy, "Target", 2);
            Box(dummy, 0.84f, 1.5f, 0).isTrigger = true;
            dummy.gameObject.AddComponent<DummyTarget2D>().art = dummyArt;

            Transform player = Node("Player", null, spawn.position.x, spawn.position.y);
            var go = player.gameObject;
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 3f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            var capsule = go.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.76f, 1.6f);
            capsule.offset = new Vector2(0f, 0.8f);
            capsule.sharedMaterial = friction;
            var visual = Node("Visual", player, 0f, 0f);
            var art = Art(visual, "idle_01", 5);
            art.flipX = true;
            var anim = visual.gameObject.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.runtimeAnimatorController = controller;
            var p = go.AddComponent<P>();
            p.body = body;
            p.bodyCollider = capsule;
            p.feet = Node("Feet", player, 0f, 0.02f);
            p.art = art;
            p.animator = anim;
            p.groundLayer = 1 << ground;
            var attack = go.AddComponent<PlayerAttack2D>();
            attack.attackPoint = Node("AttackPoint", player, 1.14f, 0.64f);
            attack.hitLayers = 1; // Default 层上的靶子。

            var cameraGo = Node("Main Camera", null, -8.75f, 3.2f).gameObject;
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position += Vector3.back * 10f;
            var cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.19f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<CameraFollow2D>().target = player;
            if (!EditorSceneManager.SaveScene(scene, output + "/MoonTrial.unity"))
                throw new InvalidOperationException("关卡保存失败，请另存场景。");
            Selection.activeGameObject = go;
            Debug.Log("测试场景已生成 " + scene.path);
        }

        static void Import(string path, int ppu, float pivotY)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException("找不到贴图 " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(0.5f, pivotY);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.spritePixelsPerUnit = ppu;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite) throw new InvalidOperationException("未生成 Sprite " + path);
            sprites[System.IO.Path.GetFileNameWithoutExtension(path)] = sprite;
        }

        static Transform Node(string name, Transform parent, float x, float y)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, 0f);
            return t;
        }

        static SpriteRenderer Art(Transform t, string key, int order)
        {
            var r = t.gameObject.AddComponent<SpriteRenderer>();
            r.sprite = sprites[key];
            r.sortingOrder = order;
            if (material) r.sharedMaterial = material;
            return r;
        }

        static BoxCollider2D Box(Transform t, float w, float h, int layer)
        {
            t.gameObject.layer = layer;
            var box = t.gameObject.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w, h);
            box.offset = Vector2.zero;
            return box;
        }

        // Animator 与 SpriteRenderer 同挂 Visual，因此曲线路径为空。
        static AnimatorState State(AnimatorStateMachine sm, string name, int x, int y,
            string pattern, int first, int last, float fps, bool loop = false, bool optional = false)
        {
            var keys = new ObjectReferenceKeyframe[last - first + 1];
            for (int i = first; i <= last; i++)
            {
                string key = string.Format(pattern, i);
                if (!sprites.TryGetValue(key, out Sprite sprite))
                {
                    if (!optional) throw new InvalidOperationException("缺少动画帧 " + key);
                    Debug.LogWarning("未找到 " + key + "，跳过可选动画 " + name);
                    return null;
                }
                keys[i - first] = new ObjectReferenceKeyframe { time = (i - first) / fps, value = sprite };
            }
            var clip = new AnimationClip { name = name, frameRate = fps };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, output + "/" + name + ".anim");
            var state = sm.AddState(name, new Vector3(x, y, 0));
            state.motion = clip;
            return state;
        }

        static AnimatorStateTransition Link(AnimatorStateMachine sm, AnimatorState from,
            AnimatorState to, string param, AnimatorConditionMode mode, float value = 0f)
        {
            var t = from ? from.AddTransition(to) : sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.canTransitionToSelf = param == P.Jump;
            t.AddCondition(mode, value, param);
            return t;
        }

        static AnimatorController MakeAnimator()
        {
            var c = AnimatorController.CreateAnimatorControllerAtPath(output + "/Hero.controller");
            c.AddParameter(P.Speed, AnimatorControllerParameterType.Float);
            c.AddParameter(P.Vertical, AnimatorControllerParameterType.Float);
            foreach (string key in new[] { P.Ground, P.Dash, P.Attack })
                c.AddParameter(key, AnimatorControllerParameterType.Bool);
            c.AddParameter(P.Jump, AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;
            var idle = State(sm, "Idle", 310, 40, "idle_{0:00}", 1, 8, 6.25f, true);
            var run = State(sm, "Run", 610, 40, "run_{0:00}", 1, 8, 100f / 7f, true);
            var jump = State(sm, "Jump", 310, 170, "jump_{0:00}", 3, 5, 10);
            var fall = State(sm, "Fall", 610, 170, "jump_{0:00}", 5, 6, 10);
            var dash = State(sm, "Dash", 310, 320, "dodge_{0:00}", 1, 24, 50, optional: true);
            var attack = State(sm, "Attack", 610, 320, "{0:00}_1A_{0:00}", 1, 4, 12.5f, optional: true);
            sm.defaultState = idle;
            const AnimatorConditionMode yes = AnimatorConditionMode.If, no = AnimatorConditionMode.IfNot;
            const AnimatorConditionMode gt = AnimatorConditionMode.Greater, lt = AnimatorConditionMode.Less;
            Link(sm, null, jump, P.Jump, yes);
            if (dash) Link(sm, null, dash, P.Dash, yes);
            if (attack) Link(sm, null, attack, P.Attack, yes);
            Link(sm, idle, run, P.Speed, gt, 0.05f).AddCondition(yes, 0, P.Ground);
            Link(sm, run, idle, P.Speed, lt, 0.05f).AddCondition(yes, 0, P.Ground);
            foreach (var state in new[] { idle, run, jump })
                Link(sm, state, fall, P.Vertical, lt, 0f).AddCondition(no, 0, P.Ground);
            foreach (var state in new[] { jump, fall, dash, attack })
            {
                if (!state) continue;
                string active = state == dash ? P.Dash : state == attack ? P.Attack : null;
                var running = Link(sm, state, run, P.Ground, yes);
                running.AddCondition(gt, 0.05f, P.Speed);
                // 先检查跑步，再用待机兜底，避免阈值相等时卡在空中动画。
                var standing = Link(sm, state, idle, P.Ground, yes);
                if (active == null) continue;
                running.AddCondition(no, 0, active);
                standing.AddCondition(no, 0, active);
                var rising = Link(sm, state, jump, active, no);
                rising.AddCondition(no, 0, P.Ground);
                rising.AddCondition(gt, 0, P.Vertical);
                var falling = Link(sm, state, fall, active, no);
                falling.AddCondition(no, 0, P.Ground);
                falling.AddCondition(lt, 0.001f, P.Vertical);
            }
            EditorUtility.SetDirty(sm);
            EditorUtility.SetDirty(c);
            return c;
        }
    }
}
#endif
