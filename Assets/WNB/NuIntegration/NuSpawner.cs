using MoonTrial;
using UnityEngine;
using WNB.NuCombat;

namespace WNB.NuIntegration
{
    public sealed class NuSpawner : MonoBehaviour
    {
        [SerializeField] GameObject prefab;
#if UNITY_EDITOR
        PlayerController2D owner;
        void OnEnable(){owner=GetComponent<PlayerController2D>();CombatOverlay.Reset(true);}
        void OnDisable(){CombatOverlay.Reset(false);}
        DummyTarget2D previewDummy;
        void Update(){
            if(Input.GetKeyDown(KeyCode.F2))CombatOverlay.Toggle();
            if(!Input.GetKeyDown(KeyCode.F6) || !owner)return;
            if(previewDummy){Destroy(previewDummy.gameObject);return;}
            var source=FindObjectOfType<DummyTarget2D>();
            if(!source || !owner.IsGrounded)return;
            var position=owner.transform.position+new Vector3(owner.Facing*1.65f,.75f,0);
            previewDummy=Instantiate(source,position,Quaternion.identity);
            previewDummy.name="试击靶";
        }
        void OnGUI(){CombatOverlay.Draw(owner);}
#endif
        // Idle silhouettes are 239/120 and 255/128 world units respectively.
        const float Scale = 1.5f * (239f / 120f) / (255f / 128f);
        static readonly float[] Distances = { 5f, -5f, 3f, -3f };

        public void Spawn(PlayerController2D player)
        {
            if (player.IsDead || !player.hurtbox) return;
            if (!prefab || !prefab.TryGetComponent<CapsuleCollider2D>(out var capsule) ||
                !prefab.GetComponent<NuEnemy>() || !player.TryGetComponent<PlayerAttack2D>(out var attack))
            {
                Debug.LogError("请检查怒的预制体和玩家攻击组件。", this);
                return;
            }

            int ground = player.groundLayer.value;
            int layers = attack.hitLayers.value & ~ground;
            var camera = Camera.main;
            if (camera) layers &= camera.cullingMask;
            if (layers == 0 || ground == 0)
            {
                Debug.LogError("请检查地面层和相机可见的攻击目标层。", this);
                return;
            }
            int layer = 0;
            while ((layers & (1 << layer)) == 0) layer++;
            var bounds = player.hurtbox.bounds;
            var size = new Vector2(capsule.size.x, 1.96f) * Scale;
            Vector2 origin = bounds.center;
            foreach (float distance in Distances)
            {
                Vector2 center = origin + Vector2.right * distance;
                center.y = bounds.min.y + size.y * .5f + .025f;
                if (Physics2D.Linecast(origin, center, ground) ||
                    Physics2D.OverlapCapsule(center, size, capsule.direction, 0, ground)) continue;
                bool occupied = false;
                foreach (var other in Physics2D.OverlapCapsuleAll(center, size, capsule.direction, 0))
                    if (other.GetComponentInParent<NuEnemy>()) { occupied = true; break; }
                if (occupied) continue;

                Vector3 position = center - capsule.offset * Scale;
                position.z = player.transform.position.z;
                var instance = Instantiate(prefab, position, Quaternion.identity);
                instance.transform.localScale = new Vector3(Scale, Scale, 1);
                instance.GetComponent<CapsuleCollider2D>().size = size / Scale;
                foreach (var child in instance.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = layer;
                var enemy = instance.GetComponent<NuEnemy>();
                enemy.player = player;
                enemy.walls = ground;
#if UNITY_EDITOR
                enemy.logHits = true;
                Debug.Log($"已生成怒，位置 {position}", instance);
#endif
                return;
            }
            Debug.LogWarning("玩家两侧没有空位，请移到开阔处再按 1。", this);
        }
    }
}
