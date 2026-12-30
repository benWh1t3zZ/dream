using System;
using UnityEditor;
using UnityEngine;

namespace MoonTrial
{
    // Keep jumpSpeed as the only serialized value so existing scenes and prefabs keep their tuning.
    [CustomEditor(typeof(PlayerController2D)), CanEditMultipleObjects]
    internal sealed class PlayerController2DEditor : Editor
    {
        static readonly GUIContent HeightLabel = new GUIContent(
            "Jump Height",
            "从起跳点到最高点的垂直距离，不计碰撞或闪避。地面跳与二段跳共用。修改后自动换算 Jump Speed。");

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var field = serializedObject.GetIterator();
            bool enterChildren = true;
            while (field.NextVisible(enterChildren))
            {
                enterChildren = false;
                using (new EditorGUI.DisabledScope(field.propertyPath == "m_Script"))
                    EditorGUILayout.PropertyField(field, true);

                if (field.propertyPath == nameof(PlayerController2D.jumpSpeed) && !serializedObject.isEditingMultipleObjects)
                    DrawJumpHeight(field);
            }
            serializedObject.ApplyModifiedProperties();
        }

        void DrawJumpHeight(SerializedProperty speed)
        {
            var player = (PlayerController2D)target;
            var body = player.body ? player.body : player.GetComponent<Rigidbody2D>();
            if (!body) return;
            float gravity = -Physics2D.gravity.y * body.gravityScale;
            if (gravity <= 0f || body.drag != 0f)
            {
                EditorGUILayout.HelpBox("跳跃高度换算需要向下的重力，且刚体线性阻尼为 0。", MessageType.Info);
                return;
            }

            float dt = Time.fixedDeltaTime;
            float height = JumpArc.Height(speed.floatValue, gravity, dt);
            EditorGUI.BeginChangeCheck();
            float requested = EditorGUILayout.FloatField(HeightLabel, height);
            if (EditorGUI.EndChangeCheck() && !float.IsNaN(requested) && !float.IsInfinity(requested))
                speed.floatValue = JumpArc.Speed(Mathf.Max(0.01f, requested), gravity, dt);
        }
    }

    internal static class JumpArc
    {
        // Rigidbody2D applies gravity before moving. Sum the positive vertical steps only.
        public static float Height(double speed, double gravity, double dt)
        {
            double steps = Math.Max(0, Math.Floor(speed / (gravity * dt)));
            return (float)(steps * dt * (speed - gravity * dt * (steps + 1) / 2));
        }

        public static float Speed(double height, double gravity, double dt)
        {
            // Find the first step count whose triangular displacement reaches the target.
            double steps = Math.Max(1, Math.Ceiling((Math.Sqrt(1 + 8 * height / (gravity * dt * dt)) - 1) / 2));
            return (float)(height / (steps * dt) + gravity * dt * (steps + 1) / 2);
        }
    }
}

