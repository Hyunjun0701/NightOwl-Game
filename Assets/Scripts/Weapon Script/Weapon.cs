using UnityEngine;

public class Weapon : MonoBehaviour
{
    [SerializeField] Transform cameraTransform; // 플레이어와 총의 로테이션을 같게 하기 위함.
    public GameObject grenadesPre;
    [SerializeField] CrossHairUI crossHair;
    [SerializeField] ParticleSystem MuzzleParticle;
    public Animator anim; 
    
    [SerializeField] WeaponManager weaponManager;

    public enum Type
    {
        Range,
        Grenade,
    }
    
    public enum RangeType
    {
        no,

        Pistol,
        Rifle,
        Shotgun,
    }

    public int maxAmmo; // 맥스 탄알 갯수
    public int curAmmo; // 지금 탄알 갯수
    public float range; // 총 사정거리
    public Transform grenadeTarget;

    public Type type;
    public RangeType rangeType;
    public int damage;
    public float rate;

    public bool throwGrenade; // 수류탄 던지고 있냐 없냐

    private RaycastHit hitInfo; //총알 충돌 정보
    [SerializeField] Camera mainCam; // 총알 생성을 위해 필요한 컴포넌트
    [SerializeField] GameObject hitEffectPrefab; //  피격 이펙트
    [SerializeField] AudioClip fireSound; // 발사 사운드
    private AudioSource audioSource; // 총에 필요한 사운드(발사 사운드 등)
    Player owner;

    [SerializeField] public Vector3 fineSightOriginPos;
    private void Start()
    {
        anim = GetComponent<Animator>();
        crossHair = FindAnyObjectByType<CrossHairUI>();
        audioSource = GetComponent<AudioSource>();
        owner = GetComponentInParent<Player>();
    }

    public bool Use()
    {
        if (curAmmo <= 0 && type == Type.Range)
        {
            Debug.Log($"총알이 없습니다!");
            return false;
        }
        else if (type == Type.Grenade)
        {
            throwGrenade = true;
            return Grenade();
        }

        else if (type == Type.Range && curAmmo > 0)
        {
            curAmmo--;
            Hit();
            return true;
        }

        return false;
    }

    bool Grenade() // 수류탄 던지기
    {
        if (mainCam == null || grenadesPre == null || grenadeTarget == null)
        {
            throwGrenade = false;
            return false;
        }

        Ray ray = mainCam.ScreenPointToRay(Input.mousePosition);
        RaycastHit rayHit;
        if (Physics.Raycast(ray, out rayHit, 500))
        {
            Vector3 nextDir = rayHit.point - transform.position;
            nextDir.y = 10;
            GameObject instantGrenade = Instantiate(grenadesPre, grenadeTarget.position, grenadeTarget.rotation);
            Rigidbody rigidGrenade = instantGrenade.GetComponent<Rigidbody>();
            rigidGrenade.AddForce(nextDir, ForceMode.Impulse);
            rigidGrenade.AddTorque(Vector3.back * 25, ForceMode.Impulse);

            throwGrenade = false;
            GrenadeOut();


            if (owner != null && owner.Grenades > 1 && owner.equipWeapon != null && owner.equipWeapon.type == Type.Grenade)
            {
                Debug.Log("수류탄 재장착");
                Invoke("GrenadeActive", rate);
            }

            return true;
        }

        throwGrenade = false;
        return false;
    }

    void GrenadeOut()
    {
        gameObject.SetActive(false);
    }

    public void GrenadeActive()
    {
        if (owner != null && owner.Grenades > 0 && owner.equipWeapon != null && owner.equipWeapon.type == Type.Grenade)
            gameObject.SetActive(true);
    }
    


    private void Hit()
    {
        if (MuzzleParticle != null)
            MuzzleParticle.Play();

        PlaySE(fireSound);
        if (Physics.Raycast(mainCam.transform.position, mainCam.transform.forward, out hitInfo, range, ~GameLayers.WeaponHitIgnoreMask))
        {
            GameObject hitEffectPre = Instantiate(hitEffectPrefab, hitInfo.point, Quaternion.LookRotation(hitInfo.normal));
            Debug.Log($"{hitInfo.collider.name}");
            if (hitInfo.collider.gameObject.layer == GameLayers.Enemy && hitInfo.transform.TryGetComponent(out Enemy hitEnemy))
            { 
                hitEnemy.HitBullet(damage, gameObject);
            }
            Destroy(hitEffectPre, 1f);
        }

        if (crossHair != null)
            crossHair.FireAnim(); // 크로스헤어ui 애니메이션 실행
    }

    public void PlaySE(AudioClip _clip)
    {
        if (audioSource == null || _clip == null)
            return;

        audioSource.clip = _clip; 
        audioSource.Play();
    }

    public void IncreaseDamage(int amount)
    {
        damage += amount;
    }

    public void IncreaseRange(int power, float attackRate)
    {
        damage += power;
        rate -= attackRate;
    }
    public void FineSight()
    {
        weaponManager.FineSight();
    }
}
