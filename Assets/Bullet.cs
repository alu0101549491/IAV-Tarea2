using UnityEngine;

public class Bullet : MonoBehaviour
{
    public float lifeTime = 4.0f;
    public float damage = 25.0f;
    public bool canDamageNPC = false;

    void Start()
    {
        Destroy(gameObject, lifeTime);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (canDamageNPC)
        {
            AIController ai = collision.gameObject.GetComponentInParent<AIController>();
            if (ai != null)
            {
                ai.TakeDamage(damage);
                Debug.Log($"[Bullet] Impacto al NPC. Vida restante: {ai.currentHealth}");
            }
        }

        Destroy(gameObject);
    }
}
