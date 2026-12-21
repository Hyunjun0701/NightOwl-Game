using UnityEngine;

public class Bullet : MonoBehaviour
{
    private Transform target;

    [SerializeField] int attackPower;
    [SerializeField] float speed = 70f;
    [SerializeField] GameObject impactEffect;
    public void Seek (Transform _target)
    {
        target = _target;
    }

    void Update()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 dir = target.position - transform.position;
        float distanceThisFrame = speed * Time.deltaTime;

        if(dir.magnitude <= distanceThisFrame)
        {
            HitTarget();
            return;
        }

        transform.Translate(dir.normalized * distanceThisFrame, Space.World);
    }

    void HitTarget()
    {
        Enemy parentTarget = target.GetComponentInParent<Enemy>();
        if (parentTarget != null)
            parentTarget.HitBullet(attackPower, gameObject);

        if (impactEffect != null)
        {
            GameObject effectIns = Instantiate(impactEffect, transform.position, transform.rotation);
            Destroy(effectIns, 2f);
        }

        Destroy(gameObject);
    }
}


