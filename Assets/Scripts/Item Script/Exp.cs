using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Exp : MonoBehaviour
{
    [SerializeField] float exp;
    [SerializeField] float detectDistance; // 플레이어를 감지할 수 있는 거리.

    Rigidbody rigid;

    private void Awake()
    {
        rigid = GetComponent<Rigidbody>();
    }
    public void ExpAmount(float amount)
    {
        exp = amount;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.tag == "Floor")
        {
            rigid.isKinematic = true;
        }
    }
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.layer == 7)
        {
            Debug.Log("들어옴");
            rigid.isKinematic = false;
            transform.position = Vector3.MoveTowards(transform.position, other.transform.position, 30f * Time.deltaTime);
            if (2.5f >= Vector3.Distance(transform.position, other.transform.position))
            {
                other.gameObject.GetComponent<Player>().GetExp(exp);
                Destroy(gameObject);
            }
        }
    }
}


