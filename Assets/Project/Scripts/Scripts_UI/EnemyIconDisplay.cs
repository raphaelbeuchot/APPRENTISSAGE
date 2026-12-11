using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class EnemyIconDisplay : MonoBehaviour
{
    [SerializeField] private Image aliveIcon;
    [SerializeField] private Image deadIcon;
    [SerializeField] private GameObject broomImpactUIPrefab;
    [SerializeField] private Sprite[] broomFrames;
    [SerializeField] private float frameDuration = 0.08f;

    private EnemyHealth trackedEnemy;
    private EnemyIconsUI manager;

    // Lus par EnemyIconsUI (AllDead / AllCleaned) pour l'ecran de victoire
    public bool IsDead { get; private set; }
    public bool IsCleaned { get; private set; }

    public EnemyHealth GetTrackedEnemy()
    {
        return trackedEnemy;
    }

    public void Initialize(EnemyHealth enemy, EnemyIconsUI uiManager)
    {
        trackedEnemy = enemy;
        manager = uiManager;

        if (trackedEnemy != null)
        {
            trackedEnemy.OnTakeDamage += HandleDamage;
            trackedEnemy.OnDeath += HandleDeath;
        }

        aliveIcon.gameObject.SetActive(true);
        deadIcon.gameObject.SetActive(false);

        // Ennemi deja mort a l'apparition de son icone (barre qui se remplit pendant les premieres secondes)
        if (trackedEnemy != null && trackedEnemy.IsDead()) HandleDeath();
    }

    private void HandleDamage()
    {
        if (manager != null)
            manager.FlashIconRed(this);
    }

    private void HandleDeath()
    {
        IsDead = true;
        aliveIcon.gameObject.SetActive(false);
        deadIcon.gameObject.SetActive(true);
    }

    public Image GetAliveImage()
    {
        return aliveIcon;
    }

    public void SetCleaned()
    {
        IsDead = true;
        IsCleaned = true;
        aliveIcon.gameObject.SetActive(false);
        deadIcon.gameObject.SetActive(false);
        StartCoroutine(PlayBroomThenDestroy());
    }

    private IEnumerator PlayBroomThenDestroy()
    {
        if (broomImpactUIPrefab != null && broomFrames != null && broomFrames.Length > 0)
        {
            GameObject broomGO = Instantiate(broomImpactUIPrefab, transform);
            Image broomImage = broomGO.GetComponent<Image>();
            if (broomImage != null)
            {
                foreach (Sprite frame in broomFrames)
                {
                    broomImage.sprite = frame;
                    yield return new WaitForSeconds(frameDuration);
                }
            }
        }
        if (manager != null)
            manager.OnIconCleaned(this);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (trackedEnemy != null)
        {
            trackedEnemy.OnTakeDamage -= HandleDamage;
            trackedEnemy.OnDeath -= HandleDeath;
        }
    }
}