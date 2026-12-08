using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Course multi (Versus) : enregistre le premier joueur qui atteint la porte.
// Le verrou "premiere arrivee" est deja dans GoalDoorNew (hasBeenReached), ici on ne fait que retenir le gagnant.
// Au premier arrivant : lance un compte a rebours pour l'autre joueur (loseCountdownDuration). Dans les deux
// cas c'est une defaite, ecran "YOU LOSE" sur sa moitie d'ecran : s'il atteint la porte a temps, deja fige
// par GoalDoorNew (comme le gagnant), juste l'ecran en plus. Sinon : elimination forcee, mort sans respawn
// (MultiRespawn desactive juste avant), feedback "tir" (son + flash + anim), puis l'ecran.
public class MultiRaceManager : MonoBehaviour
{
    [SerializeField] private GoalDoorNew goalDoor;
    [SerializeField] private float loseCountdownDuration = 5f;
    [SerializeField] private AudioClip eliminationSound;
    [Tooltip("Son joue (en 2D) quand l'ecran de fin de match apparait. Vide = pas de son.")]
    [SerializeField] private AudioClip matchEndSound;
    [FormerlySerializedAs("loseFont")]
    [SerializeField] private TMP_FontAsset endScreenFont;
    [Tooltip("Delai avant que A (ou Entree au clavier) relance le niveau depuis l'ecran YOU LOSE.")]
    [SerializeField] private float restartPromptDelay = 2f;
    [Tooltip("Si le 2e joueur atteint la porte moins de X secondes apres le 1er, c'est un ex aequo : aucun point, ecran different pour les deux.")]
    [SerializeField] private float tieWindow = 0.5f;
    [Tooltip("Nombre de manches a gagner pour remporter le match (First to X). En attendant un menu d'options, se regle ici.")]
    [SerializeField] private int targetScore = 10;
    [Tooltip("Duree d'entree du texte des ecrans de fin : VICTORY descend, YOU LOSE monte, EX AEQUO tourne. 0 = apparition seche.")]
    [SerializeField] private float introDuration = 1f;

    [Header("Compte a rebours du perdant")]
    [Tooltip("TimerText de la moitie gauche (UI_Multi). Seul celui du perdant s'allume, pendant loseCountdownDuration. Vide = pas d'affichage.")]
    [SerializeField] private TextMeshProUGUI leftTimerText;
    [SerializeField] private TextMeshProUGUI rightTimerText;
    [SerializeField] private Color loseCountdownColor = Color.red;
    [Tooltip("Joue a chaque seconde du compte a rebours (pas a 0 : c'est le son d'elimination). Vide = pas de son.")]
    [SerializeField] private AudioClip loseCountdownTickSound;

    public GameObject Winner { get; private set; }
    public event Action<GameObject> OnRaceWon;

    private GameObject firstReacher;
    private bool decided;
    private GameObject pendingLoser;
    private AudioSource audioSource;
    private bool matchOver;
    private PlayerScreenSide.Side lastWinnerSide;
    private GameObject victoryCanvas;
    private GameObject loseCanvas;

    // Ecrans de fin (VICTORY, YOU LOSE, EX AEQUO, MATCH WON), ordre 100/200 devant l'UI multi :
    // masques pendant la pause (Time.timeScale a 0), sinon ils passent devant le menu. Meme regle que MultiLevelStart.
    private readonly List<Canvas> endCanvases = new List<Canvas>();
    // Derniere frame en pause : l'appui qui ferme le menu ne doit pas relancer le niveau (RestartOnButtonCoroutine).
    private int lastPausedFrame = -1;

    private void Update()
    {
        bool paused = Time.timeScale <= 0f;
        if (paused) lastPausedFrame = Time.frameCount;

        for (int i = endCanvases.Count - 1; i >= 0; i--)
        {
            if (endCanvases[i] == null) { endCanvases.RemoveAt(i); continue; }
            endCanvases[i].enabled = !paused;
        }
    }

    private void Start()
    {
        // Ecran de lancement multi (MultiStartUI) : si le joueur a choisi "First to X" avant de
        // charger ce niveau, l'override prime sur la valeur d'Inspector. Null (scene testee
        // directement en editeur, sans passer par le menu) = targetScore d'Inspector inchange.
        if (MultiMatchScore.TargetScoreOverride.HasValue)
            targetScore = MultiMatchScore.TargetScoreOverride.Value;

        // Son en 2D (pas PlayClipAtPoint) : signal "meta" comme l'ecran YOU LOSE, doit s'entendre
        // pareil quelle que soit la position du perdant par rapport a l'unique Audio Listener de la scene.
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;

        if (goalDoor == null)
            goalDoor = FindFirstObjectByType<GoalDoorNew>();

        if (goalDoor == null)
        {
            Debug.LogWarning("[MultiRace] Aucune GoalDoorNew trouvee dans la scene");
            return;
        }

        goalDoor.OnPlayerReached += HandlePlayerReached;
    }

    private void OnDestroy()
    {
        if (goalDoor != null)
            goalDoor.OnPlayerReached -= HandlePlayerReached;
    }

    private void HandlePlayerReached(GameObject player)
    {
        // Premier arrivant : pas de decision immediate, on laisse une fenetre au 2e joueur
        // pour un ex aequo avant de declarer la victoire (voir DecideWinnerAfterWindow).
        if (firstReacher == null)
        {
            firstReacher = player;
            StartCoroutine(DecideWinnerAfterWindow(player));
            return;
        }

        // 2e joueur, dans la fenetre d'ex aequo : la coroutine ci-dessous n'a pas encore tranche.
        if (!decided)
        {
            decided = true;
            HandleTie(firstReacher, player);
            return;
        }

        // Decision deja prise (victoire declaree) : le joueur qui restait a fini a temps,
        // deja fige par GoalDoorNew, mais reste une defaite (arrive 2e apres la fenetre)
        // donc meme ecran YOU LOSE que l'elimination forcee.
        if (player == pendingLoser)
        {
            pendingLoser = null;
            goalDoor.FadeOut();
            ShowLoseScreen(player);
        }
    }

    private IEnumerator DecideWinnerAfterWindow(GameObject player)
    {
        yield return new WaitForSeconds(tieWindow);

        // L'autre joueur est arrive entre-temps (dans la fenetre) : deja tranche en ex aequo.
        if (decided) yield break;

        decided = true;
        Winner = player;
        Debug.Log($"[MultiRace] {player.name} gagne la course");

        PlayerScreenSide winnerScreenSide = player.GetComponent<PlayerScreenSide>();
        PlayerScreenSide.Side winnerSide = winnerScreenSide != null ? winnerScreenSide.side : PlayerScreenSide.Side.Left;
        MultiMatchScore.AddPoint(winnerSide);
        matchOver = MultiMatchScore.GetScore(winnerSide) >= targetScore;
        lastWinnerSide = winnerSide;

        victoryCanvas = ShowHalfScreenMessage(player, "VictoryScreenCanvas", "VictoryText", "multi.victory", EndScreenTextIntro.Mode.SlideDown);

        OnRaceWon?.Invoke(player);

        // La porte reste visible tant que l'autre joueur peut encore l'atteindre (GoalDoorNew ne la fait
        // plus disparaitre seule en multi) : fondu a son arrivee ou a la fin de son compte a rebours.
        pendingLoser = FindTheOtherPlayer(player);
        if (pendingLoser != null)
            StartCoroutine(LoseCountdownCoroutine(pendingLoser));
        else
            goalDoor.FadeOut();
    }

    // Ex aequo : les deux joueurs ont touche la porte a moins de tieWindow d'intervalle.
    // Aucun point au score (ni AddPoint, ni Winner), meme ecran "EX AEQUO" des deux cotes.
    private void HandleTie(GameObject playerA, GameObject playerB)
    {
        Debug.Log($"[MultiRace] Ex aequo entre {playerA.name} et {playerB.name}");

        goalDoor.FadeOut();

        ShowHalfScreenMessage(playerA, "TieScreenCanvas", "TieText", "multi.tie", EndScreenTextIntro.Mode.Spin);
        ShowHalfScreenMessage(playerB, "TieScreenCanvas", "TieText", "multi.tie", EndScreenTextIntro.Mode.Spin);

        // Un seul redemarrage possible pour toute la course : un seul appel suffit.
        StartCoroutine(RestartOnButtonCoroutine());
    }

    private GameObject FindTheOtherPlayer(GameObject winner)
    {
        PlayerHealth[] allPlayers = FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None);
        foreach (PlayerHealth ph in allPlayers)
        {
            if (ph.gameObject != winner)
                return ph.gameObject;
        }
        return null;
    }

    private IEnumerator LoseCountdownCoroutine(GameObject loser)
    {
        // Chrono sur la moitie d'ecran du perdant : MM:SS, couleur loseCountdownColor, un tic par seconde affichee
        PlayerScreenSide loserScreenSide = loser.GetComponent<PlayerScreenSide>();
        bool loserIsRight = loserScreenSide != null && loserScreenSide.side == PlayerScreenSide.Side.Right;
        TextMeshProUGUI timer = loserIsRight ? rightTimerText : leftTimerText;
        if (timer != null)
        {
            timer.color = loseCountdownColor;
            timer.gameObject.SetActive(true);
        }

        float remaining = loseCountdownDuration;
        int lastShown = -1;
        while (remaining > 0f && pendingLoser == loser)
        {
            int seconds = Mathf.CeilToInt(remaining);
            if (seconds != lastShown)
            {
                lastShown = seconds;
                if (timer != null) timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
                if (loseCountdownTickSound != null) audioSource.PlayOneShot(loseCountdownTickSound);
            }
            yield return null;
            remaining -= Time.deltaTime;
        }

        if (timer != null)
            timer.gameObject.SetActive(false);

        // A fini entre-temps (pendingLoser efface par HandlePlayerReached) : rien a faire.
        if (pendingLoser != loser) yield break;

        PlayerHealth loserHealth = loser.GetComponent<PlayerHealth>();
        if (loserHealth == null) yield break;

        Debug.Log($"[MultiRace] {loser.name} n'a pas fini a temps : elimination");

        goalDoor.FadeOut();

        // Desactive le respawn AVANT la mort forcee : sans ca MultiRespawn le remettrait en jeu normalement.
        // Aussi si deja mort (lave, sentinelle...) : sinon il respawnerait et continuerait sans ecran de fin.
        // StopAllCoroutines : desactiver un composant ne stoppe PAS ses coroutines, il faut annuler
        // explicitement une RespawnRoutine deja en attente (mort juste avant la fin du compte a rebours).
        MultiRespawn respawn = loser.GetComponent<MultiRespawn>();
        if (respawn != null)
        {
            respawn.StopAllCoroutines();
            respawn.enabled = false;
        }

        // Deja mort a la fin du compte a rebours : pas de tir force (il est deja a terre), juste l'ecran.
        if (!loserHealth.IsDead())
        {
            // Feedback "tir" (son + flash rouge + anim "Shot"), sans laser : la sentinelle est deja arretee
            // a ce stade (un joueur a deja gagne), donc pas de position de tir credible a montrer.
            PlayerDetectionFeedback feedback = loser.GetComponent<PlayerDetectionFeedback>();
            if (feedback != null)
                feedback.OnImpactPlaceholder();
            if (eliminationSound != null)
                audioSource.PlayOneShot(eliminationSound);

            loserHealth.TakeHeadshot();
        }

        ShowLoseScreen(loser);
    }

    private void ShowLoseScreen(GameObject loser)
    {
        loseCanvas = ShowHalfScreenMessage(loser, "LoseScreenCanvas", "LoseText", "multi.lose", EndScreenTextIntro.Mode.SlideUp);
        StartCoroutine(RestartOnButtonCoroutine());
    }

    // Overlay noir alpha 0.5 + texte, sur la moitie d'ecran du joueur concerne (PlayerScreenSide,
    // defaut Left si absent). Partage entre l'ecran VICTORY (gagnant) et YOU LOSE (perdant).
    // Retourne le canvas cree pour que l'appelant puisse le detruire plus tard (ecran MATCH WON).
    private GameObject ShowHalfScreenMessage(GameObject player, string canvasName, string textName, string message, EndScreenTextIntro.Mode intro)
    {
        PlayerScreenSide screenSide = player.GetComponent<PlayerScreenSide>();
        bool isRight = screenSide != null && screenSide.side == PlayerScreenSide.Side.Right;

        GameObject canvasObj = new GameObject(canvasName);
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        endCanvases.Add(canvas);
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

        GameObject textObj = new GameObject(textName);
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

        return canvasObj;
    }

    // A (croix Sud manette) relance le niveau depuis l'ecran YOU LOSE, apres un delai (evite un
    // appui accidentel juste apres l'affichage). A est aussi le bouton Sprint : on attend qu'il
    // soit relache avant de recharger la scene, sinon Sprint pourrait se redeclencher tout seul
    // des l'activation des inputs dans la scene rechargee (bouton toujours physiquement enfonce).
    // Si le match est fini (targetScore atteint), un ecran MATCH WON s'ajoute par-dessus et le
    // score repart a zero avant le rechargement (sinon le match suivant serait deja gagne d'avance).
    private IEnumerator RestartOnButtonCoroutine()
    {
        if (matchOver)
            ShowMatchWonScreen();

        yield return new WaitForSeconds(restartPromptDelay);

        // Pendant la pause (et la frame qui la ferme), A sert au menu : pas de redemarrage.
        while (Time.timeScale <= 0f || Time.frameCount <= lastPausedFrame + 1 || !RestartButtonPressed())
            yield return null;

        while (RestartButtonHeld())
            yield return null;

        if (matchOver)
            MultiMatchScore.ResetMatch();

        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // Ecran plein ecran quand le match est gagne, pas juste la manche. Remplace les ecrans
    // VICTORY/YOU LOSE de la manche qui vient de sceller le match (detruits ici) plutot que de
    // s'afficher par-dessus, et annonce le camp gagnant (lastWinnerSide, fixe au moment ou
    // matchOver passe a true dans DecideWinnerAfterWindow).
    private void ShowMatchWonScreen()
    {
        if (victoryCanvas != null) Destroy(victoryCanvas);
        if (loseCanvas != null) Destroy(loseCanvas);

        string matchWonKey = lastWinnerSide == PlayerScreenSide.Side.Left ? "multi.matchwon.left" : "multi.matchwon.right";

        GameObject canvasObj = new GameObject("MatchWonCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        endCanvases.Add(canvas);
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

        GameObject textObj = new GameObject("MatchWonText");
        textObj.transform.SetParent(bgObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        if (endScreenFont != null) text.font = endScreenFont;
        // Score final du match sur la ligne du dessous (Joueur 1 - Joueur 2), plus petit
        text.text = Loc.Get(matchWonKey) + "\n<size=60%>" + MultiMatchScore.GetScore(PlayerScreenSide.Side.Left)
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
