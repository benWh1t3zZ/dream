using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

internal static class GameControls
{
    private static readonly Dictionary<string, KeyCode> Defaults = new(StringComparer.OrdinalIgnoreCase)
    {
        [nameof(Attack)] = KeyCode.J,
        [nameof(Jump)] = KeyCode.K,
        [nameof(Dash)] = KeyCode.L,
        [nameof(Left)] = KeyCode.A,
        [nameof(Right)] = KeyCode.D,
        [nameof(Up)] = KeyCode.W,
        [nameof(Down)] = KeyCode.S,
        [nameof(Interact)] = KeyCode.W,
        [nameof(AltLeft)] = KeyCode.LeftArrow,
        [nameof(AltRight)] = KeyCode.RightArrow
    };

    private static Dictionary<string, KeyCode> keys = Defaults;
    public static KeyCode Attack => keys[nameof(Attack)];
    public static KeyCode Jump => keys[nameof(Jump)];
    public static KeyCode Dash => keys[nameof(Dash)];
    public static KeyCode Left => keys[nameof(Left)];
    public static KeyCode Right => keys[nameof(Right)];
    public static KeyCode Up => keys[nameof(Up)];
    public static KeyCode Down => keys[nameof(Down)];
    public static KeyCode Interact => keys[nameof(Interact)];
    public static KeyCode AltLeft => keys[nameof(AltLeft)];
    public static KeyCode AltRight => keys[nameof(AltRight)];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        Application.focusChanged -= OnFocus;
        Application.focusChanged += OnFocus;
        OnFocus(true);
    }

    private static void OnFocus(bool focused)
    {
        if (focused) Load(Path.Combine(Application.streamingAssetsPath, "controls.ini"));
    }

    private static void Load(string path)
    {
        keys = Defaults;
        if (!File.Exists(path)) return;
        var next = new Dictionary<string, KeyCode>(Defaults, Defaults.Comparer);
        try
        {
            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                int split = line.IndexOf('=');
                string action = split < 0 ? "" : line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();
                bool optional = Defaults.Comparer.Equals(action, nameof(AltLeft)) ||
                                Defaults.Comparer.Equals(action, nameof(AltRight));
                if (!next.ContainsKey(action) || value.Length == 0 || !char.IsLetter(value[0]) ||
                    value.Contains(",") || !Enum.TryParse(value, true, out KeyCode code) ||
                    !Enum.IsDefined(typeof(KeyCode), code) || (code == KeyCode.None && !optional))
                {
                    Debug.LogWarning($"controls.ini 无法识别此行，已忽略「{line}」");
                    continue;
                }
                next[action] = code;
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"无法读取 {path}，使用默认按键。{e.Message}");
            return;
        }

        // 读完后再检查冲突，允许玩家直接交换两个动作的按键。
        var used = new Dictionary<KeyCode, string>();
        foreach (var pair in next)
        {
            if (pair.Value == KeyCode.None) continue;
            if (pair.Key == nameof(Interact) && pair.Value == next[nameof(Up)]) continue;
            if (pair.Key == nameof(AltLeft) && pair.Value == next[nameof(Left)]) continue;
            if (pair.Key == nameof(AltRight) && pair.Value == next[nameof(Right)]) continue;
            if (used.TryGetValue(pair.Value, out string other))
            {
                Debug.LogWarning($"controls.ini 的 {other} 和 {pair.Key} 都用了 {pair.Value}，本次使用默认按键。");
                return;
            }
            used.Add(pair.Value, pair.Key);
        }
        keys = next;
    }
}
