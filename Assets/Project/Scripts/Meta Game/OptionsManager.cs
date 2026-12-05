using UnityEngine;
using System.Collections.Generic;

public class OptionsManager : MonoBehaviour
{
    public static OptionsManager Instance { get; private set; }

    // Banco = Easy, Superbanco = Normal. Ordre sauvegarde en int : ajouter a la fin, ne pas reordonner.
    public enum Difficulty { Banco, Superbanco, Hard }

    private const string KEY_GAUGE = "GaugeVisible";
    private const string KEY_DIFFICULTY = "Difficulty";
    private const string KEY_VOLUME = "MasterVolume";
    private const string KEY_RES_W = "ResolutionWidth";
    private const string KEY_RES_H = "ResolutionHeight";

    // Resolution par defaut au premier lancement : Full HD au format de l'ecran (1920x1080 en 16:9,
    // 1920x1200 en 16:10) ; un ecran plus petit garde la sienne. Le joueur change dans les Options.
    public const int DefaultMaxWidth = 1920;

    // Resolutions proposees : celles de l'ecran au meme format que lui, de la plus petite a la plus grande
    public List<Vector2Int> resolutions { get; private set; } = new List<Vector2Int>();
    public int resolutionIndex { get; private set; } = -1;
    public Vector2Int resolution => resolutionIndex >= 0 ? resolutions[resolutionIndex] : new Vector2Int(Screen.width, Screen.height);

    // Volume general en crans de 10 % (0 a 10), applique a AudioListener.volume (tous les sons)
    public const int VolumeSteps = 10;
    public int volumeStep { get; private set; } = VolumeSteps;

    public bool gaugeVisible { get; private set; } = true;
    // Difficulte lue par le jeu : celle du match multi si elle est reglee, sinon celle de la partie solo
    public Difficulty difficulty => matchDifficulty ?? savedDifficulty;
    private Difficulty savedDifficulty = Difficulty.Superbanco;

    // Difficulte d'un match multi (MultiStartUI) : en memoire seulement, jamais ecrite dans PlayerPrefs,
    // pour ne pas toucher a la partie solo. Effacee au retour au MainMenu (MainMenuUI).
    private Difficulty? matchDifficulty = null;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Load();
    }

    public void SetGaugeVisible(bool value)
    {
        gaugeVisible = value;
        PlayerPrefs.SetInt(KEY_GAUGE, value ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Difficulte de la partie en cours : ecrite seulement a Nouvelle partie (SoloPanelUI), puis
    // relue telle quelle par Continuer et l'ecran de choix de niveaux. Plus modifiable dans les Options.
    public void SetDifficulty(Difficulty value)
    {
        matchDifficulty = null;
        savedDifficulty = value;
        PlayerPrefs.SetInt(KEY_DIFFICULTY, (int)value);
        PlayerPrefs.Save();
    }

    public void SetMatchDifficulty(Difficulty value)
    {
        matchDifficulty = value;
    }

    public void ClearMatchDifficulty()
    {
        matchDifficulty = null;
    }

    public void SetVolumeStep(int step)
    {
        volumeStep = Mathf.Clamp(step, 0, VolumeSteps);
        AudioListener.volume = volumeStep / (float)VolumeSteps;
        PlayerPrefs.SetInt(KEY_VOLUME, volumeStep);
        PlayerPrefs.Save();
    }

    public void SetResolutionIndex(int index)
    {
        if (resolutions.Count == 0) return;
        resolutionIndex = Mathf.Clamp(index, 0, resolutions.Count - 1);
        ApplyResolution();
        PlayerPrefs.SetInt(KEY_RES_W, resolution.x);
        PlayerPrefs.SetInt(KEY_RES_H, resolution.y);
        PlayerPrefs.Save();
    }

    public float GetSentinelDamage(float baseDamage, float maxHealth)
    {
        // Sentinelle one-shot en Hard seulement ; Easy et Normal : deux touches
        return difficulty == Difficulty.Hard ? maxHealth : maxHealth * 0.5f;
    }

    // Vie max des ennemis (EnemyHealth), cumulee avec le modificateur de niveau (ModifierApplier).
    // x2 en Normal et en Hard, x1 en Easy.
    public float GetEnemyHealthMultiplier()
    {
        return difficulty == Difficulty.Banco ? 1f : 2f;
    }

    void Load()
    {
        // Ligne du chrono retiree des Options (2026-12-05, options communes solo / multi) : toujours visible,
        // sinon un "Off" enregistre resterait pour toujours. A remettre avec la ligne :
        // gaugeVisible = PlayerPrefs.GetInt(KEY_GAUGE, 1) == 1;
        gaugeVisible = true;
        savedDifficulty = (Difficulty)PlayerPrefs.GetInt(KEY_DIFFICULTY, (int)Difficulty.Superbanco);
        volumeStep = Mathf.Clamp(PlayerPrefs.GetInt(KEY_VOLUME, VolumeSteps), 0, VolumeSteps);
        AudioListener.volume = volumeStep / (float)VolumeSteps;
        LoadResolution();
    }

    void LoadResolution()
    {
        // Taille native de l'ecran (Screen.currentResolution suit la resolution choisie, pas l'ecran)
        int nativeW = Display.main.systemWidth;
        int nativeH = Display.main.systemHeight;
        float aspect = nativeW / (float)nativeH;

        resolutions.Clear();
        foreach (Resolution r in Screen.resolutions)
        {
            if (Mathf.Abs(r.width / (float)r.height - aspect) > 0.01f) continue;
            var size = new Vector2Int(r.width, r.height);
            if (!resolutions.Contains(size)) resolutions.Add(size);
        }
        var native = new Vector2Int(nativeW, nativeH);
        if (!resolutions.Contains(native)) resolutions.Add(native);
        resolutions.Sort((a, b) => a.x.CompareTo(b.x));

        // Choix enregistre, s'il existe encore sur cet ecran ; sinon le defaut
        var saved = new Vector2Int(PlayerPrefs.GetInt(KEY_RES_W, 0), PlayerPrefs.GetInt(KEY_RES_H, 0));
        resolutionIndex = resolutions.IndexOf(saved);
        if (resolutionIndex < 0)
        {
            resolutionIndex = 0;
            for (int i = 0; i < resolutions.Count; i++)
                if (resolutions[i].x <= DefaultMaxWidth) resolutionIndex = i;
        }
        ApplyResolution(true);
    }

    // Garde le mode d'affichage en cours (plein ecran ou fenetre). Sans effet dans l'editeur (Game view).
    void ApplyResolution(bool atStartup = false)
    {
        if (Application.isEditor) return;
        // Deja dans cette resolution (Unity relance dans celle de la derniere partie) : rien a faire.
        // Sinon Windows recree la fenetre et l'ecran clignote juste apres le splash.
        if (Screen.width == resolution.x && Screen.height == resolution.y) return;
        // Au lancement en fenetre (Echap au menu, fenetre agrandie) : la taille de la fenetre est celle du joueur, on n'y touche pas.
        // Le choix des Options s'applique quand meme quand on le change.
        if (atStartup && (Screen.fullScreenMode == FullScreenMode.Windowed || Screen.fullScreenMode == FullScreenMode.MaximizedWindow)) return;
        Screen.SetResolution(resolution.x, resolution.y, Screen.fullScreenMode);
    }
}