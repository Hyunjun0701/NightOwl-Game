using UnityEngine;

public class Player : MonoBehaviour
{
    [Header("Restart")]
    [SerializeField] Transform startPoint;

    [SerializeField] StatusUI statusUI;
    [SerializeField] CrossHairUI crossHairUI;
    [SerializeField] LevelUpUI levelUpUI;
    [SerializeField] PlayerInventoryUI inventoryUI;
    [SerializeField] InteractUI interactUI;
    [SerializeField] ShopUI shopUI;
    [SerializeField] EventTextUI eventTextUI;
    [SerializeField] PlayTimeUI playTimeUI;
    [SerializeField] GameEndUI deadUI;
    //플레이어 UI 인스턴스화.

    [SerializeField] public int level; // 플레이어의 레벨
    [SerializeField] public float needExp; // 플레이어가 레벨업하는데 필요한 exp 
    [SerializeField] public float maxExp; // 플레이어가 레벨업할수있는 maxExp
    [SerializeField] public float money;
    [SerializeField] HpManager hp;


    public Camera followCamera;
    [SerializeField] GameObject playerArms; // 플레이어의 팔(기본무기) 오브젝트
    public GameObject[] weapons; // 플레이어가 사용 할 수 있는 무기 배열
    public bool[] hasWeapons; // []번 무기를 플레이어가 가지고 있는가
    public GameObject[] grenades; // 수류탄 저장
    public int hasGrenades; // 수류탄 수량

    public int ammo; // 플레이어가 가지고 있는 총알 개수.
    public Weapon equipWeapon; // 지금 플레이어가 손에 들고 있는 무기
    Rigidbody rigid;
    Animator anim;
    Material mat;
    PlayerMovement movement;
    PlayerDataManager dataManager;
    PlayerInputHandler inputHandler;
    PlayerCombatController combatController;
    PlayerProgressionController progressionController;
    PlayerEquipmentController equipmentController;
    PlayerInteractionController interactionController;
    PlayerShopController shopController;
    PlayerHealthController healthController;

    public bool isReload; // 재장전중 불값
    public bool isAttack; // 공격중인지 아닌지 불값

    [SerializeField] GameObject turretGun; // turretGun 오브젝트
    public GameObject[] hasTurret; // 플레이어가 가지고있는 터렛을 배열로 나뉘어서 저장함. 0은 normalturret, 1은 ~~

    [SerializeField] AudioClip reloadSound; // 재장전 사운드

    public PlayerDataManager Data => dataManager;
    public float Money => dataManager != null ? dataManager.Money : money;
    public int Ammo => dataManager != null ? dataManager.Ammo : ammo;
    public int Grenades => dataManager != null ? dataManager.Grenades : hasGrenades;

    public void ConfigureSceneReferences(
        Transform restartPoint,
        StatusUI status,
        CrossHairUI crossHair,
        LevelUpUI levelUp,
        PlayerInventoryUI inventory,
        InteractUI interact,
        ShopUI shop,
        EventTextUI eventText,
        PlayTimeUI playTime,
        GameEndUI gameEnd,
        HpManager hpManager,
        Camera camera)
    {
        startPoint = restartPoint;
        statusUI = status;
        crossHairUI = crossHair;
        levelUpUI = levelUp;
        inventoryUI = inventory;
        interactUI = interact;
        shopUI = shop;
        eventTextUI = eventText;
        playTimeUI = playTime;
        deadUI = gameEnd;
        hp = hpManager;
        followCamera = camera;
    }

    void Awake()
    {
        rigid = GetComponent<Rigidbody>();
        movement = GetComponent<PlayerMovement>();
        dataManager = GetComponent<PlayerDataManager>();
        if (dataManager == null)
            dataManager = gameObject.AddComponent<PlayerDataManager>();

        inputHandler = GetComponent<PlayerInputHandler>();
        if (inputHandler == null)
            inputHandler = gameObject.AddComponent<PlayerInputHandler>();

        combatController = GetComponent<PlayerCombatController>();
        if (combatController == null)
            combatController = gameObject.AddComponent<PlayerCombatController>();

        progressionController = GetComponent<PlayerProgressionController>();
        if (progressionController == null)
            progressionController = gameObject.AddComponent<PlayerProgressionController>();

        equipmentController = GetComponent<PlayerEquipmentController>();
        if (equipmentController == null)
            equipmentController = gameObject.AddComponent<PlayerEquipmentController>();

        interactionController = GetComponent<PlayerInteractionController>();
        if (interactionController == null)
            interactionController = gameObject.AddComponent<PlayerInteractionController>();

        shopController = GetComponent<PlayerShopController>();
        if (shopController == null)
            shopController = gameObject.AddComponent<PlayerShopController>();

        healthController = GetComponent<PlayerHealthController>();
        if (healthController == null)
            healthController = gameObject.AddComponent<PlayerHealthController>();

        mat = GetComponentInChildren<MeshRenderer>().material;
        anim = GetComponentInChildren<Animator>();
        dataManager.Initialize(weapons, hasWeapons, money, ammo, hasGrenades);
        combatController.Initialize(this, movement, statusUI, levelUpUI, anim, reloadSound);
        progressionController.Initialize(this, statusUI, levelUpUI);
        equipmentController.Initialize(this, dataManager, movement, inventoryUI, anim, playerArms, turretGun);
        interactionController.Initialize(this, movement, equipmentController, statusUI, interactUI, shopUI, playTimeUI);
        shopController.Initialize(this, equipmentController, statusUI);
        healthController.Initialize(hp, rigid, mat, deadUI, playTimeUI);
        SyncLegacyResourceFields();
        Physics.IgnoreLayerCollision(gameObject.layer, GameLayers.DeadEnemy);
    }

    void Update()
    {
        inputHandler.Tick();
        interactionController.Tick(inputHandler);
        equipmentController.Tick(inputHandler);
        combatController.Tick(inputHandler, equipmentController.IsSwap, equipmentController.IsTurretGunEquipped);

        healthController.Tick();
    }

    void SetResource(PlayerResourceType resourceType, float value)
    {
        dataManager.SetResource(resourceType, value);
        SyncLegacyResourceFields();
    }

    public void AddResource(PlayerResourceType resourceType, float amount)
    {
        dataManager.AddResource(resourceType, amount);
        SyncLegacyResourceFields();
    }

    public bool TrySpendResource(PlayerResourceType resourceType, float amount)
    {
        bool isSpent = dataManager.TrySpendResource(resourceType, amount);
        if (isSpent)
            SyncLegacyResourceFields();

        return isSpent;
    }

    void SyncLegacyResourceFields()
    {
        money = dataManager.Money;
        ammo = dataManager.Ammo;
        hasGrenades = dataManager.Grenades;
    }

    public void GetExp(float amount)
    {
        if (progressionController != null)
            progressionController.AddExp(amount);
    }

    public void GetMoney(float amount)
    {
        AddResource(PlayerResourceType.Money, amount);

        if (statusUI != null)
            statusUI.MoneyUpdate();
    }

    public void BuyItem(int amount, int itemIndex, GameObject ItemType)
    {
        if (shopController != null)
            shopController.BuyItem(amount, itemIndex, ItemType);
    }

    void OnTriggerStay(Collider other)
    {
        if (interactionController != null)
            interactionController.OnTriggerStay(other);
    }

    void OnTriggerExit(Collider other)
    {
        if (interactionController != null)
            interactionController.OnTriggerExit(other);
    }

    void OnTriggerEnter(Collider other)
    {
        if (healthController != null)
            healthController.HandleEnemyTrigger(other);
    }

    public void ReStartGame()
    {
        if (startPoint != null)
            transform.position = startPoint.position;

        if (healthController != null)
            healthController.ResetHealth();

        level = 0;
        SetResource(PlayerResourceType.Money, 0);
        SetResource(PlayerResourceType.Ammo, 0);
        SetResource(PlayerResourceType.Grenade, 0);
        maxExp = 100;
        needExp = 0;
    }
}
