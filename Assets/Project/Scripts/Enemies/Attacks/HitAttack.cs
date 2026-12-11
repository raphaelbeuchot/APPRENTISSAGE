using UnityEngine;
using System.Collections;

public class HitAttack : MonoBehaviour, IAttackBehavior
{
    private EnemyAI_AStar enemy;
    private EnemyHealth enemyHealth;
    private EnemyStats stats;
    private PlayerStats playerStats;
    private Rigidbody enemyRb;
    private PlayerPhysicsMovement player;
    private Rigidbody playerRb;
    private Animator animator;
    private Renderer enemyRenderer;
    private Material originalMaterial;
    private WindupFlashTargets flashTargets;

    private bool isCancelled = false;
    private bool willHit = false;


    public bool isInWindup = false;
    private bool windupAnimComplete = false;
    private Coroutine windupCoroutine;

    public bool isLockedInIdle = false;
    private bool isAttacking = false;
    private AudioSource audioSource;

    public void Initialize(EnemyStats stats, PlayerStats playerStats, Transform enemyTransform, Rigidbody enemyRigidbody)
    {
        this.stats = stats;
        this.playerStats = playerStats;
        this.enemyRb = enemyRigidbody;

        enemy = GetComponent<EnemyAI_AStar>();
        enemyHealth = GetComponent<EnemyHealth>();
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        enemyRenderer = GetComponentInChildren<Renderer>();
        if (enemyRenderer != null)
        {
            originalMaterial = enemyRenderer.material;
        }
        flashTargets = GetComponent<WindupFlashTargets>();
    }

    public bool CanAttack() => !isInWindup && !isAttacking && !isLockedInIdle;
    public bool IsAttacking() => isAttacking;
    public bool IsInSpecialState() => isInWindup || isAttacking;

    // Non utilise pour Hitter mais requis par IAttackBehavior
    public bool IsGrabbing() => false;

    public void AttemptAttack(GameObject target)
    {
        // Pas utilise directement, on passe par StartWindup
    }

    // Fige la cible au debut du windup : targetHuman peut passer a null en plein
    // windup si l'ennemi perd le joueur de vue, et en multi c'est le joueur poursuivi
    // (pas forcement le premier de la scene) qui doit encaisser le coup.
    bool LatchTarget()
    {
        Transform target = enemy != null ? enemy.targetHuman : null;
        if (target == null) return false;

        PlayerPhysicsMovement p = target.GetComponentInParent<PlayerPhysicsMovement>();
        if (p == null) return false;

        player = p;
        playerRb = p.GetComponent<Rigidbody>();
        return true;
    }

    public void StartWindup()
    {
        if (isInWindup || isAttacking || isLockedInIdle) return;
        if (!LatchTarget()) return;
        isCancelled = false;
        willHit = false;
        windupCoroutine = StartCoroutine(WindupCoroutine());
    }

    IEnumerator WindupCoroutine()
    {
        isInWindup = true;
        windupAnimComplete = false;

        if (animator != null)
            animator.SetTrigger("HitWindupTrigger");
        if (audioSource != null && stats.hitWindupSound != null)
        {
            audioSource.clip = stats.hitWindupSound;
            audioSource.Play();
        }

        StartCoroutine(WindupWhiteEffect());

        while (!windupAnimComplete)
        {
            if (enemyHealth != null && enemyHealth.IsDead())
            {
                CancelWindup();
                yield break;
            }

            if (enemyHealth != null && enemyHealth.IsRecovering())
            {
                CancelWindup();
                yield break;
            }

            // AJOUT SENTINELLE
            if (enemy != null && enemy.isStunnedBySentinel)
            {
                CancelWindup();
                yield break;
            }

            yield return null;
        }

        isInWindup = false;

        if (player == null)
        {
            FailHit();
            yield break;
        }

        float dist = Vector3.Distance(transform.position, player.transform.position);
        Vector3 dirToPlayer = (player.transform.position - transform.position).normalized;
        float angle = Vector3.Angle(transform.forward, dirToPlayer);
        Vector3 losOrigin = transform.position + Vector3.up * 0.5f;
        Vector3 losTarget = player.transform.position + Vector3.up * 0.5f;
        bool hasLOS = !Physics.Raycast(losOrigin, (losTarget - losOrigin).normalized, Vector3.Distance(losOrigin, losTarget), LayerMask.GetMask("Obstacle"));

        willHit = dist <= stats.attackRange && angle <= stats.detectionAngle / 1.75f && hasLOS;

        if (!willHit)
        {
            FailHit();
        }
    }

    IEnumerator WindupWhiteEffect()
    {
        while (isInWindup)
        {
            if (flashTargets != null && flashTargets.HasTargets)
                flashTargets.Flash(stats.windupMaterial);
            else if (enemyRenderer != null && stats.windupMaterial != null)
                enemyRenderer.material = stats.windupMaterial;
            yield return null;
        }
        RestoreVisual();
    }

    public void CancelAttack()
    {
        isCancelled = true;

        if (isInWindup)
        {
            CancelWindup();
            return;
        }
        if (isAttacking)
        {
            StopAllCoroutines();
            isAttacking = false;
            isInWindup = false;
            windupAnimComplete = true;
            RestoreVisual();
            if (animator != null)
            {
                animator.Play("Sad Idle", 0, 0f);
            }
            StartCoroutine(LockInIdleCoroutine(1.5f));
        }
    }
    void RestoreVisual()
    {
        if (flashTargets != null) flashTargets.Restore();
        if (enemyRenderer != null && originalMaterial != null)
            enemyRenderer.material = originalMaterial;
    }

    // Appele par EnemyAnimationEvents via Animation Event
    public void OnHitLand()
    {
        if (!willHit) return;

        if (enemyHealth != null && enemyHealth.IsRecovering()) return;

        if (player == null) return;

        float dist = Vector3.Distance(transform.position, player.transform.position);
        if (dist > stats.attackRange)
        {
            FailHit();
            return;
        }

        Vector3 dirToPlayer = (player.transform.position - transform.position).normalized;
        float angle = Vector3.Angle(transform.forward, dirToPlayer);
        if (angle > stats.detectionAngle / 1.75f)
        {
            FailHit();
            return;
        }

        Vector3 losOrigin = transform.position + Vector3.up * 0.5f;
        Vector3 losTarget = player.transform.position + Vector3.up * 0.5f;
        Vector3 losDir = (losTarget - losOrigin).normalized;
        float losDist = Vector3.Distance(losOrigin, losTarget);

        if (Physics.Raycast(losOrigin, losDir, losDist, LayerMask.GetMask("Obstacle")))
        {
            FailHit();
            return;
        }

        // Hit valide
        isAttacking = true;
        windupAnimComplete = true;

        // Degats
        PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            float healthBefore = playerHealth.GetCurrentHealth();
            playerHealth.TakeDamage((int)stats.meleeDamage);

            // Silhouette rouge seulement si de la vie a ete perdue (un coup qui repousse sans degats, ou
            // le mode invincible, ne flashe pas) et pas si le coup a tue (la mort a son propre traitement)
            if (playerHealth.GetCurrentHealth() < healthBefore && !playerHealth.IsDead())
            {
                PlayerDetectionFeedback hitFeedback = player.GetComponent<PlayerDetectionFeedback>();
                if (hitFeedback != null)
                    hitFeedback.OnHitTaken();

                HitStop hitStop = player.GetComponent<HitStop>();
                if (hitStop != null)
                    hitStop.Play();
            }
        }

        // Recoil player
        Vector3 recoilDir = (player.transform.position - transform.position).normalized;
        recoilDir.y = 0f;
        player.ApplyKnockback(recoilDir * stats.meleeKnockbackForce, 0.3f);

        if (audioSource != null && stats.hitLandSound != null)
            audioSource.PlayOneShot(stats.hitLandSound);
        SpawnHitLandEffect(recoilDir);
        if (animator != null)
            animator.SetTrigger("HitEndTrigger");

        StartCoroutine(FinishAttack());
    }

    void SpawnHitLandEffect(Vector3 recoilDir)
    {
        if (stats.hitLandEffect == null || player == null) return;

        // Sur le joueur, a hauteur de poitrine, legerement du cote de l'ennemi
        Vector3 pos = player.transform.position + Vector3.up * stats.hitLandEffectHeight - recoilDir * 0.3f;
        // Rotation du prefab (ex. X -90 : cercle du module Shape a plat, plan XZ) ; pas d'orientation camera, pour le multi
        GameObject fx = Instantiate(stats.hitLandEffect, pos, stats.hitLandEffect.transform.rotation);
        Destroy(fx, stats.hitLandEffectLifetime);
    }

    void FailHit()
    {
        if (audioSource != null)
            audioSource.Stop();
        if (audioSource != null && stats.hitWindupFailSound != null)
            audioSource.PlayOneShot(stats.hitWindupFailSound);
        windupAnimComplete = true;
        isInWindup = false;
        RestoreVisual();

        if (animator != null)
            animator.SetTrigger("HitFailTrigger");

        // Test agressivite max (2026-12-11) : plus de pause de 1.5 s ni d'oubli de la poursuite
        // apres un coup rate. Ancien : StartCoroutine(LockInIdleCoroutine(1.5f));
        if (enemy != null)
            enemy.ResumeChaseAfterMiss();
    }

    IEnumerator FinishAttack()
    {
        yield return new WaitForSeconds(stats.meleeAttackDuration);
        isAttacking = false;
        RestoreVisual();
        StartCoroutine(LockInIdleCoroutine(1f));
    }

    public void CancelWindup()
    {
        if (!isInWindup) return;

        isInWindup = false;
        isCancelled = true;
        windupAnimComplete = true;
        if (audioSource != null)
            audioSource.Stop();
        willHit = false;
        if (windupCoroutine != null)
        {
            StopCoroutine(windupCoroutine);
            windupCoroutine = null;
        }

        RestoreVisual();

        if (animator != null)
            animator.Play("Sad Idle", 0, 0f);

        StartCoroutine(LockInIdleCoroutine(1.5f));
    }

    IEnumerator LockInIdleCoroutine(float duration)
    {
        isLockedInIdle = true;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (enemy != null)
            {
                enemy.currentState = EnemyAI_AStar.State.Idle;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (enemy != null)
            enemy.ResetChaseState();
        isLockedInIdle = false;

        if (enemy != null)
        {
            enemy.DetectHumans();
            if (enemy.isOnIslandPlatform)
                enemy.currentState = EnemyAI_AStar.State.OnIslandPlatform;
        }
    }
    public void ForceStop()
    {
        StopAllCoroutines();

        isInWindup = false;
        isAttacking = false;
        isLockedInIdle = false;
        windupAnimComplete = true;

        RestoreVisual();

        if (animator != null)
            animator.Play("Sad Idle", 0, 0f);

        if (enemyRb != null)
            enemyRb.linearVelocity = Vector3.zero;
    }

    // Reprise apres un gel (BossTransition) : coroutines deja coupees, on remet l'attaque a zero
    public void ResetAfterFreeze()
    {
        ForceStop();
        windupCoroutine = null;
        willHit = false;
        isCancelled = false;
    }

    public void OnWindupComplete()
    {
        windupAnimComplete = true;
    }
}