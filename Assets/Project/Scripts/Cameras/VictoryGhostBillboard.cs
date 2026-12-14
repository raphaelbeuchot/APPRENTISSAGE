using UnityEngine;

public class VictoryGhostBillboard : MonoBehaviour
{
    private Camera mainCamera;

    void Start()
    {
        mainCamera = Camera.main;
    }

    void LateUpdate()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            return;
        }
        // Direction complete (hauteur comprise) : le fantome s'incline vers la camera, vu de face comme par une
        // camera a sa hauteur, sans la plongee de la camera de jeu (2026-12-14). Avant : y = 0, rotation verticale seule.
        Vector3 dirToCamera = transform.position - mainCamera.transform.position;
        if (dirToCamera.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.LookRotation(dirToCamera.normalized, Vector3.up) * Quaternion.Euler(180f, 0f, 0f) * Quaternion.Euler(90f, 0f, 0f);
    }
}