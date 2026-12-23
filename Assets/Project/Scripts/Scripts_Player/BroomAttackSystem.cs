using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class BroomAttackSystem : MonoBehaviour
{
    [Header("Player Stats")]
    public PlayerStats stats;

    [Header("References")]
    private Rigidbody rb;
    private PlayerHealth health;
    private PlayerPhysicsMovement movement;
    private AudioSource audioSource;
    private PlayerLoadout loadout;

    [Header("Impact Effects")]
    [SerializeField] private GameObject[] broomImpactEffects;



    private bool isAttacking = false;
    // Coroutine du coup de balai en cours, gardee pour pouvoir l'annuler seule
    // (StopAllCoroutines tuerait aussi les KnockdownTarget des zombies).
    private Coroutine broomAttackRoutine;

    private bool isGrabbed = false;
    private Animator animator;
    // Par nom et non par numero : le calque Aim (tomates) est insere sous Upper Body.
    private int UpperBodyLayer => animator.GetLayerIndex("Upper Body");
    void Start()
    {
        if (stats == null)
        {
            Debug.LogError("PlayerStats non assigne sur " + gameObject.name);
            return;
        }
        

        rb = GetComponent<Rigidbody>();
        health = GetComponent<PlayerHealth>();
        movement = GetComponent<PlayerPhysicsMovement>();
        loadout = GetComponent<PlayerLoadout>();
        animator = GetComponentInChildren<Animator>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
    }

    void Update()
    {
        if (stats == null) return;


        bool broomPressed = movement != null ? movement.InputBroomAttackPressed : PlayerInputManager.Instance.BroomAttackPressed;
        if (!broomPressed) return;

        // Meme bouton, deux effets : balai si equipe, bousculade sinon (pas deux actions
        // differentes sur deux boutons pour un effet similaire, cf. discussion bousculade/balai).
        bool hasBroom = loadout == null || loadout.hasBroom;

        if (hasBroom)
        {
            if (CanAttack())
                broomAttackRoutine = StartCoroutine(PerformBroomAttack());
        }
        else
        {
            if (CanShove())
                StartCoroutine(PerformShove());
        }
    }

    // Gardes communes au balai et a la bousculade (le joueur ne peut faire ni l'un ni l'autre
    // dans ces etats), independamment du cout en stamina propre a chaque action.
    bool CanAct()
    {
        if (isGrabbed)
        {
            Debug.Log("Cannot attack: player is grabbed!");
            return false;
        }

        if (movement != null && movement.grabState == PlayerPhysicsMovement.GrabState.Recoil)
        {
            return false;
        }

        if (movement != null && (movement.IsGroggy() || movement.IsSweeping()))
        {
            Debug.Log("Cannot attack: player is swept/groggy");
            return false;
        }

        if (isAttacking)
        {
            Debug.Log("Cannot attack: already attacking");
            return false;
        }

        if (health != null && health.IsDead())
        {
            Debug.Log("Cannot attack: player is dead");
            return false;
        }

        if (movement != null && !movement.enabled)
        {
            Debug.Log("Cannot attack: movement disabled");
            return false;
        }

        return true;
    }

    bool CanAttack()
    {
        if (!CanAct()) return false;

        // Pas de balai bas en multi (InputBroomLowActive vaut false hors singleton) : voir PlayerPhysicsMovement.
        if (movement != null && movement.InputBroomLowActive)
        {
            return false;
        }

        if (movement != null && movement.GetCurrentStamina() < stats.broomStaminaCost)
        {
            Debug.Log("Cannot broom attack: not enough stamina!");
            return false;
        }

        return true;
    }

    bool CanShove()
    {
        if (!CanAct()) return false;

        if (movement != null && movement.GetCurrentStamina() < stats.shoveStaminaCost)
        {
            Debug.Log("Cannot shove: not enough stamina!");
            return false;
        }

        return true;
    }

    IEnumerator PerformShove()
    {
        isAttacking = true;

        if (movement != null)
        {
            movement.ExitCrouch();

            float currentStamina = movement.GetCurrentStamina();
            movement.UpdateStamina(currentStamina - stats.shoveStaminaCost);

            movement.TryShove(transform.forward);
        }

        yield return new WaitForSeconds(stats.shoveActionDuration);

        isAttacking = false;
    }

    IEnumerator PerformBroomAttack()
    {
        isAttacking = true;

        if (movement != null)
            movement.ExitCrouch();

        // CONSOMMER LA STAMINA
        if (movement != null)
        {
            float currentStamina = movement.GetCurrentStamina();
            movement.UpdateStamina(currentStamina - stats.broomStaminaCost);
        }

        // ACTIVER LE LAYER UPPER BODY + TRIGGER
        if (animator != null)
        {
            animator.SetLayerWeight(UpperBodyLayer, 1f);
            animator.SetTrigger("BroomAttack");
        }

        

        // ATTENDRE TOUTE LA DUREE DE L'ANIMATION
        yield return new WaitForSeconds(stats.broomAttackDuration);

        // Plus de lerp forc�, laisser l'Animator g�rer la transition
        isAttacking = false;
        broomAttackRoutine = null;

        // Reset SEULEMENT si n�cessaire pour �viter conflits spray
        if (animator != null)
        {
            // Pas de Rebind : il relancait la locomotion du Base Layer (saccade en marchant).
            // Broom -> Empty revient seul ; on oublie juste les triggers restes armes pendant le coup.
            animator.ResetTrigger("BroomAttack");
            animator.ResetTrigger("SprayAttack");
        }
    }

    public void OnBroomHit()
    {
        // Attaque annulee (touche par un autre joueur avant que notre coup ne parte) :
        // l'animation event peut quand meme arriver, il ne doit rien toucher.
        if (!isAttacking) return;

        bool hitSomething = false;

        Collider[] hits = Physics.OverlapSphere(
            transform.position + Vector3.up * 1f,
            stats.broomRange,
            LayerMask.GetMask("Zombie")
        );

        foreach (Collider hit in hits)
        {
            if (hit.gameObject == gameObject) continue;

            Vector3 directionToTarget = (hit.transform.position - transform.position).normalized;
            directionToTarget.y = 0f;

            float angleToTarget = Vector3.Angle(transform.forward, directionToTarget);

            if (angleToTarget > stats.broomConeAngle / 2f)
            {
                continue;
            }

            Vector3 rayOrigin = transform.position + Vector3.up * 0.5f;
            Vector3 targetPoint = hit.bounds.center;
            Vector3 directionToTarget3D = (targetPoint - rayOrigin).normalized;
            float distance = Vector3.Distance(rayOrigin, targetPoint);

            RaycastHit hitInfo;
            if (Physics.Raycast(rayOrigin,
                                directionToTarget3D,
                                out hitInfo,
                                distance,
                                LayerMask.GetMask("Obstacle")))
            {
                Debug.Log($"[BROOM] {hit.name} est derriere un obstacle, ignore");
                continue;
            }

            EnemyHealth enemyHealth = hit.GetComponent<EnemyHealth>();
            if (enemyHealth != null && !enemyHealth.IsDead())
            {
                GrabAttack grab = enemyHealth.GetComponent<GrabAttack>();

                // Zombie en train de tenir un joueur : on libere l'allie, puis on laisse le
                // traitement normal du coup de balai continuer ci-dessous (knockback, cooldown
                // via KnockdownTarget, etc.) - c'est litteralement un coup de balai sur ce
                // zombie, pas de raison d'avoir un traitement different.
                if (grab != null && grab.isGrabbing)
                {
                    grab.ReleaseByAlly();
                }

                hitSomething = true;

                if (broomImpactEffects != null && broomImpactEffects.Length > 0)
                {
                    int randomIndex = Random.Range(0, broomImpactEffects.Length);
                    Instantiate(broomImpactEffects[randomIndex], hit.bounds.center, Quaternion.identity);
                }

                Vector3 knockbackDir = (hit.transform.position - transform.position).normalized;
                knockbackDir.y = 0;

                Rigidbody targetRb = hit.GetComponent<Rigidbody>();
                if (targetRb != null)
                {
                    float knockbackMult = ModifierApplier.Instance != null ? ModifierApplier.Instance.broomKnockbackMultiplier : 1f;
                    targetRb.AddForce(knockbackDir * stats.broomKnockbackForce * knockbackMult, ForceMode.VelocityChange);
                    enemyHealth.SetKnockbackState(0.8f);
                }

                enemyHealth.TakeMeleeDamage(EnemyHealth.AttackType.Broom);

                // Anim de coup de balai recu : trigger "BroomHit" si l'Animator de l'ennemi l'a
                Animator enemyAnimator = enemyHealth.GetComponentInChildren<Animator>();
                if (enemyAnimator != null)
                {
                    foreach (AnimatorControllerParameter p in enemyAnimator.parameters)
                    {
                        if (p.name == "BroomHit" && p.type == AnimatorControllerParameterType.Trigger)
                        {
                            enemyAnimator.SetTrigger("BroomHit");
                            break;
                        }
                    }
                }

                if (grab != null && grab.isInWindup)
                {
                    grab.CancelWindup();
                    Debug.Log($"[BROOM] Cancelled {enemyHealth.gameObject.name} grab windup");
                }

                HitAttack hitAttack = enemyHealth.GetComponent<HitAttack>();
                if (hitAttack != null && (hitAttack.isInWindup || hitAttack.IsAttacking()))
                {
                    hitAttack.CancelAttack();
                    Debug.Log($"[BROOM] Cancelled {enemyHealth.gameObject.name} hit attack");
                }

                EnemyAI_AStar zombieAI = hit.GetComponent<EnemyAI_AStar>();
                if (zombieAI != null && zombieAI.currentState == EnemyAI_AStar.State.RotatingToImpact)
                {
                    zombieAI.CancelRotationToImpact();
                    Debug.Log($"[BROOM] Cancelled {enemyHealth.gameObject.name} rotation to impact");
                }

                if (audioSource != null && stats.broomHitSound != null)
                {
                    audioSource.PlayOneShot(stats.broomHitSound);
                }

                EnemyAI_AStar zombieAI_AStar_temp = hit.GetComponent<EnemyAI_AStar>();
                if (zombieAI_AStar_temp != null)
                {
                    zombieAI_AStar_temp.enabled = false;
                }

                BlinderWanderBehavior wanderBehavior = hit.GetComponent<BlinderWanderBehavior>();
                if (wanderBehavior != null)
                {
                    wanderBehavior.StopWandering();
                }

                MeleeAudioManager.TriggerMeleeHit(hit.transform.position);
                StartCoroutine(KnockdownTarget(hit.gameObject, knockbackDir));
            }

            SwarmController_AStar swarmAStar = hit.GetComponent<SwarmController_AStar>();
            if (swarmAStar != null)
            {
                hitSomething = true;
                swarmAStar.TakeDamage(swarmAStar.stats.broomDamageTaken);  // <-- ici
                Debug.Log(gameObject.name + " BROOM hit swarm (A*) for " + swarmAStar.stats.broomDamageTaken + " damage!");
            }
            else
            {
                SwarmController_AStar swarm = hit.GetComponent<SwarmController_AStar>();
                if (swarm != null)
                {
                    hitSomething = true;
                    swarm.TakeDamage(swarm.stats.broomDamageTaken);
                    Debug.Log(gameObject.name + " BROOM hit swarm for " + swarm.stats.broomDamageTaken + " damage!");
                }
            }


        }

        // JOUEURS (multi) - meme cone que les zombies, knockback separe (equilibrage independant)
        Collider[] humanHits = Physics.OverlapSphere(
            transform.position + Vector3.up * 1f,
            stats.broomRange,
            LayerMask.GetMask("Human")
        );

        foreach (Collider hit in humanHits)
        {
            if (hit.gameObject == gameObject) continue;

            PlayerPhysicsMovement targetMovement = hit.GetComponent<PlayerPhysicsMovement>();
            if (targetMovement == null) continue;

            PlayerHealth targetHealth = hit.GetComponent<PlayerHealth>();
            if (targetHealth != null && targetHealth.IsDead()) continue;

            Vector3 dirToTarget = (hit.transform.position - transform.position).normalized;
            dirToTarget.y = 0f;

            if (Vector3.Angle(transform.forward, dirToTarget) > stats.broomConeAngle / 2f)
                continue;

            Vector3 rayOriginHuman = transform.position + Vector3.up * 0.5f;
            Vector3 targetPointHuman = hit.bounds.center;
            float distanceHuman = Vector3.Distance(rayOriginHuman, targetPointHuman);

            if (Physics.Raycast(rayOriginHuman, (targetPointHuman - rayOriginHuman).normalized, distanceHuman, LayerMask.GetMask("Obstacle")))
                continue;

            // Joueur touche = le membre "victime" du couple grabbeur+grabbe : on libere,
            // et le zombie recoit le meme traitement "coup de balai" que s'il avait ete
            // touche directement (le collider vise ici est celui du joueur, pas du zombie,
            // donc on ne peut pas laisser tomber dans le traitement normal comme pour l'autre cas).
            if (targetMovement.grabState == PlayerPhysicsMovement.GrabState.Grabbed)
            {
                GrabAttack[] allGrabs = FindObjectsByType<GrabAttack>(FindObjectsSortMode.None);
                foreach (GrabAttack g in allGrabs)
                {
                    if (g.IsHolding(targetMovement))
                    {
                        EnemyHealth grabberHealth = g.GetComponent<EnemyHealth>();
                        Vector3 awayFromPlayer = (g.transform.position - hit.transform.position).normalized;
                        awayFromPlayer.y = 0f;

                        g.ReleaseByAlly();

                        if (grabberHealth != null)
                            ApplyBroomKnockdown(grabberHealth, awayFromPlayer);

                        break;
                    }
                }

                if (audioSource != null && stats.broomHitSound != null)
                    audioSource.PlayOneShot(stats.broomHitSound);

                hitSomething = true;
                continue;
            }

            // Logique jeu de combat : le premier coup qui touche gagne, celui de la victime
            // est annule (c'est le timing de l'animation event qui departage, pas l'input).
            BroomAttackSystem targetBroom = hit.GetComponent<BroomAttackSystem>();
            if (targetBroom != null)
                targetBroom.CancelAttackFromHit();

            targetMovement.ApplyKnockback(dirToTarget * stats.broomPlayerKnockbackForce, stats.broomPlayerStunDuration);

            if (broomImpactEffects != null && broomImpactEffects.Length > 0)
            {
                int randomIndex = Random.Range(0, broomImpactEffects.Length);
                Instantiate(broomImpactEffects[randomIndex], hit.bounds.center, Quaternion.identity);
            }

            if (audioSource != null && stats.broomHitSound != null)
                audioSource.PlayOneShot(stats.broomHitSound);

            // Meme placeholder feedback que la bousculade (TryShove), en attendant une vraie anim d'impact.
            PlayerDetectionFeedback targetFeedback = hit.GetComponent<PlayerDetectionFeedback>();
            if (targetFeedback != null)
                targetFeedback.OnImpactPlaceholder();

            hitSomething = true;
        }

        // BLINDERS - seulement si le broom a touche quelque chose
        if (hitSomething)
        {
            ChargeAttack[] allBlinders = FindObjectsOfType<ChargeAttack>();
            foreach (ChargeAttack blinder in allBlinders)
            {
                if (blinder.stats != null)
                {
                    float distanceToPlayer = Vector3.Distance(blinder.transform.position, transform.position);
                    if (distanceToPlayer <= blinder.stats.audioDetectionRange)
                        blinder.OnDirectHit(transform.position);
                }
            }
        }

        // BOMBES
        Collider[] bombHits = Physics.OverlapSphere(
            transform.position + Vector3.up * 1f,
            stats.broomBombRange,
            LayerMask.GetMask("Bomb")
        );

        foreach (Collider hit in bombHits)
        {
            BombProjectile bomb = hit.GetComponent<BombProjectile>();
            if (bomb == null) continue;

            Vector3 directionToBomb = (hit.transform.position - transform.position).normalized;
            directionToBomb.y = 0f;
            float angleToBomb = Vector3.Angle(transform.forward, directionToBomb);
            if (angleToBomb > stats.broomBombConeAngle / 2f) continue;

            Vector3 kickDir = (hit.transform.position - transform.position).normalized;
            bomb.KickBack(kickDir, stats.broomKnockbackForce);
            hitSomething = true;
        }

        // CORPSES
        Collider[] corpseHits = Physics.OverlapSphere(
            transform.position + Vector3.up * 0.3f,
            stats.broomRange + 0.5f,
            LayerMask.GetMask("Corpse")
        );

        bool corpseHitSoundPlayed = false;

        foreach (Collider hit in corpseHits)
        {
            Vector3 dir = (hit.transform.position - transform.position).normalized;
            dir.y = 0f;
            float angle = Vector3.Angle(transform.forward, dir);
            if (angle > stats.broomConeAngle / 2f) continue;

            // CAS 1 : corpse scene/tuto avec CorpseRagdoll
            CorpseRagdoll corpseRagdoll = hit.GetComponentInParent<CorpseRagdoll>();
            if (corpseRagdoll != null)
            {
                corpseRagdoll.Launch(dir * stats.broomCorpseForce);
                hitSomething = true;
                if (!corpseHitSoundPlayed && audioSource != null && stats.broomCorpseSound != null)
                {
                    audioSource.PlayOneShot(stats.broomCorpseSound);
                    corpseHitSoundPlayed = true;
                }
                Debug.Log($"[BROOM] CorpseRagdoll {hit.name} launched");
                continue;
            }

            // CAS 2 : ennemi mort avec DeadBodyPhysics
            DeadBodyPhysics deadBody = hit.GetComponentInParent<DeadBodyPhysics>();
            if (deadBody != null)
            {
                RagdollDeathEffect ragdoll = deadBody.GetComponent<RagdollDeathEffect>();
                if (ragdoll != null && ragdoll.hipsRb != null)
                    ragdoll.hipsRb.AddForce(dir * stats.broomCorpseForce, ForceMode.Impulse);
                hitSomething = true;
                if (!corpseHitSoundPlayed && audioSource != null && stats.broomCorpseSound != null)
                {
                    audioSource.PlayOneShot(stats.broomCorpseSound);
                    corpseHitSoundPlayed = true;
                }
                Debug.Log($"[BROOM] DeadBody {hit.name} launched");
                continue;
            }
        }
        // PROPS
        Collider[] propHits = Physics.OverlapSphere(
            transform.position + Vector3.up * 1f,
            stats.broomRange,
            LayerMask.GetMask("Prop")
        );

        // Un prop compose (Rigidbody + PhysicsProp sur le parent, colliders sur les enfants) peut etre
        // touche par plusieurs colliders : une seule poussee, au point touche le plus proche du balai
        Vector3 broomOrigin = transform.position + Vector3.up * 1f;
        Dictionary<PhysicsProp, Vector3> propHitPoints = new Dictionary<PhysicsProp, Vector3>();

        foreach (Collider hit in propHits)
        {
            Vector3 dir = (hit.transform.position - transform.position).normalized;
            dir.y = 0f;
            float angle = Vector3.Angle(transform.forward, dir);
            if (angle > stats.broomConeAngle / 2f) continue;

            PhysicsProp prop = hit.GetComponentInParent<PhysicsProp>();
            if (prop == null) continue;

            Vector3 point = hit.ClosestPoint(broomOrigin);
            if (!propHitPoints.TryGetValue(prop, out Vector3 best) ||
                (point - broomOrigin).sqrMagnitude < (best - broomOrigin).sqrMagnitude)
                propHitPoints[prop] = point;
        }

        foreach (KeyValuePair<PhysicsProp, Vector3> entry in propHitPoints)
        {
            entry.Key.ReceiveImpact(transform.position, stats.broomKnockbackForce, ImpactSource.Broom, entry.Value);
            if (entry.Key.HasBroomHitSound)
                hitSomething = true;
        }

        // AUDIO MISS : rien de touche (un prop ne compte que s'il a son propre son d'impact)
        if (!hitSomething && audioSource != null && stats.broomSound != null)
            audioSource.PlayOneShot(stats.broomSound);
    }
    // Meme knockback + cooldown qu'un coup de balai normal sur un zombie (extrait de
    // OnBroomHit), pour le cas ou le collider touche par le balai est celui du joueur
    // grabbe et pas celui du zombie (donc pas de fallthrough possible dans le traitement
    // normal de la boucle zombies).
    void ApplyBroomKnockdown(EnemyHealth enemyHealth, Vector3 knockbackDir)
    {
        Rigidbody targetRb = enemyHealth.GetComponent<Rigidbody>();
        if (targetRb != null)
        {
            float knockbackMult = ModifierApplier.Instance != null ? ModifierApplier.Instance.broomKnockbackMultiplier : 1f;
            targetRb.AddForce(knockbackDir * stats.broomKnockbackForce * knockbackMult, ForceMode.VelocityChange);
            enemyHealth.SetKnockbackState(0.8f);
        }

        StartCoroutine(KnockdownTarget(enemyHealth.gameObject, knockbackDir));
    }

    IEnumerator KnockdownTarget(GameObject target, Vector3 knockbackDirection)
    {
        EnemyAI_AStar zombieAI_AStar = target.GetComponent<EnemyAI_AStar>();
        bool shouldDisableAI = zombieAI_AStar != null
            && !zombieAI_AStar.isInPitMode
            && !zombieAI_AStar.isOnRotatingPlatform;

        // Coups enchaines : la minuterie d'un coup precedent ne doit pas rallumer l'IA
        // (et lancer la rotation vers l'impact) pendant le recul du coup suivant.
        int token = zombieAI_AStar != null ? ++zombieAI_AStar.broomKnockdownToken : 0;

        if (shouldDisableAI)
        {
            Pathfinding.AIPath aiPath = target.GetComponent<Pathfinding.AIPath>();
            if (aiPath != null)
            {
                aiPath.enabled = false;
            }
            zombieAI_AStar.enabled = false;
        }

        yield return new WaitForSeconds(2f);

        if (zombieAI_AStar != null && zombieAI_AStar.broomKnockdownToken != token)
            yield break;

        EnemyAI_AStar zombieForRotation = target.GetComponent<EnemyAI_AStar>();
        EnemyHealth healthForRotation = target.GetComponent<EnemyHealth>();

        if (zombieForRotation != null && healthForRotation != null && !healthForRotation.IsDead())
        {
            if (healthForRotation.stats != null && !zombieForRotation.isOnRotatingPlatform)
            {
                Vector3 impactDirection = -knockbackDirection;
                zombieForRotation.StartRotationToImpact(impactDirection, healthForRotation.stats.rotationToImpactDuration, transform);
                Debug.Log($"[BROOM] Started rotation to impact for {target.name}");
            }
        }

        if (zombieAI_AStar != null && target != null)
        {
            if (zombieAI_AStar.isInPitMode)
            {
                zombieAI_AStar.enabled = true;
            }
            else if (zombieAI_AStar.isOnRotatingPlatform)
            {
                zombieAI_AStar.enabled = true;
            }
            else
            {
                Pathfinding.AIPath aiPath = target.GetComponent<Pathfinding.AIPath>();
                if (aiPath != null)
                    aiPath.enabled = true;
                zombieAI_AStar.enabled = true;
            }

            zombieAI_AStar.lastPathDestination = Vector3.positiveInfinity;

            if (zombieAI_AStar.isOnIslandPlatform && zombieAI_AStar.currentState != EnemyAI_AStar.State.RotatingToImpact)
            {
                zombieAI_AStar.currentState = EnemyAI_AStar.State.OnIslandPlatform;
                zombieAI_AStar.DetectHumans();
            }
        }
    }

    public void OnGrabStart()
    {
        isGrabbed = true;

        if (isAttacking)
        {
            // Seulement la coroutine du coup : StopAllCoroutines tuait aussi les KnockdownTarget
            // en cours, laissant le zombie frappe avec son IA desactivee pour toujours.
            if (broomAttackRoutine != null)
                StopCoroutine(broomAttackRoutine);
            broomAttackRoutine = null;
            isAttacking = false;
            if (animator != null)
                animator.SetLayerWeight(UpperBodyLayer, 0f);
            Debug.Log("BroomAttack: CANCELLED by grab");
        }
    }

    public void OnGrabEnd()
    {
        isGrabbed = false;
        Debug.Log("BroomAttack: Player released, isGrabbed now FALSE");
    }

    // Multi : appele quand un autre joueur nous touche au balai. Annule seulement le coup
    // de balai en cours (la bousculade n'a pas de windup, rien a annuler).
    public void CancelAttackFromHit()
    {
        if (broomAttackRoutine == null) return;

        StopCoroutine(broomAttackRoutine);
        broomAttackRoutine = null;
        isAttacking = false;
        if (animator != null)
            animator.SetLayerWeight(UpperBodyLayer, 0f);
        Debug.Log("BroomAttack: CANCELLED by player hit");
    }

    public bool IsAttacking() => isAttacking;
}