using UnityEngine;

public class EnemyRoute : MonoBehaviour
{
    [SerializeField] Transform spawnPoint;
    [SerializeField] Transform[] waypoints;
    [SerializeField] Transform coreTarget;

    public Transform SpawnPoint => spawnPoint;
    public Transform CoreTarget => coreTarget;
    public int WaypointCount => waypoints != null ? waypoints.Length : 0;

    public Transform GetWaypoint(int index)
    {
        if (waypoints == null || index < 0 || index >= waypoints.Length)
            return null;

        return waypoints[index];
    }

    public void Configure(Transform spawn, Transform[] routeWaypoints, Transform core)
    {
        spawnPoint = spawn;
        waypoints = routeWaypoints;
        coreTarget = core;
    }
}
