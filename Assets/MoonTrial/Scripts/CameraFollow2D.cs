using UnityEngine;

namespace MoonTrial
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow2D : MonoBehaviour
    {
        public Transform target;
        public Vector2 offset = new Vector2(0f, 2f);
        public Vector2 min = new Vector2(-18f, -2f);
        public Vector2 max = new Vector2(18f, 14f);
        [Min(0.01f)] public float sharpness = 8f;
        Camera cam;
        bool started;

        void Awake() => cam = GetComponent<Camera>();

        // 把整个视口限制在边界内。超宽屏放不下时取中点。
        float Limit(float value, float low, float high, float half)
        {
            return high - low <= 2f * half ? (low + high) * 0.5f
                : Mathf.Clamp(value, low + half, high - half);
        }

        void LateUpdate()
        {
            if (!target || !cam || !cam.orthographic) return;
            float h = cam.orthographicSize;
            float w = h * cam.aspect;
            Vector2 goal = (Vector2)target.position + offset;
            float t = started ? 1f - Mathf.Exp(-sharpness * Time.deltaTime) : 1f;
            Vector3 p = transform.position;
            p.x = Limit(Mathf.Lerp(p.x, goal.x, t), min.x, max.x, w);
            p.y = Limit(Mathf.Lerp(p.y, goal.y, t), min.y, max.y, h);
            transform.position = p;
            started = true;
        }
    }
}
