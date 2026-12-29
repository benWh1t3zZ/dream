using System;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace DreamHero.EditorTools
{
    public sealed class DreamHeroBuilder : EditorWindow
    {
        const string Root = "Assets/DreamHero";
        const string Target = Root + "/Generated";
        float ppu = 100;
        string bindingPath = "";
        bool onlyDeath = true;

        [MenuItem("Tools/Dream Hero/Build Clips")]
        static void Open() { GetWindow<DreamHeroBuilder>("Dream Hero"); }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Select a SpriteRenderer in the Hierarchy to copy the binding path and PPU. Output goes to a new folder. No Controller is modified.", MessageType.Info);
            if (GUILayout.Button("Read selected SpriteRenderer"))
            {
                var go = Selection.activeGameObject;
                var sr = go ? go.GetComponent<SpriteRenderer>() : null;
                var animator = sr ? sr.GetComponentInParent<Animator>() : null;
                if (sr && animator)
                {
                    bindingPath = AnimationUtility.CalculateTransformPath(sr.transform, animator.transform);
                    if (sr.sprite) ppu = sr.sprite.pixelsPerUnit;
                }
                else ShowNotification(new GUIContent("Select a SpriteRenderer under an Animator"));
            }
            ppu = EditorGUILayout.FloatField("Pixels Per Unit", ppu);
            bindingPath = EditorGUILayout.TextField("Renderer path", bindingPath);
            onlyDeath = EditorGUILayout.Toggle("Death only", onlyDeath);
            using (new EditorGUI.DisabledScope(ppu <= 0 || EditorApplication.isPlaying))
                if (GUILayout.Button("Build 60 FPS clips"))
                    Build();
        }

        static Sprite Import(string path, int width, int height, Vector2 pivot, float scale)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) throw new IOException("Missing texture " + path);
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            if (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single ||
                settings.spriteAlignment != (int)SpriteAlignment.Custom ||
                (settings.spritePivot - pivot).sqrMagnitude > 1e-10f ||
                settings.spriteMeshType != SpriteMeshType.FullRect ||
                ti.mipmapEnabled || ti.filterMode != FilterMode.Point ||
                !Mathf.Approximately(ti.spritePixelsPerUnit, scale) ||
                ti.textureCompression != TextureImporterCompression.Uncompressed ||
                ti.npotScale != TextureImporterNPOTScale.None || !ti.alphaIsTransparency)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(settings);
                ti.spritePixelsPerUnit = scale;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Point;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sp || sp.rect.width != width || sp.rect.height != height ||
                Vector2.Distance(sp.pivot, Vector2.Scale(pivot, sp.rect.size)) > .1f)
                throw new InvalidDataException("Verify texture size / pivot: " + path);
            return sp;
        }

        void Build()
        {
            string file = Root + "/Data/Clips.csv";
            if (!File.Exists(file)) { Debug.LogError("Expected " + file); return; }
            string[] rows = File.ReadAllLines(file);
            if (!AssetDatabase.IsValidFolder(Target)) AssetDatabase.CreateFolder(Root, "Generated");
            string dir = AssetDatabase.GenerateUniqueAssetPath(Target + (onlyDeath ? "/Test" : "/Clips"));
            string guid = AssetDatabase.CreateFolder(Target, Path.GetFileName(dir));
            dir = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(dir)) throw new IOException("Cannot create clip folder");
            int count = 0;
            var sources = new System.Collections.Generic.List<Sprite>();
            var dict = new System.Collections.Generic.Dictionary<string,Sprite[]>();
            try
            {
                for (int row = 1; row < rows.Length; row++)
                {
                    if (string.IsNullOrWhiteSpace(rows[row])) continue;
                    string[] d = rows[row].Split(',');
                    string id = d[0];
                    if (onlyDeath && id != "Death") continue;
                    int n = int.Parse(d[1]), w = int.Parse(d[2]), h = int.Parse(d[3]);
                    var pivot = new Vector2(float.Parse(d[4])/w, float.Parse(d[5])/h);
                    var keys = new ObjectReferenceKeyframe[n];
                    for (int i = 0; i < n; i++)
                    {
                        if (EditorUtility.DisplayCancelableProgressBar("Dream Hero", id + "   " + (i+1) + " / " + n,
                            onlyDeath ? (float)i/n : (row - 1 + (float)i/n)/(rows.Length - 1))) return;
                        string path = Root + "/Frames/" + id + "/" + (i+1).ToString("D3") + ".png";
                        keys[i] = new ObjectReferenceKeyframe { time = i/60f, value = Import(path,w,h,pivot,ppu) };
                    }
                    var sprites = Array.ConvertAll(keys, key => (Sprite)key.value);
                    dict[id] = sprites;
                    if (id == "A1" || id == "A2" || id == "A3" || id.StartsWith("Exit") || id.StartsWith("AttackToRun"))
                        sources.AddRange(sprites);
                    var clip = new AnimationClip { name = id, frameRate = 60f };
                    string pathToSprite = id == "AirDodgeFX" ? "" : bindingPath.Trim().Trim('/');
                    var binding = EditorCurveBinding.PPtrCurve(pathToSprite, typeof(SpriteRenderer), "m_Sprite");
                    AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
                    var config = AnimationUtility.GetAnimationClipSettings(clip);
                    config.loopTime = d[6].Trim() == "1";
                    config.stopTime = n/60f;
                    AnimationUtility.SetAnimationClipSettings(clip, config);
                    AssetDatabase.CreateAsset(clip, dir + "/" + id + ".anim");
                    count++;
                }
                if (!onlyDeath)
                {
                    if (sources.Count != 254) throw new InvalidDataException("Expected 254 attack and recovery sprites");
                    var set = ScriptableObject.CreateInstance<DreamHero.DreamCancelSet>();
                    set.interruptible = sources.ToArray();
                    set.meteor = dict["AirDodgeFX"];
                    set.toIdle = dict["Dodge"];
                    set.toRun = dict["DodgeRun"];
                    AssetDatabase.CreateAsset(set, dir + "/CancelSet.asset");
                }
                Debug.Log("Dream Hero: " + count + " clips in " + dir);
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<DefaultAsset>(dir);
            }
            finally { EditorUtility.ClearProgressBar(); AssetDatabase.SaveAssets(); }
        }
    }
}
