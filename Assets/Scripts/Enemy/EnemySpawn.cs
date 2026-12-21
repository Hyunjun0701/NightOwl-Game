using UnityEngine;

public class MonsterSpawner : MonoBehaviour
{
    public bool isSpawnReady;

    public GameObject monsterPrefab; // 스폰할 몬스터의 프리팹
    public float spawnInterval;  //스폰시간
    [SerializeField] float minimumSpawnInterval = 0.25f;
    public float spawnRadius = 5f; // 스폰 반경
    public Collider spawnArea; // 스폰할 구역을 나타내는 콜라이더
    [SerializeField] Transform[] spawnPoints;
    [SerializeField] float spawnPointJitterRadius = 1.5f;
    [SerializeField] EnemyRoute[] spawnRoutes;

    public Transform playerTarget; // 따라갈 타깃 설정
    public Transform turretTarget;
    public Transform mainTarget;

    private float timer = 0f;

    private void Update()
    {
        if (!isSpawnReady)
            return;

        timer += Time.deltaTime;

        if (timer >= spawnInterval)
        {
            SpawnMonster();
            timer = 0f;
        }
    }

    private void SpawnMonster()
    {
        if (!HasSpawnSource())
        {
            Debug.LogWarning("Spawn source is not set. Assign spawn points or a spawn area collider.");
            return;
        }

        if (monsterPrefab == null)
        {
            Debug.LogWarning("Monster prefab is not set!");
            return;
        }

        // 스폰할 위치를 랜덤하게 선택
        EnemyRoute selectedRoute = GetRandomValidRoute();
        Vector3 randomPos = GetRandomPosition(selectedRoute);

        // 몬스터 스폰
        GameObject monster = Instantiate(monsterPrefab, randomPos, Quaternion.identity);
        CyberSteamEnemyVisual.Ensure(monster);

        if (monster.TryGetComponent(out FollowTarget followTarget))
        {
            followTarget.SetPlayerTarget(playerTarget);
            followTarget.SetMainTarget(mainTarget);
            followTarget.SetRoute(selectedRoute);
        }
    }

    private Vector3 GetRandomPosition(EnemyRoute route)
    {
        if (route != null && route.SpawnPoint != null)
            return ApplySpawnJitter(route.SpawnPoint.position);

        if (spawnPoints != null && spawnPoints.Length > 0)
            return GetRandomSpawnPointPosition();

        Vector3 center = spawnArea.bounds.center;

        float randomAngle = Random.Range(0f, Mathf.PI * 2f);

        float x = center.x + Mathf.Cos(randomAngle) * spawnRadius;
        float z = center.z + Mathf.Sin(randomAngle) * spawnRadius;

        return new Vector3(x, center.y, z);
    }

    Vector3 GetRandomSpawnPointPosition()
    {
        Transform spawnPoint = GetRandomValidSpawnPoint();
        if (spawnPoint == null)
            return spawnArea != null ? spawnArea.bounds.center : transform.position;

        return ApplySpawnJitter(spawnPoint.position);
    }

    Vector3 ApplySpawnJitter(Vector3 position)
    {
        Vector2 jitter = Random.insideUnitCircle * Mathf.Max(0f, spawnPointJitterRadius);
        return position + new Vector3(jitter.x, 0f, jitter.y);
    }

    Transform GetRandomValidSpawnPoint()
    {
        int validPointCount = 0;
        foreach (Transform spawnPoint in spawnPoints)
        {
            if (spawnPoint != null)
                validPointCount++;
        }

        if (validPointCount == 0)
            return null;

        int selectedIndex = Random.Range(0, validPointCount);
        foreach (Transform spawnPoint in spawnPoints)
        {
            if (spawnPoint == null)
                continue;

            if (selectedIndex == 0)
                return spawnPoint;

            selectedIndex--;
        }

        return null;
    }

    bool HasSpawnSource()
    {
        if (spawnRoutes != null)
        {
            foreach (EnemyRoute route in spawnRoutes)
            {
                if (route != null && route.SpawnPoint != null)
                    return true;
            }
        }

        if (spawnPoints != null)
        {
            foreach (Transform spawnPoint in spawnPoints)
            {
                if (spawnPoint != null)
                    return true;
            }
        }

        return spawnArea != null;
    }

    EnemyRoute GetRandomValidRoute()
    {
        if (spawnRoutes == null || spawnRoutes.Length == 0)
            return null;

        int validRouteCount = 0;
        foreach (EnemyRoute route in spawnRoutes)
        {
            if (route != null && route.SpawnPoint != null)
                validRouteCount++;
        }

        if (validRouteCount == 0)
            return null;

        int selectedIndex = Random.Range(0, validRouteCount);
        foreach (EnemyRoute route in spawnRoutes)
        {
            if (route == null || route.SpawnPoint == null)
                continue;

            if (selectedIndex == 0)
                return route;

            selectedIndex--;
        }

        return null;
    }

    public void SetSpawnPoints(Transform[] points)
    {
        spawnPoints = points;
    }

    public void SetSpawnRoutes(EnemyRoute[] routes)
    {
        spawnRoutes = routes;
    }

    public void SetMainTarget(Transform target)
    {
        mainTarget = target;
    }

    public void OffSpawn()
    {
        isSpawnReady = false;
    }

    public void OnSpawn()
    {
        isSpawnReady = true;
    }

    public void DifficultUp(int stageIndex)
    {
        if(stageIndex == 0)
        { 
            spawnInterval = Mathf.Max(minimumSpawnInterval, spawnInterval - 0.1f);
        }
        else if(stageIndex == 1 || stageIndex == 2)
        {
            spawnInterval = Mathf.Max(minimumSpawnInterval, spawnInterval - 0.2f);
            if (monsterPrefab != null && monsterPrefab.TryGetComponent(out FollowTarget followTarget))
                followTarget.MoveSpeedUp();
        }
        
    }

}

