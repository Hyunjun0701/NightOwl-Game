using System.Collections;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    [SerializeField] GameObject Exp; // 몬스터가 가지고있는 경험치 프리팹
    [SerializeField] float expAmount; // 몬스터가 가지고 있는 경험치량

    [SerializeField] GameObject Money; // 몬스터가 가지고 있는 돈 프리팹
    [SerializeField] float moneyAmount; // 몬스터가 가지고 있는 돈 액수

    [SerializeField] float attackDelay; // 공격 딜레이 변하는 값
    [SerializeField] BoxCollider[] attackColliders; // 공격할때 활성화되는 콜라이더

    public HpManager hp;
    public int damage; // 공격력
    public float rate = 2f; // 공격 딜레이

    public Animator anim;
    Rigidbody rigid;
    Material mat;

    public bool isDead = false;
    public bool attackReady; // 공격이 가능한지 불가능한지 체크.

    void Awake()
    {
        hp = GetComponent<HpManager>();
        
        anim = GetComponent<Animator>();
        rigid = GetComponent<Rigidbody>();
        mat = GetComponentInChildren<MeshRenderer>().material;
        foreach (Collider collider in attackColliders)
            collider.enabled = false;

        Physics.IgnoreLayerCollision(gameObject.layer, GameLayers.DeadEnemy);
        Physics.IgnoreLayerCollision(gameObject.layer, GameLayers.TurretPlace); 
        Physics.IgnoreLayerCollision(gameObject.layer, GameLayers.Exp); 
        Physics.IgnoreLayerCollision(gameObject.layer, GameLayers.Money); 
    }

    void Update()
    {
        attackDelay += Time.deltaTime;
        attackReady = rate <= attackDelay;
    }

    public void Attack(bool isTurret)
    {
        attackDelay = 0;
        anim.SetTrigger("onAttack");
        if(!isTurret)
            StartCoroutine(AttackIn());
    }

    IEnumerator AttackIn()
    {
        yield return new WaitForSeconds(0.8f);
        foreach (Collider collider in attackColliders)
            collider.enabled = true;
        yield return new WaitForSeconds(0.3f);

        foreach (Collider collider in attackColliders)
            collider.enabled = false;

    }


    public void HitByGrenade(Vector3 explosionPos, GameObject grenade)
    {
        int grenadeDamage = grenade.GetComponent<Weapon>().damage;
        hp.TakeDamage(grenadeDamage, gameObject);
        Vector3 reactDir = transform.position - explosionPos;
        StartCoroutine(OnDamage(reactDir));
        Debug.Log($"적에게 {grenadeDamage}만큼 피해를 입혔습니다!. 적의 남은 체력 {hp.hp}");
    }

    IEnumerator EnemyDead()
    {
        gameObject.layer = GameLayers.DeadEnemy;

        mat.color = Color.gray;

        anim.SetTrigger("onDead"); // 몬스터가 죽었을때 onDead 트리거를 활성화시켜 죽는 애니메이션을 만듦.
        GetComponent<FollowTarget>().OnMonsterDead();

        rigid.useGravity = false;
        rigid.isKinematic = true;

        
        StartCoroutine(InstantiateExpAndMoney());

        yield return null;
    }

    IEnumerator InstantiateExpAndMoney()
    {
        yield return new WaitForSeconds(1f);
        GameObject monsterExp = Instantiate(Exp, transform.position, Quaternion.identity); // 몬스터가 죽었을때 경험치 프리팹을 생성
        Rigidbody expRigid = monsterExp.GetComponent<Rigidbody>();
        expRigid.AddForce(Vector3.up * 3, ForceMode.Impulse);
        monsterExp.GetComponent<Exp>().ExpAmount(expAmount);

        Vector3 moneyPos = transform.position + new Vector3(2f, 0f, 0f);
        GameObject monsterMoney = Instantiate(Money, moneyPos, Quaternion.identity);
        Rigidbody moneyRigid = monsterMoney.GetComponent<Rigidbody>();
        moneyRigid.AddForce(Vector3.up * 3, ForceMode.Impulse);
        monsterMoney.GetComponent<Money>().MoneyAmount(moneyAmount);
        Destroy(gameObject);
    }


    IEnumerator OnDamage(Vector3 reactDir)
    {

        mat.color = Color.red;
        rigid.AddForce(reactDir * 0.2f, ForceMode.Impulse);

        yield return new WaitForSeconds(0.2f);

        if (hp.hp > 0)
            mat.color = Color.white;

        else if (hp.hp <= 0)
        {


            isDead = true;
            StartCoroutine(EnemyDead());

        }
    }

    public void StageEnd()
    {
        isDead = true;
        anim.SetTrigger("onDead");
        Destroy(gameObject, 0.8f);
    }
    void OnTriggerEnter(Collider other)
    {
        if (isDead)
            return;

    }

    public void HitBullet(int damage, GameObject bullet)
    {
        hp.TakeDamage(damage, gameObject);
        Vector3 reactDir = transform.position - bullet.transform.position; // 맞았을때 튕기는 방향
        StartCoroutine(OnDamage(reactDir));
        Debug.Log($"적에게 {damage}만큼 피해를 입혔습니다!. 적의 남은 체력 {hp.hp}");
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (isDead)
            return;
    }
}

