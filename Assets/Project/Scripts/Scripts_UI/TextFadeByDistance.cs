using UnityEngine;
using TMPro;

public class TextFadeByDistance : MonoBehaviour
{
    [SerializeField] private float distance = 8f;
    [SerializeField] private float fadeDuration = 1f;
    [SerializeField] private bool startVisible = true;
    [Tooltip("Vide = distance mesuree depuis ce texte. Rempli = depuis cet objet (ex. meme vide pour plusieurs textes : ils apparaissent ensemble).")]
    [SerializeField] private Transform distanceFrom;

    private TextMeshPro tmp;
    private Transform player;
    private float currentAlpha;
    private bool playerEnteredRange = false;

    void Start()
    {
        tmp = GetComponent<TextMeshPro>();
        currentAlpha = startVisible ? 1f : 0f;
        tmp.alpha = currentAlpha;

        GameObject playerGO = GameObject.FindWithTag("Player");
        if (playerGO != null)
            player = playerGO.transform;
    }

    void Update()
    {
        if (player == null) return;

        Vector3 from = distanceFrom != null ? distanceFrom.position : transform.position;
        float dist = Vector3.Distance(from, player.position);

        if (startVisible && !playerEnteredRange)
        {
            if (dist <= distance)
                playerEnteredRange = true;
            return;
        }

        float targetAlpha = dist <= distance ? 1f : 0f;
        currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, Time.deltaTime / fadeDuration);
        tmp.alpha = currentAlpha;
    }
}