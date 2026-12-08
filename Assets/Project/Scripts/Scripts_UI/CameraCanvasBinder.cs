using UnityEngine;
using UnityEngine.UI;

// A poser sur un Canvas RACINE (pas un sous-Canvas) dont l'UI doit passer par la camera du jeu,
// donc par le post-process et la tele qui bave (TV_ChromaBleed). Ex. : CanvasBave du prefab UI (victoire, titre, pause, commentaires).
// Un prefab ne peut pas viser la camera de la scene : on met le Canvas en Screen Space - Camera et on branche la camera ici.
// Plane Distance juste apres le near clip : aucun objet 3D ne passe devant cette UI.
// Tout ce Canvas est dessine SOUS les Canvas en Overlay (cadre TV, fondus, HUD).
//
// Solo : Camera = Main (Camera.main).
// Multi : Camera = MoitieGauche / MoitieDroite, la camera de jeu dont le viewport occupe cette moitie (meme
// critere que TVBleedPulse). Le Canvas ne couvre alors que cette moitie d'ecran : les enfants listes dans
// Recentrer, poses dans le prefab par rapport au plein ecran (edition dans la TV en mode Prefab), sont decales
// en jeu pour rester au meme endroit a l'ecran. Recalcule a chaque frame (changement de resolution).
[RequireComponent(typeof(Canvas))]
public class CameraCanvasBinder : MonoBehaviour
{
    public enum CameraCible { Main, MoitieGauche, MoitieDroite }

    [Tooltip("Main : camera principale (solo). Moitie gauche / droite : camera du joueur de ce cote (split-screen multi).")]
    [SerializeField] private CameraCible cameraCible = CameraCible.Main;
    [Tooltip("Ecart entre le near clip de la camera et le plan de l'UI")]
    [SerializeField] private float distanceAfterNearClip = 0.01f;
    [Tooltip("Multi : enfants poses par rapport au plein ecran, a decaler pour rester au meme endroit a l'ecran une fois le Canvas reduit a la moitie.")]
    [SerializeField] private RectTransform[] recentrer;

    private Canvas canvas;
    private CanvasScaler scaler;
    private Vector2 referenceResolutionPrefab;
    private Vector2[] positionsPrefab;

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        scaler = GetComponent<CanvasScaler>();
        if (scaler != null) referenceResolutionPrefab = scaler.referenceResolution;

        if (recentrer != null)
        {
            positionsPrefab = new Vector2[recentrer.Length];
            for (int i = 0; i < recentrer.Length; i++)
                if (recentrer[i] != null) positionsPrefab[i] = recentrer[i].anchoredPosition;
        }

        TryBind();
    }

    // Camera pas encore prete a l'Awake : on reessaie jusqu'a la trouver
    void Update()
    {
        if (canvas.worldCamera == null)
            TryBind();
    }

    void LateUpdate()
    {
        if (recentrer == null || positionsPrefab == null) return;

        Camera cam = canvas.worldCamera;
        Vector2 offset = Vector2.zero;
        if (cam != null && cameraCible != CameraCible.Main && canvas.scaleFactor > 0f)
        {
            // Taille du plein ecran en unites de ce Canvas ; le centre du Canvas est celui du viewport de la camera
            Vector2 fullScreen = new Vector2(Screen.width, Screen.height) / canvas.scaleFactor;
            Vector2 viewportCenter = cam.rect.center;
            offset = new Vector2((0.5f - viewportCenter.x) * fullScreen.x, (0.5f - viewportCenter.y) * fullScreen.y);
        }

        for (int i = 0; i < recentrer.Length; i++)
            if (recentrer[i] != null) recentrer[i].anchoredPosition = positionsPrefab[i] + offset;
    }

    private void TryBind()
    {
        Camera cam = FindTargetCamera();
        if (cam == null) return;
        // Unity renvoie ScreenSpaceOverlay pour un Canvas en mode Camera tant qu'il n'a pas de camera : on force le mode
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = cam.nearClipPlane + distanceAfterNearClip;

        // Canvas reduit au viewport de la camera : la resolution de reference l est d autant, sinon le scaler
        // (Expand, comme le Canvas principal) prend la demi-largeur pour une largeur pleine et divise l echelle par deux
        if (scaler != null && cameraCible != CameraCible.Main)
            scaler.referenceResolution = Vector2.Scale(referenceResolutionPrefab, cam.rect.size);
    }

    private Camera FindTargetCamera()
    {
        if (cameraCible == CameraCible.Main) return Camera.main;

        bool gauche = cameraCible == CameraCible.MoitieGauche;
        foreach (Camera cam in Camera.allCameras)
        {
            if (cam.cameraType != CameraType.Game) continue;
            if (cam.rect.width >= 0.99f) continue;
            // Camera qui dessine dans une texture (reflet, capture...) : pas une moitie d ecran
            if (cam.targetTexture != null) continue;
            if ((cam.rect.center.x < 0.5f) == gauche) return cam;
        }
        return null;
    }
}
