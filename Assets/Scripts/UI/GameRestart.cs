using UnityEngine;
using UnityEngine.SceneManagement;

public class GameRestart : MonoBehaviour
{
    public void RestartGame()
    {
        Debug.Log("RESTART BUTTON CLICKED");

        // Make sure the game is running
        Time.timeScale = 1f;

        // Reload the current scene
        SceneManager.LoadScene(
            SceneManager.GetActiveScene().buildIndex
        );
    }
}