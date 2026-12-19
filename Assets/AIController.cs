using UnityEngine;
using UnityEngine.AI;

public class AIController : MonoBehaviour
{
    [Header("Referencias")]
    public Transform player;
    public GameObject bulletPrefab;
    public Transform firePoint;

    [Header("Movimiento")]
    public float patrolSpeed = 1.8f;
    public float speed = 3.5f;
    public float rotationSpeed = 4.0f;
    public float obstacleCheckDistance = 2.8f;
    public float obstacleRadius = 0.55f;

    [Header("Percepción y combate")]
    public float visDist = 20.0f;
    public float visAngle = 45.0f;
    public float shootDist = 8.0f;
    public float eyeHeight = 1.2f;
    public bool useLineOfSightRaycast = true;
    public float fireRate = 1.0f;
    public float bulletSpeed = 20.0f;

    [Header("Wander (Patrol)")]
    public float wanderRadius = 4.0f;
    public float wanderDistance = 6.0f;
    public float wanderJitter = 1.0f;
    public float patrolBounds = 15.0f;

    [Header("Hide / CleverHide")]
    public string hideTag = "hide";
    public Transform[] hidingSpots;
    public float hideClearance = 2.0f;
    public float hideStopDistance = 1.0f;
    public float hideFallbackDistance = 10.0f;

    [Header("Vida")]
    public float maxHealth = 100.0f;
    public float currentHealth = 100.0f;
    public float lowHealthThreshold = 30.0f;
    public float recoverHealthThreshold = 80.0f;
    public float healthRegenRate = 10.0f;

    private Animator anim;
    private NavMeshAgent agent;
    private Vector3 startPosition;
    private Vector3 wanderTarget = Vector3.forward;
    private Vector3 lastPlayerPosition;
    private Vector3 playerVelocity;
    private bool warnedNoHideSpots;

    public Transform GetPlayer()
    {
        return player;
    }

    void Start()
    {
        anim = GetComponent<Animator>();
        agent = GetComponent<NavMeshAgent>();
        startPosition = transform.position;

        currentHealth = Mathf.Clamp(currentHealth, 0.0f, maxHealth);

        if (player != null)
        {
            lastPlayerPosition = player.position;
        }

        if (agent != null)
        {
            agent.speed = speed;
        }

        if ((hidingSpots == null || hidingSpots.Length == 0) && !string.IsNullOrEmpty(hideTag))
        {
            try
            {
                GameObject[] taggedSpots = GameObject.FindGameObjectsWithTag(hideTag);
                if (taggedSpots.Length > 0)
                {
                    hidingSpots = new Transform[taggedSpots.Length];
                    for (int i = 0; i < taggedSpots.Length; i++)
                    {
                        hidingSpots[i] = taggedSpots[i].transform;
                    }
                }
            }
            catch (UnityException)
            {
                // El tag aún no está definido en el Tag Manager; se usará el fallback.
            }
        }
    }

    void Update()
    {
        if (player == null)
        {
            return;
        }

        UpdatePlayerVelocity();

        if (anim != null)
        {
            anim.SetFloat("distance", FlatDistance(transform.position, player.position));
            anim.SetBool("canSeePlayer", CanSeePlayer());
            anim.SetFloat("health", currentHealth);
        }
    }

    private void UpdatePlayerVelocity()
    {
        if (Time.deltaTime > Mathf.Epsilon)
        {
            playerVelocity = (player.position - lastPlayerPosition) / Time.deltaTime;
        }
        lastPlayerPosition = player.position;
    }

    // --- Comportamientos autónomos llamados por los estados del Animator ---

    public void Seek(Vector3 location)
    {
        Seek(location, speed);
    }

    public void Seek(Vector3 location, float moveSpeed)
    {
        Vector3 flatTarget = new Vector3(location.x, transform.position.y, location.z);

        if (HasActiveNavMeshAgent())
        {
            agent.isStopped = false;
            agent.speed = moveSpeed;
            agent.SetDestination(flatTarget);
            return;
        }

        Vector3 direction = flatTarget - transform.position;
        if (direction.sqrMagnitude > 0.001f)
        {
            Vector3 desiredDir = direction.normalized;
            Vector3 steeredDir = GetObstacleAvoidanceDirection(desiredDir, flatTarget);

            FacePosition(transform.position + steeredDir);

            float moveStep = moveSpeed * Time.deltaTime;
            Vector3 moveDir = transform.forward;
            moveDir.y = 0.0f;
            moveDir.Normalize();

            if (IsPathBlocked(moveDir, moveStep + 0.1f, out RaycastHit blockHit))
            {
                Vector3 slideDir = Vector3.ProjectOnPlane(moveDir, blockHit.normal);
                slideDir.y = 0.0f;
                if (slideDir.sqrMagnitude > 0.001f)
                {
                    slideDir.Normalize();
                    if (!IsPathBlocked(slideDir, moveStep + 0.05f, out _))
                    {
                        transform.position += slideDir * moveStep;
                    }
                }
            }
            else
            {
                transform.position += moveDir * moveStep;
            }
        }
    }

    private Vector3 GetObstacleAvoidanceDirection(Vector3 desiredDir, Vector3 targetPos)
    {
        if (!IsPathBlocked(desiredDir, obstacleCheckDistance, out RaycastHit hit))
        {
            return desiredDir;
        }

        Vector3 normal = hit.normal;
        normal.y = 0.0f;
        if (normal.sqrMagnitude < 0.001f)
        {
            return desiredDir;
        }
        normal.Normalize();

        Vector3 tangentRight = new Vector3(-normal.z, 0.0f, normal.x);
        Vector3 tangentLeft = -tangentRight;

        // Elegir el lado que mejor rodee el obstáculo hacia el objetivo
        Vector3 leftPoint = hit.point + tangentLeft * 2.0f;
        Vector3 rightPoint = hit.point + tangentRight * 2.0f;
        bool leftFree = !IsPathBlocked(tangentLeft, obstacleCheckDistance * 0.7f, out _);
        bool rightFree = !IsPathBlocked(tangentRight, obstacleCheckDistance * 0.7f, out _);

        Vector3 chosenTangent;
        if (leftFree && !rightFree)
        {
            chosenTangent = tangentLeft;
        }
        else if (rightFree && !leftFree)
        {
            chosenTangent = tangentRight;
        }
        else
        {
            chosenTangent = FlatDistance(leftPoint, targetPos) <= FlatDistance(rightPoint, targetPos)
                ? tangentLeft
                : tangentRight;
        }

        return (desiredDir * 0.25f + chosenTangent * 0.75f).normalized;
    }

    private bool IsPathBlocked(Vector3 dir, float distance, out RaycastHit closestHit)
    {
        closestHit = default;
        Vector3 origin = transform.position + Vector3.up * 1.0f;
        RaycastHit[] hits = Physics.SphereCastAll(origin, obstacleRadius, dir, distance);
        float minDist = Mathf.Infinity;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].transform;
            if (hits[i].collider.isTrigger)
            {
                continue;
            }
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
            {
                continue;
            }
            if (player != null && (hitTransform == player || hitTransform.IsChildOf(player)))
            {
                continue;
            }

            if (hits[i].distance < minDist)
            {
                minDist = hits[i].distance;
                closestHit = hits[i];
                found = true;
            }
        }

        return found;
    }

    public void Pursue()
    {
        if (player == null)
        {
            return;
        }

        Vector3 targetDir = player.position - transform.position;
        float relativeHeading = Vector3.Angle(transform.forward, player.forward);
        float toTarget = Vector3.Angle(transform.forward, targetDir);
        float playerSpeed = playerVelocity.magnitude;

        if ((toTarget > 90.0f && relativeHeading < 20.0f) || playerSpeed < 0.01f)
        {
            Seek(player.position, speed);
            return;
        }

        float lookAhead = targetDir.magnitude / (speed + playerSpeed);
        Vector3 predictedPosition = player.position + playerVelocity * lookAhead;
        Seek(predictedPosition, speed);
    }

    public void Wander()
    {
        if (FlatDistance(transform.position, startPosition) > patrolBounds)
        {
            Seek(startPosition, patrolSpeed);
            return;
        }

        float jitterThisFrame = wanderJitter * Time.deltaTime * 10.0f;
        wanderTarget += new Vector3(
            Random.Range(-1.0f, 1.0f) * jitterThisFrame,
            0.0f,
            Random.Range(-1.0f, 1.0f) * jitterThisFrame
        );
        if (wanderTarget.sqrMagnitude < 0.001f)
        {
            wanderTarget = Vector3.forward;
        }
        wanderTarget.Normalize();
        wanderTarget *= wanderRadius;

        Vector3 targetLocal = wanderTarget + new Vector3(0.0f, 0.0f, wanderDistance);
        Vector3 targetWorld = transform.TransformPoint(targetLocal);

        Seek(targetWorld, patrolSpeed);
    }

    public void CleverHide()
    {
        if (player == null)
        {
            return;
        }

        if (hidingSpots == null || hidingSpots.Length == 0)
        {
            if (!warnedNoHideSpots)
            {
                Debug.LogWarning($"[AIController] No se encontraron escondites con el tag '{hideTag}' ni en hidingSpots. Huyendo del jugador como alternativa.");
                warnedNoHideSpots = true;
            }

            Vector3 fleeDirection = transform.position - player.position;
            fleeDirection.y = 0.0f;
            if (fleeDirection.sqrMagnitude < 0.001f)
            {
                fleeDirection = -transform.forward;
            }

            Vector3 fallbackPos = transform.position + fleeDirection.normalized * hideFallbackDistance;
            Seek(fallbackPos, speed);
            return;
        }

        float closestDist = Mathf.Infinity;
        Vector3 chosenSpot = transform.position;
        Vector3 chosenDir = Vector3.zero;
        Transform chosenObject = null;

        for (int i = 0; i < hidingSpots.Length; i++)
        {
            Transform spot = hidingSpots[i];
            if (spot == null)
            {
                continue;
            }

            Vector3 hideDir = spot.position - player.position;
            hideDir.y = 0.0f;
            if (hideDir.sqrMagnitude < 0.001f)
            {
                continue;
            }

            Vector3 hidePos = spot.position + hideDir.normalized * hideClearance;
            float dist = FlatDistance(transform.position, hidePos);
            if (dist < closestDist)
            {
                closestDist = dist;
                chosenSpot = hidePos;
                chosenDir = hideDir.normalized;
                chosenObject = spot;
            }
        }

        if (chosenObject == null)
        {
            return;
        }

        Collider hideCollider = chosenObject.GetComponent<Collider>();
        if (hideCollider != null)
        {
            float rayDistance = hideClearance + 20.0f;
            Ray backRay = new Ray(chosenObject.position + chosenDir * rayDistance, -chosenDir);
            if (hideCollider.Raycast(backRay, out RaycastHit info, rayDistance * 2.0f))
            {
                chosenSpot = info.point + chosenDir * hideClearance;
            }
        }

        if (FlatDistance(transform.position, chosenSpot) <= hideStopDistance)
        {
            StopMovement();
        }
        else
        {
            Seek(chosenSpot, speed);
        }
    }

    public void RegenerateHealth()
    {
        currentHealth = Mathf.Min(maxHealth, currentHealth + healthRegenRate * Time.deltaTime);
    }

    // --- Combate y percepción ---

    public void StartFiring()
    {
        CancelInvoke(nameof(Fire));
        float interval = fireRate > 0.0f ? 1.0f / fireRate : 1.0f;
        InvokeRepeating(nameof(Fire), 0.2f, interval);
    }

    public void StopFiring()
    {
        CancelInvoke(nameof(Fire));
    }

    private void Fire()
    {
        if (player == null)
        {
            return;
        }

        if (bulletPrefab == null)
        {
            Debug.Log("[AIController] Disparando al jugador.");
            return;
        }

        Vector3 spawnPos = firePoint != null
            ? firePoint.position
            : transform.position + Vector3.up * eyeHeight + transform.forward * 0.8f;

        Vector3 targetPos = GetPlayerAimPoint();
        Vector3 shootDir = (targetPos - spawnPos).normalized;
        GameObject bullet = Instantiate(bulletPrefab, spawnPos, Quaternion.LookRotation(shootDir));

        Collider bulletCol = bullet.GetComponent<Collider>();
        Collider selfCol = GetComponent<Collider>();
        if (bulletCol != null && selfCol != null)
        {
            Physics.IgnoreCollision(bulletCol, selfCol);
        }

        Bullet bulletScript = bullet.GetComponent<Bullet>();
        if (bulletScript != null)
        {
            bulletScript.canDamageNPC = false;
        }

        Rigidbody rb = bullet.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = shootDir * bulletSpeed;
        }
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0.0f)
        {
            return;
        }

        currentHealth = Mathf.Max(0.0f, currentHealth - amount);
    }

    public bool CanSeePlayer()
    {
        if (player == null)
        {
            return false;
        }

        Vector3 direction = player.position - transform.position;
        Vector3 flatDirection = new Vector3(direction.x, 0.0f, direction.z);
        float angle = Vector3.Angle(flatDirection, transform.forward);

        if (flatDirection.magnitude >= visDist || angle >= visAngle)
        {
            return false;
        }

        if (!useLineOfSightRaycast)
        {
            return true;
        }

        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 target = GetPlayerAimPoint();
        Vector3 rayDir = target - origin;
        float rayDist = rayDir.magnitude;

        if (rayDist < 0.001f)
        {
            return true;
        }

        RaycastHit[] hits = Physics.RaycastAll(origin, rayDir / rayDist, Mathf.Min(rayDist + 0.5f, visDist));
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
            {
                continue;
            }

            return hitTransform == player || hitTransform.IsChildOf(player);
        }

        return false;
    }

    public void FacePlayer()
    {
        if (player != null)
        {
            FacePosition(player.position);
        }
    }

    private Vector3 GetPlayerAimPoint()
    {
        Collider playerCollider = player.GetComponent<Collider>();
        if (playerCollider != null)
        {
            return playerCollider.bounds.center;
        }

        return player.position;
    }

    // --- Utilidades ---

    private void FacePosition(Vector3 target)
    {
        Vector3 direction = target - transform.position;
        direction.y = 0.0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(direction),
                Time.deltaTime * rotationSpeed
            );
        }
    }

    private float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private bool HasActiveNavMeshAgent()
    {
        return agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
    }

    public void StopMovement()
    {
        if (HasActiveNavMeshAgent())
        {
            agent.isStopped = true;
        }
    }

    public void ResumeMovement()
    {
        if (HasActiveNavMeshAgent())
        {
            agent.isStopped = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, visDist);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, shootDist);

        Vector3 leftBoundary = Quaternion.Euler(0.0f, -visAngle, 0.0f) * transform.forward * visDist;
        Vector3 rightBoundary = Quaternion.Euler(0.0f, visAngle, 0.0f) * transform.forward * visDist;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, transform.position + leftBoundary);
        Gizmos.DrawLine(transform.position, transform.position + rightBoundary);
    }
}
