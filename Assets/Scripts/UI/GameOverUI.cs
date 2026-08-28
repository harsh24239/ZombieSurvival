using UnityEngine;

public class GameOverUI : MonoBehaviour
{
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private PlayerHealth playerHealth;

    private void Start()
    {
        // Hide Game Over at the beginning
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        // Make sure gameplay is running
        Time.timeScale = 1f;

        // Lock cursor for FPS gameplay
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (playerHealth == null)
        {
            playerHealth = FindAnyObjectByType<PlayerHealth>();
        }

        if (playerHealth == null)
        {
            Debug.LogWarning("GameOverUI: PlayerHealth is not found in scene.");
            return;
        }

        // Listen for player death
        playerHealth.Death += ShowGameOver;
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.Death -= ShowGameOver;
        }
    }

    private void ShowGameOver()
    {
        Debug.Log("Game Over UI displayed.");

        // Show Game Over screen
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }

        // Pause the game
        Time.timeScale = 0f;

        // Unlock mouse so player can click Restart
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}