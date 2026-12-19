using UnityEngine;

public class PlayerShooter : MonoBehaviour
{
    public GameObject bulletPrefab;
    public float bulletSpeed = 35.0f;
    public float bulletDamage = 25.0f;
    public float spawnDistance = 1.2f;

    private Camera playerCamera;
    private Collider playerCollider;

    void Start()
    {
        playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }
        playerCollider = GetComponent<Collider>();
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Shoot();
        }
    }

    private void Shoot()
    {
        if (bulletPrefab == null)
        {
            Debug.LogWarning("[PlayerShooter] No hay bulletPrefab asignado.");
            return;
        }

        Transform aimTransform = playerCamera != null ? playerCamera.transform : transform;
        Vector3 spawnPos = aimTransform.position + aimTransform.forward * spawnDistance;
        Vector3 shootDir = aimTransform.forward;

        GameObject bulletObj = Instantiate(bulletPrefab, spawnPos, Quaternion.LookRotation(shootDir));

        Collider bulletCol = bulletObj.GetComponent<Collider>();
        if (bulletCol != null && playerCollider != null)
        {
            Physics.IgnoreCollision(bulletCol, playerCollider);
        }

        Bullet bullet = bulletObj.GetComponent<Bullet>();
        if (bullet != null)
        {
            bullet.damage = bulletDamage;
            bullet.canDamageNPC = true;
        }

        Rigidbody rb = bulletObj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = shootDir * bulletSpeed;
        }
    }
}
