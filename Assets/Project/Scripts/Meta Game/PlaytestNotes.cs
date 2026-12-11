#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEMO_BUILD
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using System;
using System.IO;
using System.Text;

// Notes de playtest : F2 met le jeu en pause et ouvre un champ de texte ; Entree enregistre, Echap annule.
// Chaque note est ajoutee a NOTES_PLAYTEST.md (racine du repo en editeur, persistentDataPath en build de dev ou demo)
// avec la scene jouee, la date et la position du joueur au moment de l'appui sur F2.
// S'installe tout seul au lancement (rien a poser dans les scenes) : editeur, builds de dev et build demo (DEMO_BUILD, pour les testeurs).
public class PlaytestNotes : MonoBehaviour
{
    private const string FILE_NAME = "NOTES_PLAYTEST.md";
    private const string FIELD_NAME = "PlaytestNoteField";
    private const float CONFIRM_DURATION = 1.5f;

    private bool open;
    private bool focusPending;
    private string text = "";
    private float timeScaleBeforeOpen = 1f;

    // Contexte capture a l'ouverture (pas a la validation)
    private string noteScene;
    private string noteDate;
    private string notePosition;

    private string confirmMessage;
    private float confirmUntil;

    // Capture d'ecran prise a l'appui sur F2 (avant l'affichage du champ), ecrite seulement si la note est enregistree
    private const string CAPTURES_FOLDER = "Captures";
    private const int CAPTURE_MAX_WIDTH = 1280;
    private const int CAPTURE_JPG_QUALITY = 75;
    private Texture2D pendingCapture;
    private string pendingCaptureName;
    private bool opening;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject go = new GameObject("[PlaytestNotes]");
        DontDestroyOnLoad(go);
        go.AddComponent<PlaytestNotes>();
    }

    void Update()
    {
        if (!open && !opening && Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
            StartCoroutine(CaptureThenOpen());
    }

    void OnDestroy()
    {
        // Ne jamais laisser le clavier coupe (arret du Play pendant la saisie)
        if (open) SetGameKeyboard(true);
        PlaytestNotesState.IsOpen = false;
        DiscardCapture();
    }

    // La capture se lit en fin d'image : celle-ci est encore sans le champ de note (ouvert juste apres)
    private System.Collections.IEnumerator CaptureThenOpen()
    {
        opening = true;
        PlaytestNotesState.IsOpen = true; // des l appui : la capture se prend en fin d image
        DateTime now = DateTime.Now;
        yield return new WaitForEndOfFrame();

        DiscardCapture();
        try
        {
            pendingCapture = ScreenCapture.CaptureScreenshotAsTexture();
            pendingCaptureName = "capture_" + now.ToString("yyyy-MM-dd_HH-mm-ss") + ".jpg";
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PlaytestNotes] Capture impossible : " + e.Message);
        }

        opening = false;
        Open(now);
    }

    private void DiscardCapture()
    {
        if (pendingCapture != null) Destroy(pendingCapture);
        pendingCapture = null;
        pendingCaptureName = null;
    }

    private void Open(DateTime now)
    {
        noteScene = SceneManager.GetActiveScene().name;
        noteDate = now.ToString("yyyy-MM-dd HH:mm");
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        notePosition = player != null ? FormatPosition(player.transform.position) : "joueur introuvable";

        open = true;
        focusPending = true;
        text = "";
        timeScaleBeforeOpen = Time.timeScale;
        Time.timeScale = 0f;
        // Le clavier est coupe pour le jeu pendant la saisie (sinon les lettres declenchent les actions, Echap la pause).
        // Le champ de texte (IMGUI) recoit toujours les touches : il ne passe pas par l'Input System.
        SetGameKeyboard(false);
    }

    private void Close()
    {
        open = false;
        PlaytestNotesState.IsOpen = false;
        PlaytestNotesState.ClosedFrame = Time.frameCount;
        Time.timeScale = timeScaleBeforeOpen;
        SetGameKeyboard(true);
        DiscardCapture(); // deja ecrite si la note a ete enregistree
    }

    private void SetGameKeyboard(bool enabled)
    {
        if (Keyboard.current == null) return;
        if (enabled) InputSystem.EnableDevice(Keyboard.current);
        else InputSystem.DisableDevice(Keyboard.current);
    }

    private static string FormatPosition(Vector3 p)
    {
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "pos ({0:F1}, {1:F1}, {2:F1})", p.x, p.y, p.z);
    }

    private void Save()
    {
        string note = text.Trim();
        if (note.Length == 0) return;

        string path = GetFilePath();
        string captureLink = SaveCapture();

        StringBuilder sb = new StringBuilder();
        if (!File.Exists(path))
            sb.Append("# Notes de playtest\n\n> Prises en jeu avec F2. Captures d'ecran dans le dossier Captures.\n\n");
        sb.Append("- [ ] **").Append(noteScene).Append("** — ").Append(noteDate).Append(" — ").Append(notePosition).Append('\n');
        sb.Append("  ").Append(note).Append('\n');
        if (captureLink != null)
            sb.Append("  ![](").Append(captureLink).Append(")\n");

        try
        {
            File.AppendAllText(path, sb.ToString(), new UTF8Encoding(false));
            confirmMessage = "Note enregistree";
            Debug.Log("[PlaytestNotes] Note enregistree dans " + path);
        }
        catch (Exception e)
        {
            confirmMessage = "ERREUR : note non enregistree (voir console)";
            Debug.LogError("[PlaytestNotes] Ecriture impossible dans " + path + " : " + e.Message);
        }
        confirmUntil = Time.realtimeSinceStartup + CONFIRM_DURATION;
    }

    // JPG reduit (CAPTURE_MAX_WIDTH de large au plus) dans Captures/ a cote du fichier de notes.
    // Renvoie le lien relatif a ecrire dans la note, ou null si pas de capture.
    private string SaveCapture()
    {
        if (pendingCapture == null) return null;
        try
        {
            Texture2D source = pendingCapture;
            Texture2D resized = null;
            if (source.width > CAPTURE_MAX_WIDTH)
            {
                int w = CAPTURE_MAX_WIDTH;
                int h = Mathf.RoundToInt(source.height * (w / (float)source.width));
                RenderTexture rt = RenderTexture.GetTemporary(w, h, 0);
                Graphics.Blit(source, rt);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                resized = new Texture2D(w, h, TextureFormat.RGB24, false);
                resized.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                resized.Apply();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                source = resized;
            }

            byte[] jpg = source.EncodeToJPG(CAPTURE_JPG_QUALITY);
            if (resized != null) Destroy(resized);

            string folder = Path.Combine(GetFolder(), CAPTURES_FOLDER);
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, pendingCaptureName), jpg);
            return CAPTURES_FOLDER + "/" + pendingCaptureName;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PlaytestNotes] Capture non enregistree : " + e.Message);
            return null;
        }
    }

    // Ouvre le dossier des notes dans l'Explorateur (bouton sous le champ, pour les testeurs)
    private static void OpenFolder()
    {
        string folder = GetFolder();
        Directory.CreateDirectory(folder);
        Application.OpenURL("file:///" + folder.Replace('\\', '/'));
    }

    private static string GetFolder()
    {
        return Path.GetDirectoryName(GetFilePath());
    }

    // Editeur : racine du repo (parent du dossier Assets). Build de dev ou demo : dossier de sauvegarde du jeu.
    private static string GetFilePath()
    {
#if UNITY_EDITOR
        return Path.Combine(Directory.GetParent(Application.dataPath).FullName, FILE_NAME);
#else
        return Path.Combine(Application.persistentDataPath, FILE_NAME);
#endif
    }

    void OnGUI()
    {
        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;

        if (!open)
        {
            if (Time.realtimeSinceStartup < confirmUntil)
                GUI.Box(new Rect(width * 0.5f - 130, 40, 260, 26), confirmMessage);
            return;
        }

        // Entree / Echap lus avant le champ (sinon le champ les consomme)
        Event e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                e.Use();
                Save();
                Close();
                return;
            }
            if (e.keyCode == KeyCode.Escape)
            {
                e.Use();
                Close();
                return;
            }
        }

        GUILayout.BeginArea(new Rect(width * 0.5f - 300, 40, 600, 120), GUI.skin.box);
        GUILayout.Label("NOTE  —  " + noteScene + "  —  " + notePosition + "    (Entree : enregistrer, Echap : annuler)");
        GUI.SetNextControlName(FIELD_NAME);
        text = GUILayout.TextField(text, GUILayout.Height(28));
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Ouvrir le dossier des notes", GUILayout.Width(220)))
        {
            OpenFolder();
            focusPending = true; // le clic a retire le focus du champ
        }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();

        if (focusPending)
        {
            GUI.FocusControl(FIELD_NAME);
            focusPending = false;
        }
    }
}
#endif
