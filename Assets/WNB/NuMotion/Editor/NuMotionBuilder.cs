using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace WNB.NuMotion.Editor
{
    public static class NuMotionBuilder
    {
        const string Root = "Assets/WNB/NuMotion/";
        const float Rate = 60f;
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static IEnumerable<string[]> Rows(string name) =>
            File.ReadLines(Root + name + ".csv").Where(s => s.Length > 0).Select(s => s.Split(','));

        [MenuItem("Tools/WNB/Nu/Build animation assets")]
        public static void Build()
        {
            var sprites = new Dictionary<string, Sprite>();
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            try
            {
                var sheets = Rows("Layout").GroupBy(r => r[0]).ToArray();
                for (int i = 0; i < sheets.Length; i++)
                {
                    var sheet = sheets[i];
                    EditorUtility.DisplayProgressBar("怒", sheet.Key, (float)i / sheets.Length);
                    string path = Root + "Sheets/" + sheet.Key + ".png";
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) throw new FileNotFoundException(path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    importer.spritePixelsPerUnit = 128;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.maxTextureSize = 2048;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteGenerateFallbackPhysicsShape = false;
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                    var dp = factories.GetSpriteEditorDataProviderFromObject(importer);
                    dp.InitSpriteEditorDataProvider();
                    var ids = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
                    int height = AssetDatabase.LoadAssetAtPath<Texture2D>(path).height;
                    var rects = sheet.Select(r => new SpriteRect {
                        name = r[1],
                        spriteID = ids.ContainsKey(r[1]) ? ids[r[1]] : UnityEditor.GUID.Generate(),
                        rect = new Rect(F(r[2]), height - F(r[3]) - F(r[5]), F(r[4]), F(r[5])),
                        alignment = SpriteAlignment.Custom,
                        pivot = new Vector2(F(r[6]), F(r[7]))
                    }).ToArray();
                    dp.SetSpriteRects(rects);
                    var pairs = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
                    pairs.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
                    dp.Apply();
                    importer.SaveAndReimport();
                    foreach (var s in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                        sprites.Add(s.name, s);
                }
                var groups = Rows("Timeline").GroupBy(r => r[0]).ToArray();
                if (sprites.Count != 5774 || groups.Length != 89)
                    throw new InvalidDataException("Check sprite and clip counts.");
                string folder = Root + "Generated/";
                if (!AssetDatabase.IsValidFolder(folder.TrimEnd('/')))
                    AssetDatabase.CreateFolder(Root.TrimEnd('/'), "Generated");
                foreach (var group in groups)
                {
                    var rows = group.ToArray();
                    Make(folder + group.Key + ".anim", rows, sprites, false);
                }
                string demo = folder + "Preview";
                var clip = Make(demo + ".anim", groups.Single(g => g.Key == "TRN_ALL").ToArray(), sprites, true);
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(demo + ".controller");
                if (controller == null)
                {
                    controller = AnimatorController.CreateAnimatorControllerAtPath(demo + ".controller");
                    controller.AddMotion(clip);
                }
                var go = new GameObject("Nu_AnimationPreview");
                try
                {
                    go.AddComponent<Animator>().runtimeAnimatorController = controller;
                    var body = new GameObject("Body");
                    body.transform.SetParent(go.transform, false);
                    body.AddComponent<SpriteRenderer>().sprite = sprites["bridge_0000"];
                    var prefab = PrefabUtility.SaveAsPrefabAsset(go, demo + ".prefab");
                    Selection.activeObject = prefab;
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
                AssetDatabase.SaveAssets();
                Debug.Log("怒 | 5774 sprites / 89 clips + Preview.prefab");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        static AnimationClip Make(string path, string[][] rows, Dictionary<string, Sprite> sprites, bool demo)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.frameRate = Rate;
            var keys = new ObjectReferenceKeyframe[rows.Length];
            var x = new AnimationCurve();
            var y = new AnimationCurve();
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (int.Parse(row[2]) != i) throw new InvalidDataException(path);
                keys[i] = new ObjectReferenceKeyframe { time = i / Rate, value = sprites[row[3]] };
                if (demo)
                {
                    x.AddKey(i / Rate, F(row[4]));
                    y.AddKey(i / Rate, F(row[5]));
                }
            }
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(demo ? "Body" : "", typeof(SpriteRenderer), "m_Sprite"), keys);
            if (demo)
            {
                clip.SetCurve("Body", typeof(Transform), "localPosition.x", x);
                clip.SetCurve("Body", typeof(Transform), "localPosition.y", y);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0;
            settings.stopTime = rows.Length / Rate;
            settings.loopTime = rows[0][0] == "IDL_01";
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
