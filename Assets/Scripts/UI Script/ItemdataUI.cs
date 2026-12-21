using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemdataUI : MonoBehaviour
{

    public enum ItemType
    {
        Status,
        Weapon,
        Rifle,
    }

    [SerializeField]
    public HpManager playerHpManager;
    public Weapon itemWeapon;

    [SerializeField]
    public ItemType type;
    public int itemLevel;
    public int itemMaxLevel; // item을 업그레이드할수있는 최대치 , 맥스레벨
    public int[] statusIncrease; // 스테이터스 아이템 증가량(설명텍스트에 써야하고, 실제증가량을 넣을때 계산해야함.
    public int[] weaponIncrease; // 무기 아이템 증가량
    public float[] weaponRate; // 원거리 무기 공격속도 감소
    public int itemValue;
    public Sprite itemIcon;
    public string itemNameText;
    public string itemDiscriptionText;

    public bool isMaxLevel; // 아이템이 맥스레벨인가 아닌가.

    private void Start()
    {
        if (type == ItemType.Weapon)
        {

        }
        else
        {

        }

    }
    public void LevelUpRifle()
    {
        Debug.Log("레벨업들어옴");
        itemWeapon.IncreaseRange(weaponIncrease[itemLevel], weaponRate[itemLevel]);
    }
    public void LevelUpWeapon()
    {
        itemWeapon.IncreaseDamage(weaponIncrease[itemLevel]);
        itemLevel++;
        if (itemLevel == itemMaxLevel)
            isMaxLevel = true;
    }

    public void LevelUpStatus()
    {
        playerHpManager.IncreaseMaxHp(statusIncrease[itemLevel]);
        itemLevel++;
        if (itemLevel == itemMaxLevel)
            isMaxLevel = true;
    }
}
