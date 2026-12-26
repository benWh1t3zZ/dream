#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MoonTrial
{
    public static class MoonTrialComboInstaller
    {
        const string Root = "Assets/MoonTrial";
        const string Key = PlayerAttack2D.StepKey;

        static void Message(string text) => EditorUtility.DisplayDialog("Moon Trial", text, "确定");

        [MenuItem("Tools/Moon Trial/Install 4-Hit Combo")]
        static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { Message("请先退出播放模式。"); return; }
            var go = Selection.activeGameObject;
            var p = go ? go.GetComponentInParent<PlayerController2D>() : null;
            if (!p || EditorUtility.IsPersistent(p) || !p.GetComponent<PlayerAttack2D>())
            { Message("请在 Hierarchy 选中当前场景里的 Player。"); return; }
            var anim = p.animator ? p.animator : p.GetComponentInChildren<Animator>();
            var original = anim ? anim.runtimeAnimatorController as AnimatorController : null;
            if (!original || original.layers.Length == 0)
            { Message("请确认 Visual 的 Animator 已绑定原版 Hero.controller。"); return; }
            if (original.parameters.Any(x => x.name == Key))
            { Message("该控制器已有 ComboStep，无需再次安装。"); return; }
            var source = original.layers[0].stateMachine;
            var first = FindAttack(source);
            if (!first || first.transitions.Length == 0 ||
                !source.anyStateTransitions.Any(t => t.destinationState == first))
            { Message("未找到旧版 Attack 状态及过渡，请检查当前控制器。"); return; }

            // 先准备原始帧，创建控制器副本，完成后才替换场景中的引用。
            var frames = new Sprite[16];
            for (int i = 0; i < frames.Length; i++)
            {
                int stage = i < 4 ? 2 : i < 8 ? 3 : 4;
                int index = i - (stage - 2) * 4 + 1;
                string path = $"{Root}/ComboFrames/{i+5:00}_{stage}A_{index:00}.png";
                frames[i] = Import(path);
            }
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Root, "Combo"));
            if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("无法创建 Combo 文件夹");
            string output = folder + "/HeroCombo.controller";
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), output))
                throw new InvalidOperationException("无法复制控制器");
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(output);
            c.AddParameter(Key, AnimatorControllerParameterType.Int);
            var sm = c.layers[0].stateMachine;
            var attack = FindAttack(sm);
            foreach (var t in sm.anyStateTransitions.Where(x => x.destinationState == attack))
            {
                t.AddCondition(AnimatorConditionMode.Equals, 1, Key);
                EditorUtility.SetDirty(t);
            }
            for (int stage = 2; stage <= 4; stage++)
            {
                string name = "Attack" + stage;
                var clip = new AnimationClip { name = name, frameRate = 12.5f };
                var keys = new ObjectReferenceKeyframe[stage == 4 ? 8 : 4];
                for (int j = 0; j < keys.Length; j++)
                    keys[j] = new ObjectReferenceKeyframe {
                        time = j * 0.08f, value = frames[(stage-2)*4+j] };
                AnimationUtility.SetObjectReferenceCurve(clip,
                    EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
                AssetDatabase.CreateAsset(clip, folder + "/" + name + ".anim");
                var state = sm.AddState(name, new Vector3(930, 40 + 140 * (stage-2), 0));
                state.motion = clip;
                var entry = sm.AddAnyStateTransition(state);
                entry.hasExitTime = false;
                entry.duration = 0;
                entry.canTransitionToSelf = false;
                entry.AddCondition(AnimatorConditionMode.If, 0, PlayerController2D.Attack);
                entry.AddCondition(AnimatorConditionMode.Equals, stage, Key);
                // 复用原版的落地、跑步、上升和下落退出条件。
                foreach (var old in attack.transitions)
                {
                    if (!old.destinationState) continue;
                    var exit = state.AddTransition(old.destinationState);
                    exit.hasExitTime = false;
                    exit.duration = 0;
                    foreach (var condition in old.conditions)
                        exit.AddCondition(condition.mode, condition.threshold, condition.parameter);
                    EditorUtility.SetDirty(exit);
                }
                EditorUtility.SetDirty(entry);
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(sm);
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            Undo.RecordObject(anim, "Install 4-Hit Combo");
            anim.runtimeAnimatorController = c;
            PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
            EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
            Message("已绑定 " + output + "。请保存当前场景，然后进入 Play 连点四次左键。");
        }

        static AnimatorState FindAttack(AnimatorStateMachine sm) =>
            sm.states.Select(x => x.state).FirstOrDefault(x => x && x.name == "Attack");

        static Sprite Import(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException("缺少图片 " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(0.5f, 0.1f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.spritePixelsPerUnit = 120;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite) throw new InvalidOperationException("无法导入 " + path);
            return sprite;
        }
    }
}
#endif
