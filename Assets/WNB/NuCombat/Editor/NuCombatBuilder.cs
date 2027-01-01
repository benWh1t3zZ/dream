using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace WNB.NuCombat
{
    public static class NuCombatBuilder
    {
        const string Root="Assets/WNB/NuMotion/";
        [MenuItem("Tools/WNB/Nu/Build combat prefab")]
        public static void Build(){
            string timeline=Root+"Timeline.csv";
            if(!File.Exists(timeline))throw new FileNotFoundException("请先导入 04.14 的 NuMotion",timeline);
            var wanted=new HashSet<string>{"IDL_01","TRN_01","MOV_04","MOV_08","MOV_09","HIT_01","HIT_02","HIT_03",
                "RAG_07","RAG_08","RAG_12","RAG_13","RAG_14","DIE_ALL"};
            for(int i=1;i<=10;i++)wanted.Add("ATK_"+i.ToString("00"));
            var groups=File.ReadLines(timeline).Where(l=>l.Length>0).Select(l=>l.Split(','))
                .Where(r=>wanted.Contains(r[0])).GroupBy(r=>r[0]).ToArray();
            if(groups.Length!=wanted.Count)throw new InvalidDataException("04.14 动作不全");
            var sprites=new Dictionary<string,Sprite>();
            foreach(string path in Directory.GetFiles(Root+"Sheets","*.png"))
                foreach(var s in AssetDatabase.LoadAllAssetsAtPath(path.Replace('\\','/')).OfType<Sprite>())sprites[s.name]=s;
            var tracks=new List<NuEnemy.Track>();
            foreach(var group in groups){
                var rows=group.ToArray();
                if(rows.Any(r=>!sprites.ContainsKey(r[3])))throw new InvalidDataException("请先执行 Build animation assets");
                tracks.Add(new NuEnemy.Track{
                    id=group.Key,images=rows.Select(r=>sprites[r[3]]).ToArray(),
                    offsets=rows.Select(r=>new Vector2(float.Parse(r[4],CultureInfo.InvariantCulture),float.Parse(r[5],CultureInfo.InvariantCulture))).ToArray()
                });
            }
            var root=new GameObject("怒");
            try{
                var sr=root.AddComponent<SpriteRenderer>();
                sr.sprite=sprites["motion_0000"];sr.sortingOrder=5;
                var box=root.AddComponent<CapsuleCollider2D>();
                box.size=new Vector2(.45f,1.78f);box.isTrigger=true;
                var e=root.AddComponent<NuEnemy>();e.tracks=tracks.ToArray();
                var prefab=PrefabUtility.SaveAsPrefabAsset(root,"Assets/WNB/NuCombat/NuEnemy.prefab");
                if(!prefab)throw new IOException("NuEnemy.prefab 保存失败");
                Selection.activeObject=prefab;
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
