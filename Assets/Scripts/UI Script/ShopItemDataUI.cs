using UnityEngine;

public class ShopItemDataUI : MonoBehaviour
{
    public enum ShopItemType
    {
        turret,
        weapon,
    }
    [SerializeField] public ShopItemType itemType;
    [SerializeField] public int turretIndex; // 포탑의 index배열 값.
    [SerializeField] public int weaponIndex; // 무기의 index배열 값.

    [SerializeField] int money;
    [SerializeField] public int amount;

    [SerializeField] Player playerInventory;

    public void SetPlayer(Player player)
    {
        playerInventory = player;
    }

    public void BuyItem()
    {
        if (playerInventory == null)
            return;

        if (playerInventory.Money < money)
        {
            Debug.Log($"돈이 부족합니다. 현재 남은 플레이어의 잔액 : {playerInventory.Money}원");
        }
        else
        {
            int index = itemType == ShopItemType.turret ? turretIndex : weaponIndex;
            playerInventory.BuyItem(money, index, gameObject);
        }
    }   
}
