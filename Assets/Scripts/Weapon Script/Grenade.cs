using System.Collections;
using UnityEngine;

public class Grenade : MonoBehaviour
{
    public GameObject meshObj;
    public GameObject effectObj;
    public Rigidbody rigid;

    private void Start()
    {
        StartCoroutine(Explosion());
    }
    IEnumerator Explosion()
    {
        yield return new WaitForSeconds(3f);
        if (rigid != null)
        {
            rigid.linearVelocity = Vector3.zero;
            rigid.angularVelocity = Vector3.zero;
        }

        if (meshObj != null)
            meshObj.SetActive(false);

        if (effectObj != null)
            effectObj.SetActive(true);

        RaycastHit[] rayHits = Physics.SphereCastAll(transform.position, 8, Vector3.up, 0f, 1 << GameLayers.Enemy);

        foreach(RaycastHit hitObj in rayHits)
        {
            Enemy enemy = hitObj.transform.GetComponentInParent<Enemy>();
            if (enemy != null)
                enemy.HitByGrenade(transform.position, gameObject);
        }
    }
}
        
