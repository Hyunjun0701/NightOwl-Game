using TMPro;
using UnityEngine;

public class ShopUI : MonoBehaviour
{
    [SerializeField] GameObject shopPanel;
    [SerializeField] ShopItemDataUI[] shopItemDataUIs;

    bool onShopPanel = false;

    public bool IsOpen => onShopPanel;

    public void Configure(Player player)
    {
        if (shopItemDataUIs == null)
            return;

        foreach (ShopItemDataUI shopItem in shopItemDataUIs)
        {
            if (shopItem != null)
                shopItem.SetPlayer(player);
        }
    }

    public void OnShop()
    {
        if (onShopPanel)
            Close();
        else
            Open();
    }

    public void Open()
    {
        onShopPanel = true;

        if (shopPanel != null)
            shopPanel.SetActive(true);

        Time.timeScale = 0f; // 시간을 멈춥니다.
        Cursor.lockState = CursorLockMode.None; // 마우스 커서를 화면 중앙에서 해제합니다.
        Cursor.visible = true; // 마우스를 보이게 설정합니다.
    }

    public void Close()
    {
        onShopPanel = false;

        if (shopPanel != null)
            shopPanel.SetActive(false);

        Time.timeScale = 1f; // 시간을 정상 속도로 돌립니다.
        Cursor.lockState = CursorLockMode.Locked; // 마우스 커서를 화면 중앙에 고정합니다.
        Cursor.visible = false; // 마우스를 숨깁니다.
    }

    public void OnClickItem(TextMeshProUGUI name)
    {
        if (name == null || shopItemDataUIs == null)
            return;

        Debug.Log("들어옴");
        switch (name.text)
        {
            case "기본 포탑":
                {
                    BuyItemByIndex(0);
                    break;
                }
            case "고급 포탑":
                {
                    BuyItemByIndex(3);
                    break;
                }
            case "소총 총알(100)":
                {
                    BuyItemByIndex(1);
                    break;
                }
            case "수류탄(1개)":
                {
                    BuyItemByIndex(2);
                    break;
                }
        }
       

    }

    void BuyItemByIndex(int index)
    {
        if (index < 0 || index >= shopItemDataUIs.Length || shopItemDataUIs[index] == null)
            return;

        shopItemDataUIs[index].BuyItem();
    }
}
