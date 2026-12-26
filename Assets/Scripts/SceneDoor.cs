using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class SceneDoor : MonoBehaviour
{
    [SerializeField] private Collider2D player;
    [SerializeField] private string destinationScene;
    private BoxCollider2D doorway;

    private void Awake()
    {
        doorway = GetComponent<BoxCollider2D>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(GameControls.Interact))
            TryEnter();
    }

    private void TryEnter()
    {
        if (player == null) return;

        // Compare the two axis-aligned rectangles without physics contact padding.
        Bounds door = doorway.bounds;
        Bounds hero = player.bounds;
        if (hero.max.x > door.min.x && hero.min.x < door.max.x &&
            hero.max.y > door.min.y && hero.min.y < door.max.y)
            SceneManager.LoadScene(destinationScene);
    }
}

