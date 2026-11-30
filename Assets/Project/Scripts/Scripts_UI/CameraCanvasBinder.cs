using UnityEngine;

// A poser sur un Canvas RACINE (pas un sous-Canvas) dont l'UI doit passer par la camera du jeu,
// donc par le post-process et la tele qui bave (TV_ChromaBleed). Ex. : CanvasBave du prefab UI (victoire, titre, pause, commentaires).
// Un prefab ne peut pas viser la camera de la scene : on met le Canvas en Screen Space - Camera et on branche Camera.main ici.
// Plane Distance juste apres le near clip : aucun objet 3D ne passe devant cette UI.
// Tout ce Canvas est dessine SOUS les Canvas en Overlay (cadre TV, fondus, HUD).
// Solo seulement : en multi, une camera = une moitie d'ecran (voir MULTIJOUEUR_LOCAL.md).
[RequireComponent(typeof(Canvas))]
public class CameraCanvasBinder : MonoBehaviour
{
    [Tooltip("Ecart entre le near clip de la camera et le plan de l'UI")]
    [SerializeField] private float distanceAfterNearClip = 0.01f;

    private Canvas canvas;

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        TryBind();
    }

    // Camera pas encore prete a l'Awake : on reessaie jusqu'a la trouver
    void Update()
    {
        if (canvas.worldCamera == null)
            TryBind();
    }

    private void TryBind()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        // Unity renvoie ScreenSpaceOverlay pour un Canvas en mode Camera tant qu'il n'a pas de camera : on force le mode
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = cam.nearClipPlane + distanceAfterNearClip;
    }
}
