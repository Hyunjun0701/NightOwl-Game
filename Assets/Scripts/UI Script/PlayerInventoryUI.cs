using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PlayerInventoryUI : MonoBehaviour
{
    [SerializeField] Image[] itemGroupImage;
    [SerializeField] Image turretItemImage;

    [SerializeField] Sprite[] weaponSprite;

    private void Start()
    {
        foreach (var item in itemGroupImage)
        {
            item.gameObject.SetActive(false);
        }
    }

    public void OnItemImage(int index)
    {
        for(int i = 0; i < itemGroupImage.Length; i++)
        {
            if (itemGroupImage[i].gameObject.activeSelf == false)
            {
                itemGroupImage[i].sprite = weaponSprite[index];
                itemGroupImage[i].gameObject.SetActive(true);
                break;
            }
        }
    }

    public void OnTurretImage()
    {

    }
}
