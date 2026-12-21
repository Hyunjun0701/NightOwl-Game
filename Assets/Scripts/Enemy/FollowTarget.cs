using System;
using System.Collections.Generic;
using UnityEngine;


public class FollowTarget : MonoBehaviour
{
    private Transform playerTarget; // 따라갈 대상의 Transform

    [SerializeField] Turret[] turretObjs;
    [SerializeField] List<Transform> turretTrans;
    // 따라갈 대상의 turretTrans

    [SerializeField] Transform mainTarget;
    [SerializeField] EnemyRoute route;
    [SerializeField] float routePointArrivalDistance = 0.8f;
    [SerializeField] float playerAggroRange = 7f;
    [SerializeField] float turretAggroRange = 8f;
    public float moveSpeed = 5f; // 이동 속도

    bool isFollow = true;
    public Transform selectTarget;
    Animator anim;
    Rigidbody rigid;
    Enemy enemy;

    public bool isAttack;
    public bool isDead;
    int routeIndex;

    private void Awake()
    {
        isDead = false;
        rigid = GetComponent<Rigidbody>();
        anim = GetComponent<Animator>();
        enemy = GetComponent<Enemy>();
        selectTarget = mainTarget;
        turretObjs = FindObjectsByType<Turret>();
        if (turretTrans == null)
            turretTrans = new List<Transform>();

        AddTurretTrans();
    }
    private void Update()
    {
        Move();
        attackDistance();

    }


    void Move()
    {
        if (!isFollow || isAttack || isDead)
            return;

        Transform nearestTarget = route != null ? GetNearestAggroTarget() : GetNearestTarget();

        selectTarget = nearestTarget != null ? nearestTarget : GetRouteTarget();

        if (TryAdvanceRoutePoint())
            return;

        // 목표 지점으로 이동 및 회전
        if (selectTarget != null)
        {
            Vector3 dir = (selectTarget.position - transform.position).normalized;
            transform.position = Vector3.MoveTowards(transform.position, selectTarget.position, moveSpeed * Time.deltaTime);
            Quaternion rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (rigid != null)
                rigid.MoveRotation(rotation);
        }

        if (anim == null)
            return;

        if (moveSpeed > 7)
            anim.SetBool("isRun", true);
        else
            anim.SetBool("isWalk", true); // 몬스터 애니메이션 isWalk를 true로 만든다.
    }

    void attackDistance()
    {
        float distance;
        if (selectTarget == null)
            return;

        if (IsRouteWaypoint(selectTarget))
        {
            isAttack = false;
            return;
        }

        if (selectTarget.gameObject.layer == GameLayers.MainCenter)
            distance = 3.0f;
        else
            distance = 1.5f;
        if (distance >= Vector3.Distance(transform.position, selectTarget.position) && !isDead) // 몬스터와 타겟과의 거리 계산.
        {
            isAttack = true;
            if (selectTarget.gameObject.layer == GameLayers.Turret)
            {
                if (enemy != null && enemy.attackReady)
                {
                    enemy.Attack(true); // enemy스크립트에 컴포넌트해서 attack함수를 실행시킨다.
                    if (selectTarget.TryGetComponent(out HpManager targetHp))
                        targetHp.TakeDamage(enemy.damage, selectTarget.gameObject);
                }
                StopMoveAnimation();
                return;
            }
                     
            if(enemy != null && enemy.attackReady)
                enemy.Attack(false); // enemy스크립트에 컴포넌트해서 attack함수를 실행시킨다.

            StopMoveAnimation();
        }

        else 
            isAttack = false;
    }

    public void SetPlayerTarget(Transform player)
    {
        playerTarget = player;
    }

    public void SetMainTarget(Transform main)
    {
        mainTarget = main;
        if (selectTarget == null)
            selectTarget = mainTarget;
    }

    public void SetRoute(EnemyRoute enemyRoute)
    {
        route = enemyRoute;
        routeIndex = 0;

        if (route != null && route.CoreTarget != null)
            SetMainTarget(route.CoreTarget);
    }


    public void RemoveTurretTarger(GameObject turret)
    {
        if (turret == null)
            return;

        List<Turret> updatedTurretObjs = turretObjs != null ? new List<Turret>(turretObjs) : new List<Turret>();
        if (turret.TryGetComponent(out Turret targetTurret))
            updatedTurretObjs.Remove(targetTurret);

        turretObjs = updatedTurretObjs.ToArray();

        // turretTrans 리스트에서도 해당 포탑의 트랜스폼을 제거합니다.
        if (turretTrans != null)
            turretTrans.RemoveAll(trans => trans == null || trans.gameObject == turret);
    }

    public void AddTurretTarger(GameObject turret)
    {
        if (turret == null || !turret.TryGetComponent(out Turret objTurret))
            return;

        if (turretObjs == null)
            turretObjs = Array.Empty<Turret>();

        if(!Array.Exists(turretObjs, obj => obj == objTurret))
        {
            Array.Resize(ref turretObjs, turretObjs.Length + 1);
            turretObjs[turretObjs.Length - 1] = objTurret;
            AddTurretTrans();
        }
    }
    public void OnMonsterDead()
    {
        isDead = true;
        isFollow = false;
        StopMoveAnimation();

    }
    void AddTurretTrans()
    {
        if (turretTrans == null)
            turretTrans = new List<Transform>();

        turretTrans.Clear();

        if (turretObjs != null && turretObjs.Length > 0)
        {
            foreach (Turret t in turretObjs)
            {
                if (t != null)
                    turretTrans.Add(t.TransToEnemy());
            }
        }
    }
    public void MoveSpeedUp()
    {
        moveSpeed += 0.2f;
    }

    void StopMoveAnimation()
    {
        if (anim == null)
            return;

        anim.SetBool("isWalk", false);
            anim.SetBool("isRun", false);
    }

    Transform GetNearestTarget()
    {
        float bestClose = float.MaxValue;
        Transform nearestTarget = null;

        Transform nearestTurret = GetNearestTurret();
        if (nearestTurret != null)
        {
            bestClose = Vector3.Distance(transform.position, nearestTurret.position);
            nearestTarget = nearestTurret;
        }

        if (playerTarget != null)
        {
            float playerDistance = Vector3.Distance(playerTarget.position, transform.position);
            if (playerDistance < bestClose)
            {
                bestClose = playerDistance;
                nearestTarget = playerTarget;
            }
        }

        if (mainTarget != null)
        {
            float mainDistance = Vector3.Distance(mainTarget.position, transform.position);
            if (mainDistance < bestClose)
                nearestTarget = mainTarget;
        }

        return nearestTarget;
    }

    Transform GetNearestAggroTarget()
    {
        Transform nearestTurret = GetNearestTurret();
        if (nearestTurret != null && Vector3.Distance(transform.position, nearestTurret.position) <= turretAggroRange)
            return nearestTurret;

        if (playerTarget != null && Vector3.Distance(transform.position, playerTarget.position) <= playerAggroRange)
            return playerTarget;

        return null;
    }

    Transform GetNearestTurret()
    {
        float bestClose = float.MaxValue;
        Transform nearestTurret = null;

        if (turretTrans == null)
            return null;

        for (int i = turretTrans.Count - 1; i >= 0; i--)
        {
            Transform turret = turretTrans[i];
            if (turret == null)
            {
                turretTrans.RemoveAt(i);
                continue;
            }

            float distanceToTurret = Vector3.Distance(transform.position, turret.position);
            if (distanceToTurret < bestClose)
            {
                bestClose = distanceToTurret;
                nearestTurret = turret;
            }
        }

        return nearestTurret;
    }

    Transform GetRouteTarget()
    {
        if (route == null)
            return mainTarget;

        Transform waypoint = route.GetWaypoint(routeIndex);
        if (waypoint != null)
            return waypoint;

        return route.CoreTarget != null ? route.CoreTarget : mainTarget;
    }

    bool TryAdvanceRoutePoint()
    {
        if (!IsRouteWaypoint(selectTarget))
            return false;

        float distance = Vector3.Distance(transform.position, selectTarget.position);
        if (distance > routePointArrivalDistance)
            return false;

        routeIndex++;
        selectTarget = GetRouteTarget();
        return false;
    }

    bool IsRouteWaypoint(Transform target)
    {
        if (route == null || target == null)
            return false;

        for (int i = 0; i < route.WaypointCount; i++)
        {
            if (route.GetWaypoint(i) == target)
                return true;
        }

        return false;
    }
}
