using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainCenterUI : MonoBehaviour
{
    [SerializeField] GameObject hpUIObj;
    [SerializeField] Image hpFillImage;
    [SerializeField] TextMeshProUGUI hpText;
    [SerializeField] GameObject mainCenter;
    [SerializeField] HpManager mainHpManager;

    Camera mainCam = null;
    GameObject hpBarPre;
    private void Start()
    {
        mainCam = Camera.main;

        hpBarPre = Instantiate(hpUIObj, mainCenter.transform.position, Quaternion.identity, transform);
        hpBarPre.transform.position = mainCenter.transform.position + new Vector3(0, 1, 0);
    }

    private void Update()
    {
    }

    public void SetHpPanel(HpManager mainHP)
    {
        hpText.text = $"{mainHP.hp} / {mainHP.maxHp}";
        hpFillImage.fillAmount = mainHP.hp / mainHP.maxHp;
    }

    public void HpUpdate()
    {
        hpText.text = $"{mainHpManager.hp} / {mainHpManager.maxHp}";
        hpFillImage.fillAmount = mainHpManager.hp / mainHpManager.maxHp;
    }

}
