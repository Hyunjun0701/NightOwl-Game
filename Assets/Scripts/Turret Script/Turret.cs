using UnityEngine;

public class Turret : MonoBehaviour
{

    [SerializeField] float rotationSpeed; // 회전 스피드

    [SerializeField] float range = 15f;
    [SerializeField] Transform target; // 포탑이 지정할 타겟의 트랜스폼.
    [SerializeField] Transform partToRotate;

    [SerializeField] AudioSource turretSource;
    [SerializeField] AudioClip fireClip;

    [Header ("Attributes")]
    [SerializeField] float fireRate = 1f;
    private float fireCountDown = 0f;

    [SerializeField] GameObject bulletPre;
    [SerializeField] Transform firePoint;

    [SerializeField] HpManager turretHp;

    FollowTarget[] enemyObj;

    bool isDead = false;
    private void Awake()
    {
        enemyObj = FindObjectsByType<FollowTarget>();
        foreach (FollowTarget obj in enemyObj)
        {
            obj.AddTurretTarger(gameObject);
        }

    }
    private void Start()
    {
        InvokeRepeating("UpdateTarget", 0f, 0.5f); 
    }

    public Transform TransToEnemy()
    {
        return transform;
    }

    void UpdateTarget()
    {
        float shortestDistance = Mathf.Infinity;
        Transform nearestEnemy = null;

        Enemy[] enemies = FindObjectsByType<Enemy>();
        foreach (Enemy enemy in enemies)
        {
            if (enemy == null || enemy.isDead)
                continue;

            float distanceToEnemy = Vector3.Distance(transform.position, enemy.transform.position);
            if (distanceToEnemy < shortestDistance)
            {
                shortestDistance = distanceToEnemy;
                nearestEnemy = enemy.transform;
            }
        }

        if (nearestEnemy != null && shortestDistance <= range)
        {
            target = nearestEnemy;
        }
        else
        {
            target = null;
        }
    }

    private void Update()
    {
        if (turretHp != null && turretHp.hp <= 0  && !isDead)
        {
            DeadTurret();
        }

        if (target == null)
            return;      

        Vector3 dir = target.position - transform.position;
        Quaternion lookRotation = Quaternion.LookRotation(dir);
        Vector3 rotation = Quaternion.Lerp(partToRotate.rotation, lookRotation, Time.deltaTime * rotationSpeed).eulerAngles;
        partToRotate.rotation = Quaternion.Euler(0f, rotation.y, 0f);

        if(fireCountDown <= 0f)
        {
            Shoot();
            fireCountDown = 1f / fireRate;
        }

        fireCountDown -= Time.deltaTime;
    }

    void DeadTurret()
    {
        isDead = true;
        enemyObj = FindObjectsByType<FollowTarget>();
        foreach (FollowTarget enemy in enemyObj)
        {
            Debug.Log("포탑죽음");
            enemy.RemoveTurretTarger(gameObject);
        }
        Destroy(gameObject);
    }
    void Shoot()
    {
        if (bulletPre == null || firePoint == null || target == null)
            return;

        GameObject bulletGo = (GameObject)Instantiate(bulletPre, firePoint.position, firePoint.rotation);
        Bullet bullet = bulletGo.GetComponent<Bullet>();

        if (bullet != null)
        {
            PlaySE(fireClip);
            bullet.Seek(target);
        }
    }


    void PlaySE(AudioClip clip)
    {
        if (turretSource == null || clip == null)
            return;

        turretSource.clip = clip;
        turretSource.Play();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, range);    
    }

}
