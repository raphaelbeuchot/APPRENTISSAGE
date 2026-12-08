using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Coin Race : chrono de manche. A la fin, le joueur avec le plus de pieces gagne la manche (egalite si meme score).
// Ecran de fin de manche (VICTORY/YOU LOSE/EX AEQUO) sur le meme principe que MultiRaceManager.
// Match en targetScore manches gagnantes (MultiMatchScore, comme la course). Manche nulle = un point pour chacun
// (comme Street Fighter II) ; si les deux atteignent targetScore ensemble : match nul (Draw Game).
// Fin de match en deux temps : ecran de manche (avec le pop des pieces), A, ecran de fin de match, A, nouveau match.
public class MultiCoinRaceManager : MonoBehaviour
{
    [SerializeField] private float roundDuration = 180f;
    [Tooltip("Manches a gagner pour remporter le match. Remplace par le choix du menu multi (MultiMatchScore.TargetScoreOverride).")]
    [SerializeField] private int targetScore = 5;
    [Tooltip("Optionnel : affiche le temps restant (format MM:SS) sur chaque moitie d'ecran, meme valeur partout. Pose et stylise a la main comme le reste du HUD multi.")]
    [SerializeField] private List<TextMeshProUGUI> timerTexts;
    [Tooltip("Vide = auto-trouve dans la scene.")]
    [SerializeField] private CoinSpawner coinSpawner;
    [SerializeField] private TMP_FontAsset endScreenFont;
    [Tooltip("Delai (temps reel) avant que A (ou Entree au clavier) relance le niveau depuis l'ecran de fin.")]
    [SerializeField] private float restartPromptDelay = 2f;
    [Tooltip("Jingle joue a la fin de la manche (en 2D). Vide = pas de son.")]
    [SerializeField] private AudioClip endRoundSound;
    [Tooltip("Son joue (en 2D) quand l'ecran de fin de match apparait. Vide = pas de son.")]
    [SerializeField] private AudioClip matchEndSound;
    [Tooltip("Dans les X dernieres secondes, le chrono passe a la couleur ci-dessous.")]
    [SerializeField] private float lastSecondsThreshold = 10f;
    [SerializeField] private Color lastSecondsColor = Color.red;
    [Tooltip("Duree d'entree du texte des ecrans de fin : VICTORY descend, YOU LOSE monte, EX AEQUO tourne. 0 = apparition seche.")]
    [SerializeField] private float introDuration = 1f;

    [Header("Score de fin (pieces du joueur, sous le titre)")]
    [SerializeField] private float scoreFontSize = 140f;
    [Tooltip("Distance (px de reference 1080p) entre le centre de l'ecran et le centre du score, vers le bas.")]
    [SerializeField] private float scoreOffsetY = 160f;
    [SerializeField] private Color scoreColor = Color.white;
    [Tooltip("Duree du pop d'arrivee du chiffre (0 -> grossit au-dela -> taille normale). 0 = apparition seche.")]
    [SerializeField] private float scorePopDuration = 0.3f;
    [Tooltip("Taille max atteinte pendant le pop (1 = pas de depassement).")]
    [SerializeField] private float scorePopOvershoot = 1.3f;
    [Tooltip("Delai entre le pop du gagnant et celui du perdant. Egalite : les deux en meme temps.")]
    [SerializeField] private float loserScoreDelay = 0.5f;

    private PlayerCoinWallet leftWallet;
    private PlayerCoinWallet rightWallet;
    private AudioSource audioSource;
    private readonly List<Color> timerBaseColors = new List<Color>();
    // Ecrans de fin de manche, detruits quand l.ecran de fin de match les remplace
    private readonly List<GameObject> roundCanvases = new List<GameObject>();
    private bool matchOver;
    private bool matchDraw;
    private PlayerScreenSide.Side matchWinnerSide;

    public float TimeRemaining { get; private set; }

    // Fraction du chrono ecoulee (0 au debut, 1 a la fin) - sert de base a la pression sentinelle liee au temps.
    public float ElapsedFraction => roundDuration > 0f ? Mathf.Clamp01((roundDuration - TimeRemaining) / roundDuration) : 1f;

    // Pose par l'ecran de lancement multi (MultiStartUI) avant SceneManager.LoadScene, en secondes.
    // Null = pas passe par le menu (test direct d'une scene en editeur) : roundDuration d'Inspector inchange.
    public static float? RoundDurationOverride;

    private void Start()
    {
        if (RoundDurationOverride.HasValue)
            roundDuration = RoundDurationOverride.Value;


        if (MultiMatchScore.TargetScoreOverride.HasValue)
            targetScore = MultiMatchScore.TargetScoreOverride.Value;

        TimeRemaining = roundDuration;

        // Son en 2D : signal "meta" comme l'ecran de fin, entendu pareil des deux cotes
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;

        // Couleur posee a la main sur chaque chrono, rendue tant qu'on n'est pas dans les dernieres secondes
        if (timerTexts != null)
            foreach (TextMeshProUGUI t in timerTexts)
                timerBaseColors.Add(t != null ? t.color : Color.white);

        foreach (PlayerCoinWallet wallet in FindObjectsByType<PlayerCoinWallet>(FindObjectsSortMode.None))
        {
            PlayerScreenSide side = wallet.GetComponent<PlayerScreenSide>();
            bool isRight = side != null && side.side == PlayerScreenSide.Side.Right;

            if (isRight) rightWallet = wallet;
            else leftWallet = wallet;
        }

        if (leftWallet == null || rightWallet == null)
            Debug.LogWarning("[MultiCoinRace] Un des deux PlayerCoinWallet n'a pas ete trouve");

        if (coinSpawner == null)
            coinSpawner = FindFirstObjectByType<CoinSpawner>();

        // Chrono cache jusqu'a StartRound (meme frame que ShowGameplayBars : apparait avec les autres barres)
        SetTimersVisible(false);
    }

    private void SetTimersVisible(bool visible)
    {
        if (timerTexts == null) return;
        foreach (TextMeshProUGUI t in timerTexts)
            if (t != null) t.gameObject.SetActive(visible);
    }

    // Appele par MultiLevelStart au moment ou le rideau commence a se lever (StartOpening()),
    // pas au Start() de la scene : le chrono ne doit pas tourner pendant "Get ready"/le rideau ferme.
    public void StartRound()
    {
        SetTimersVisible(true);
        StartCoroutine(CountdownRoutine());
    }

    private void Update()
    {
        if (timerTexts == null) return;

        int seconds = Mathf.CeilToInt(Mathf.Max(0f, TimeRemaining));
        string text = $"{seconds / 60:00}:{seconds % 60:00}";
        bool lastSeconds = TimeRemaining <= lastSecondsThreshold;

        for (int i = 0; i < timerTexts.Count; i++)
        {
            TextMeshProUGUI t = timerTexts[i];
            if (t == null) continue;
            t.text = text;
            t.color = lastSeconds ? lastSecondsColor : timerBaseColors[i];
        }
    }

    private IEnumerator CountdownRoutine()
    {
        while (TimeRemaining > 0f)
        {
            TimeRemaining -= Time.deltaTime;
            yield return null;
        }

        TimeRemaining = 0f;
        EndRound();
    }

    private void EndRound()
    {
        int leftScore = leftWallet != null ? leftWallet.Count : 0;
        int rightScore = rightWallet != null ? rightWallet.Count : 0;

        if (coinSpawner != null)
            coinSpawner.StopSpawning();

        SentinelCycleManager sentinelCycle = FindFirstObjectByType<SentinelCycleManager>();
        if (sentinelCycle != null)
            sentinelCycle.StopCycle();

        if (leftWallet != null) FreezePlayer(leftWallet.gameObject);
        if (rightWallet != null) FreezePlayer(rightWallet.gameObject);

        // Arret sur image au buzzer : ennemis, pieces, ragdolls, particules figes d'un coup.
        // Pause bloquee : sinon Resume() remettrait le temps a 1 sous l'ecran de fin.
        // Le temps repasse a 1 au rechargement (RestartOnButtonCoroutine, et GameManager.Start).
        LevelManager levelManager = FindFirstObjectByType<LevelManager>();
        if (levelManager != null)
            levelManager.BlockPause();
        Time.timeScale = 0f;

        if (endRoundSound != null)
            audioSource.PlayOneShot(endRoundSound);

        ScoreRound(leftScore, rightScore);

        if (leftScore == rightScore)
        {
            Debug.Log($"[MultiCoinRace] Ex aequo, {leftScore} pieces chacun");
            RectTransform left = leftWallet != null ? ShowHalfScreenMessage(leftWallet.gameObject, "multi.tie", EndScreenTextIntro.Mode.Spin, leftScore) : null;
            RectTransform right = rightWallet != null ? ShowHalfScreenMessage(rightWallet.gameObject, "multi.tie", EndScreenTextIntro.Mode.Spin, rightScore) : null;
            StartCoroutine(ScorePopSequenceRoutine(left, right, 0f));
        }
        else
        {
            PlayerCoinWallet winner = leftScore > rightScore ? leftWallet : rightWallet;
            PlayerCoinWallet loser = leftScore > rightScore ? rightWallet : leftWallet;
            Debug.Log($"[MultiCoinRace] {(leftScore > rightScore ? "Left" : "Right")} gagne, {Mathf.Max(leftScore, rightScore)} contre {Mathf.Min(leftScore, rightScore)}");

            RectTransform first = winner != null ? ShowHalfScreenMessage(winner.gameObject, "multi.victory", EndScreenTextIntro.Mode.SlideDown, winner.Count) : null;
            RectTransform second = loser != null ? ShowHalfScreenMessage(loser.gameObject, "multi.lose", EndScreenTextIntro.Mode.SlideUp, loser.Count) : null;
            StartCoroutine(ScorePopSequenceRoutine(first, second, loserScoreDelay));
        }

        StartCoroutine(RestartOnButtonCoroutine());
    }

    // Point de manche : au gagnant, ou aux deux si egalite (Street Fighter II). Le HUD (MultiScoreDisplay)
    // le montre tout de suite. Les deux a targetScore en meme temps (forcement sur une egalite) : match nul.
    private void ScoreRound(int leftScore, int rightScore)
    {
        if (leftScore >= rightScore) MultiMatchScore.AddPoint(PlayerScreenSide.Side.Left);
        if (rightScore >= leftScore) MultiMatchScore.AddPoint(PlayerScreenSide.Side.Right);

        bool leftReached = MultiMatchScore.GetScore(PlayerScreenSide.Side.Left) >= targetScore;
        bool rightReached = MultiMatchScore.GetScore(PlayerScreenSide.Side.Right) >= targetScore;
        matchOver = leftReached || rightReached;
        matchDraw = leftReached && rightReached;
        matchWinnerSide = leftReached ? PlayerScreenSide.Side.Left : PlayerScreenSide.Side.Right;

        Debug.Log($"[MultiCoinRace] Match {MultiMatchScore.GetScore(PlayerScreenSide.Side.Left)} - {MultiMatchScore.GetScore(PlayerScreenSide.Side.Right)} (en {targetScore})"
            + (matchDraw ? " : match nul" : matchOver ? $" : {matchWinnerSide} gagne le match" : ""));
    }

    // Meme principe que GoalDoorNew.ReachGoal() : figer le transform ET l'animation,
    // sinon l'Animator continue de jouer la derniere intention (ex: course sur place).
    private static void FreezePlayer(GameObject player)
    {
        PlayerPhysicsMovement movement = player.GetComponent<PlayerPhysicsMovement>();
        if (movement != null)
            movement.enabled = false;

        Animator animator = player.GetComponentInChildren<Animator>();
        if (animator != null)
            animator.speed = 0f;
    }

    // Repris de MultiRaceManager.ShowHalfScreenMessage : overlay noir alpha 0.5 + texte,
    // sur la moitie d'ecran du joueur concerne (PlayerScreenSide, defaut Left si absent).
    private RectTransform ShowHalfScreenMessage(GameObject player, string message, EndScreenTextIntro.Mode intro, int score)
    {
        PlayerScreenSide screenSide = player.GetComponent<PlayerScreenSide>();
        bool isRight = screenSide != null && screenSide.side == PlayerScreenSide.Side.Right;

        GameObject canvasObj = new GameObject("CoinRaceEndScreenCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        roundCanvases.Add(canvasObj);
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = isRight ? new Vector2(0.5f, 0f) : new Vector2(0f, 0f);
        bgRect.anchorMax = isRight ? new Vector2(1f, 1f) : new Vector2(0.5f, 1f);
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bg = bgObj.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.5f);

        GameObject textObj = new GameObject("EndScreenText");
        textObj.transform.SetParent(bgObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        if (endScreenFont != null) text.font = endScreenFont;
        text.text = Loc.Text(message);
        text.fontSize = 80f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;

        EndScreenTextIntro.Play(textObj, intro, introDuration);

        // Score : sous le titre, invisible (echelle 0) jusqu'a son pop
        GameObject scoreObj = new GameObject("EndScreenScore");
        scoreObj.transform.SetParent(bgObj.transform, false);
        RectTransform scoreRect = scoreObj.AddComponent<RectTransform>();
        scoreRect.anchorMin = new Vector2(0.5f, 0.5f);
        scoreRect.anchorMax = new Vector2(0.5f, 0.5f);
        scoreRect.sizeDelta = new Vector2(800f, scoreFontSize * 1.5f);
        scoreRect.anchoredPosition = new Vector2(0f, -scoreOffsetY);
        scoreRect.localScale = Vector3.zero;

        TextMeshProUGUI scoreText = scoreObj.AddComponent<TextMeshProUGUI>();
        if (endScreenFont != null) scoreText.font = endScreenFont;
        scoreText.text = score.ToString();
        scoreText.fontSize = scoreFontSize;
        scoreText.alignment = TextAlignmentOptions.Center;
        scoreText.color = scoreColor;
        scoreText.raycastTarget = false;

        return scoreRect;
    }

    // Temps reel (arret sur image, timeScale 0). Apres l'entree du titre : pop du premier,
    // puis du second "delay" plus tard (0 = ensemble, cas d'egalite).
    private IEnumerator ScorePopSequenceRoutine(RectTransform first, RectTransform second, float delay)
    {
        yield return new WaitForSecondsRealtime(introDuration);

        if (first != null) StartCoroutine(ScorePopRoutine(first));
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        if (second != null) StartCoroutine(ScorePopRoutine(second));
    }

    // 0 -> overshoot (premiere moitie) -> 1 (seconde moitie)
    private IEnumerator ScorePopRoutine(RectTransform scoreRect)
    {
        float elapsed = 0f;
        while (elapsed < scorePopDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / scorePopDuration);
            float scale = t < 0.5f
                ? Mathf.Lerp(0f, scorePopOvershoot, t * 2f)
                : Mathf.Lerp(scorePopOvershoot, 1f, (t - 0.5f) * 2f);
            scoreRect.localScale = Vector3.one * scale;
            yield return null;
        }

        scoreRect.localScale = Vector3.one;
    }

    // Repris de MultiRaceManager.RestartOnButtonCoroutine. Match fini : un appui de plus, l'ecran de fin de
    // match remplace ceux de la manche (garde le pop des pieces de la derniere manche visible d'abord),
    // puis le score repart a zero avant le rechargement (sinon le match suivant serait deja gagne).
    private IEnumerator RestartOnButtonCoroutine()
    {
        // Temps reel : le jeu est en pause (timeScale 0), un WaitForSeconds ne finirait jamais
        yield return WaitForRestartButton();

        if (matchOver)
        {
            foreach (GameObject c in roundCanvases)
                if (c != null) Destroy(c);
            roundCanvases.Clear();
            ShowMatchEndScreen();

            yield return WaitForRestartButton();
            MultiMatchScore.ResetMatch();
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // Delai anti-appui accidentel, appui, puis relache (A est aussi le Sprint dans la scene rechargee)
    private IEnumerator WaitForRestartButton()
    {
        yield return new WaitForSecondsRealtime(restartPromptDelay);

        while (!RestartButtonPressed())
            yield return null;

        while (RestartButtonHeld())
            yield return null;
    }

    // Repris de MultiRaceManager.ShowMatchWonScreen (plein ecran, ordre 200), plus le match nul.
    private void ShowMatchEndScreen()
    {
        string key = matchDraw ? "multi.matchdraw"
            : matchWinnerSide == PlayerScreenSide.Side.Left ? "multi.matchwon.left" : "multi.matchwon.right";

        GameObject canvasObj = new GameObject("MatchEndCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bg = bgObj.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.5f);

        GameObject textObj = new GameObject("MatchEndText");
        textObj.transform.SetParent(bgObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        if (endScreenFont != null) text.font = endScreenFont;
        // Score final du match sur la ligne du dessous (Joueur 1 - Joueur 2), plus petit
        text.text = Loc.Get(key) + "\n<size=60%>" + MultiMatchScore.GetScore(PlayerScreenSide.Side.Left)
            + " - " + MultiMatchScore.GetScore(PlayerScreenSide.Side.Right) + "</size>";
        text.fontSize = 120f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;

        if (matchEndSound != null)
            audioSource.PlayOneShot(matchEndSound);
    }

    private bool RestartButtonPressed()
    {
        foreach (Gamepad gamepad in Gamepad.all)
        {
            if (gamepad.buttonSouth.wasPressedThisFrame)
                return true;
        }
        return Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame;
    }

    private bool RestartButtonHeld()
    {
        foreach (Gamepad gamepad in Gamepad.all)
        {
            if (gamepad.buttonSouth.isPressed)
                return true;
        }
        return Keyboard.current != null && Keyboard.current.enterKey.isPressed;
    }
}
