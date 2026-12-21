using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LevelUpUI : MonoBehaviour
{
    [SerializeField] GameObject mainPanel;
    
    [SerializeField] ItemdataUI[] itemIndex;
    [SerializeField] Image[] itemImage;
    [SerializeField] TextMeshProUGUI[] itemNameText;
    [SerializeField] TextMeshProUGUI[] itemDiscriptionText;
    [SerializeField] TextMeshProUGUI[] itemLevelText;
    [SerializeField] GameObject[] itemPanel;

    [SerializeField] Image[] maxItemImage; // 맥스아이템 이미지배열
    [SerializeField] TextMeshProUGUI[] maxItemText;  // 맥스아이템 텍스트배열

    public bool onPanel;

    private void Start()
    {
        mainPanel.SetActive(false);
        OffPanel();
    }
    public void OnPanel()
    {
        Debug.Log("레벨업유아이들어옴");
        SetMaxItemPanel();
        SetItemPanel();
        mainPanel.SetActive(true);
        Time.timeScale = 0f; // 시간을 멈춥니다.
        Cursor.lockState = CursorLockMode.None; // 마우스 커서를 화면 중앙에서 해제합니다.
        Cursor.visible = true; // 마우스를 보이게 설정합니다.
        onPanel = true;
    }

    public void OffPanel()
    {
        mainPanel.SetActive(false);
        Time.timeScale = 1f; // 시간을 정상 속도로 돌립니다.
        Cursor.lockState = CursorLockMode.Locked; // 마우스 커서를 화면 중앙에 고정합니다.
        Cursor.visible = false; // 마우스를 숨깁니다.

                
        for(int i = 0; i < itemPanel.Length; i++)
        {
            itemPanel[i].SetActive(false);
        }
        onPanel = false;
        Debug.Log("들어옴");
    }

    public void SetItemPanel()
    {
        ItemdataUI[] randomData = GetRandomItemData(itemIndex);
        for (int i = 0; i < randomData.Length; i++)
        {
            if (randomData[i].type == ItemdataUI.ItemType.Status) // 아이템의 타입에 따라 ui표시를 다르게 해줌.
            {
                itemImage[i].sprite = randomData[i].itemIcon;
                itemNameText[i].text = randomData[i].itemNameText;
                itemLevelText[i].text = "Lv." + (randomData[i].itemLevel + 1);
                itemDiscriptionText[i].text = $"{randomData[i].itemDiscriptionText} +" + randomData[i].statusIncrease[randomData[i].itemLevel];
                itemPanel[i].SetActive(true);
            }
            else if (randomData[i].type == ItemdataUI.ItemType.Weapon)
            {
                itemImage[i].sprite = randomData[i].itemIcon;
                itemNameText[i].text = randomData[i].itemNameText;
                itemLevelText[i].text = "Lv." + (randomData[i].itemLevel + 1);
                itemDiscriptionText[i].text = $"{randomData[i].itemDiscriptionText} +" + randomData[i].weaponIncrease[randomData[i].itemLevel]; 
                itemPanel[i].SetActive(true);
            }
            else if (randomData[i].type == ItemdataUI.ItemType.Rifle)
            {
                itemImage[i].sprite = randomData[i].itemIcon;
                itemNameText[i].text = randomData[i].itemNameText;
                itemLevelText[i].text = "Lv." + (randomData[i].itemLevel + 1);
                itemDiscriptionText[i].text = $"{randomData[i].itemDiscriptionText} 공격력 +" + randomData[i].weaponIncrease[randomData[i].itemLevel] + "공격속도 +" + randomData[i].weaponRate[randomData[i].itemLevel];
                itemPanel[i].SetActive(true);
            }
        }
    }

    public void SetMaxItemPanel()
    {
        List<ItemdataUI> containMaxItemsList = new List<ItemdataUI>();
        for(int a = 0; a < itemIndex.Length; a++)
        {
            if (itemIndex[a].isMaxLevel)
                containMaxItemsList.Add(itemIndex[a]);
        }
        ItemdataUI[] containMaxItems = containMaxItemsList.ToArray();
        for(int i = 0; i < containMaxItems.Length; i++)
        {
            maxItemImage[i].sprite = containMaxItems[i].itemIcon;
            maxItemImage[i].gameObject.SetActive(true);
            maxItemText[i].gameObject.SetActive(true);
        }
       
    }
    public ItemdataUI[] GetRandomItemData(ItemdataUI[] index) // 랜덤으로 itemdataui를 반환하는 함수
    {
        // 제외시킬 요소를 저장할 리스트를 생성합니다.
        List<ItemdataUI> filteredItems = new List<ItemdataUI>();

        // index에 해당하는 ItemdataUI 배열을 탐색합니다.
        foreach (ItemdataUI item in index)
        {
            // ismaxlevel이 false인 경우에만 filteredItems 리스트에 추가합니다.
            if (!item.isMaxLevel)
            {
                filteredItems.Add(item);
            }
        }

        // filteredItems 리스트를 배열로 변환합니다.
        ItemdataUI[] filteredArray = filteredItems.ToArray();

        if (filteredArray.Length >= 3) // filteredarray 의 크기가 3보다크거나 같을때만 randomindex를 3으로 두고 랜덤값을 돌림.
        {
            int[] randomIndex = new int[3];
            ItemdataUI[] randomItemData = new ItemdataUI[3];
            while (true)
            {
                randomIndex[0] = UnityEngine.Random.Range(0, filteredArray.Length);
                randomIndex[1] = UnityEngine.Random.Range(0, filteredArray.Length);
                randomIndex[2] = UnityEngine.Random.Range(0, filteredArray.Length);

                if (randomIndex[0] != randomIndex[1] && randomIndex[1] != randomIndex[2] && randomIndex[0] != randomIndex[2])
                    break;
            }

            for (int i = 0; i < randomIndex.Length; i++)
            {
                randomItemData[i] = filteredArray[randomIndex[i]];
            }
            return randomItemData;
        }
        else
        {
            return filteredArray;
        }
    }
    

    public void OnButtonItemIcon(TextMeshProUGUI name)
    {
        switch (name.text)
        {

            case "수류탄":
                itemIndex[0].LevelUpWeapon();
                break;

            case "소총":
                itemIndex[2].LevelUpRifle();
                break;

            case "체력":
                itemIndex[1].LevelUpStatus();
                break;

        }
    }

}
