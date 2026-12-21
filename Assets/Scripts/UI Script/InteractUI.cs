using UnityEngine;
using UnityEngine.UI;

public class InteractUI : MonoBehaviour
{
    [SerializeField] Sprite[] weaponSprites;
    [SerializeField] Image InteractImages;
    [SerializeField] GameObject InteractPanel;



    public void OnPanel(Vector3 worldPosition, int index, string ItemType)
    {
            switch(ItemType)
            {
                case "Weapon":
                    {
                        InteractImages.sprite = weaponSprites[index];
                        InteractPanel.transform.position = Camera.main.WorldToScreenPoint(worldPosition);
                        InteractPanel.SetActive(true);
                        break;
                    }

            }


    }

    public void OffPanel()
    {
        InteractPanel.SetActive(false);
    }
    
}
