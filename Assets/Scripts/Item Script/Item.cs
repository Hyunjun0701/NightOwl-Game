using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Item : MonoBehaviour // 아이템 외부 오브젝트
{
    public enum Type
    {
        Ammo,
        Coin,
        Grenade,
        Heart,
        Weapon,
    }

    Rigidbody rigid;
    SphereCollider sphereCollider;

    void Awake()
    {
        rigid = GetComponent<Rigidbody>();
        sphereCollider = GetComponent<SphereCollider>();
    }

    public Type type;
    public int weaponValue;
    public int itemValue;
    public int amount; // 아이템 갯수

    void OnCollisionEnter(Collision collision)
    {
        if(collision.gameObject.tag == "Floor")
        {
            rigid.isKinematic = true;
            sphereCollider.enabled = false;
        }
    }
}
