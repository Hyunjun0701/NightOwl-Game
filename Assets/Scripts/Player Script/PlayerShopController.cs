using UnityEngine;

[DisallowMultipleComponent]
public class PlayerShopController : MonoBehaviour
{
    Player player;
    PlayerEquipmentController equipmentController;
    StatusUI statusUI;

    public void Initialize(Player player, PlayerEquipmentController equipmentController, StatusUI statusUI)
    {
        this.player = player;
        this.equipmentController = equipmentController;
        this.statusUI = statusUI;
    }

    public void BuyItem(int price, int itemIndex, GameObject itemTypeObject)
    {
        if (player == null || itemTypeObject == null)
            return;

        if (!player.TrySpendResource(PlayerResourceType.Money, price))
            return;

        if (statusUI != null)
            statusUI.MoneyUpdate();

        Debug.Log($"구매 성공! 현재 남은 플레이어의 잔액 : {player.Money}원");

        if (!itemTypeObject.TryGetComponent(out ShopItemDataUI shopItem))
            return;

        if (shopItem.itemType == ShopItemDataUI.ShopItemType.turret)
        {
            if (equipmentController != null)
                equipmentController.BuyTurret(itemIndex);

            return;
        }

        if (shopItem.itemType != ShopItemDataUI.ShopItemType.weapon)
            return;

        switch (shopItem.weaponIndex)
        {
            case 0:
                player.AddResource(PlayerResourceType.Ammo, shopItem.amount);

                if (statusUI != null)
                    statusUI.HasBulletTUpdate();

                Debug.Log($"현재 남은 플레이어의 총알 : {player.Ammo}발");
                break;

            case 1:
                player.AddResource(PlayerResourceType.Grenade, shopItem.amount);

                if (statusUI != null)
                    statusUI.GrenadeUpdate();

                Debug.Log($"현재 남은 수류탄 갯수 : {player.Grenades}개");
                break;
        }
    }
}
