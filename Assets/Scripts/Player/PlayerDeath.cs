using UnityEngine;

public class PlayerDeath : MonoBehaviour
{
    private PlayerHealth playerHealth;
    private PlayerController playerController;

    private void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        playerController = GetComponent<PlayerController>();
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.Death += HandleDeath;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.Death -= HandleDeath;
        }
    }

    private void HandleDeath()
    {
        Debug.Log("PLAYER DIED");

        if (playerController != null)
        {
            playerController.enabled = false;
        }

        // Free the mouse so the game-over screen / restart is clickable
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        var cam = GetComponentInChildren<CameraController>();
        if (cam != null) cam.enabled = false;
    }
}