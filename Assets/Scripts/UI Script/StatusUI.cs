using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StatusUI : MonoBehaviour
{
    [SerializeField] GameObject player;

    [SerializeField] HpManager playerHp;
    [SerializeField] Image HpFillImage;
    [SerializeField] TextMeshProUGUI HpText;

    [SerializeField] TextMeshProUGUI expText;
    [SerializeField] Image expFillImage;

    [SerializeField] TextMeshProUGUI moneyText;

    [SerializeField] GameObject bulletGroupObj;
    [SerializeField] TextMeshProUGUI curBulletText; // 들고있는 총의 총알
    [SerializeField] TextMeshProUGUI playerHasBulletText; // 플레이어가 가지고있는 총알량.
    [SerializeField] TextMeshProUGUI maxBulletText;

    [SerializeField] GameObject grenadeGroupObj;
    [SerializeField] TextMeshProUGUI grenadeText;

    Player playerData;

    public void Configure(Player player, HpManager hp)
    {
        this.player = player != null ? player.gameObject : null;
        playerData = player;
        playerHp = hp;
    }
    


    void Start()
    {
        playerData = player != null ? player.GetComponent<Player>() : null;

        HpFill();
        LevelUp();
        MoneyUpdate();
        HasBulletTUpdate();
    }

    void Update()
    {
        UpdateWeaponHud();
    }


    public void HpFill()
    {
        if (playerHp == null)
            return;

        if (HpFillImage != null && playerHp.maxHp > 0)
            HpFillImage.fillAmount = (float)playerHp.hp / (float)playerHp.maxHp;

        if (HpText != null)
            HpText.text = $"{playerHp.hp} | {playerHp.maxHp}";
    }

    public void expUpdate()
    {
        if (playerData == null || playerData.maxExp <= 0)
            return;

        if (expFillImage != null)
            expFillImage.fillAmount = playerData.needExp / playerData.maxExp;
    }

    public void LevelUp()
    {
        if (playerData == null)
            return;

        if (expText != null)
            expText.text = $"{playerData.level}";
    }

    public void MoneyUpdate()
    {
        if (playerData == null)
            return;

        if (moneyText != null)
            moneyText.text = $"{playerData.Money} 원";
    }

    void UpdateWeaponHud()
    {
        if (playerData == null || playerData.equipWeapon == null)
        {
            if (bulletGroupObj != null)
                bulletGroupObj.SetActive(false);

            if (grenadeGroupObj != null)
                grenadeGroupObj.SetActive(false);
            return;
        }

        if (playerData.equipWeapon.type == Weapon.Type.Range)
        {
            if (bulletGroupObj != null)
                bulletGroupObj.SetActive(true);

            if (grenadeGroupObj != null)
                grenadeGroupObj.SetActive(false);

            BulletUpdate();
        }
        else if (playerData.equipWeapon.type == Weapon.Type.Grenade)
        {
            if (bulletGroupObj != null)
                bulletGroupObj.SetActive(false);

            if (grenadeGroupObj != null)
                grenadeGroupObj.SetActive(true);

            GrenadeUpdate();
        }
        else
        {
            if (bulletGroupObj != null)
                bulletGroupObj.SetActive(false);

            if (grenadeGroupObj != null)
                grenadeGroupObj.SetActive(false);
        }
    }

    public void BulletUpdate()
    {
        if (playerData == null || playerData.equipWeapon == null)
            return;

        if (curBulletText != null)
            curBulletText.text = $"{playerData.equipWeapon.curAmmo}";

        if (maxBulletText != null)
            maxBulletText.text = $"{playerData.equipWeapon.maxAmmo}";

    }

    public void HasBulletTUpdate()
    {
        if (playerData == null)
            return;

        if (playerHasBulletText != null)
            playerHasBulletText.text = $"{playerData.Ammo}";
    }

    public void GrenadeUpdate()
    {
        if (playerData == null)
            return;

        if (grenadeText != null)
            grenadeText.text = $"{playerData.Grenades}";
    }
}


