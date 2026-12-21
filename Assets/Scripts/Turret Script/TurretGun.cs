using TMPro;
using UnityEngine;

public class TurretGun : MonoBehaviour
{
    // mainIndex 0은 기본 포탑, 1은 고급 포탑
    [SerializeField] int mainTurretIndex; // 저장된 turret값중 main값. 

    [SerializeField] GameObject turretGunLaserPoint; // turretgun에서 레이저를 쏠 게임오브젝트.
    [SerializeField] float turretGunRange; // turretgun 사거리

    [SerializeField] GameObject[] turrets; // 설치할수있는 turret에 대한 gameobject 배열 저장값.
    [SerializeField] GameObject[] turretHolograms;

    public int[] turretAmount; // 플레이어가 가지고있는 터렛의 개수. 0은 normalturret. 1은 ~~
    private RaycastHit hitInfo; // turretgun이 turretplane하고 부딪혔을때 충돌 정보를 얻어오는 변수

    [SerializeField] GameObject[] TurretImageObj; 

    [SerializeField] GameObject[] TurretTextObj;
    [SerializeField] string[] TurretTextMessage; // turrettextObj를 활성화할때 정할수있는 메시지.

    Camera mainCamera;
    LineRenderer laser;

    void Awake()
    {
        mainCamera = Camera.main;
        laser = GetOrCreateLineRenderer();
    }

    private void Update()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera == null)
            return;

        TurretGunInteraction();
    }

    void TurretGunInteraction()
    {
        if (laser == null)
            laser = GetOrCreateLineRenderer();

        if (Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out hitInfo, turretGunRange, ~GameLayers.WeaponHitIgnoreMask))
        {
            laser.startWidth = 0.05f; // 레이저의 시작 굵기를 설정합니다.
            laser.endWidth = 0.05f; // 레이저의 끝 굵기를 설정합니다

            if (hitInfo.collider.gameObject.layer == GameLayers.TurretPlace)
            {
                laser.SetPosition(0, turretGunLaserPoint.transform.position);
                laser.SetPosition(1, turretGunLaserPoint.transform.position + turretGunRange * mainCamera.transform.forward);
                laser.enabled = true;

                laser.material.color = Color.green;
            }
            else if (hitInfo.collider.gameObject.layer == GameLayers.Floor)
            {
                laser.SetPosition(0, turretGunLaserPoint.transform.position);
                laser.SetPosition(1, turretGunLaserPoint.transform.position + turretGunRange * mainCamera.transform.forward);
                laser.enabled = true;

                laser.material.color = Color.red;
            }
            else
            {

                laser.enabled = false;
            }
        }
        else
            laser.enabled = false;
    }
    private LineRenderer GetOrCreateLineRenderer()
    {
        LineRenderer laser = GetComponent<LineRenderer>();
        if (laser == null)
        {
            laser = gameObject.AddComponent<LineRenderer>();
            // 적절한 설정값을 설정합니다.
        }
        return laser;
    }

    public void EmplaceTurret()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera == null)
            return;

        if (Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out hitInfo, turretGunRange))
        {
            if (hitInfo.collider.gameObject.layer == GameLayers.TurretPlace)
            {
                if (turretAmount[mainTurretIndex] > 0)
                {
                    Debug.Log("포탑을 설치합니다");
                    turretAmount[mainTurretIndex]--;
                    TextMeshPro selectText = TurretTextObj[mainTurretIndex].GetComponent<TextMeshPro>();
                    selectText.text = TurretTextMessage[mainTurretIndex] + " " + $"{turretAmount[mainTurretIndex]}" + "개";
                    Instantiate(turrets[mainTurretIndex], hitInfo.collider.gameObject.transform.position, Quaternion.identity);
                }
                else
                {
                    Debug.Log($"보유중인 포탑이 부족합니다. 현재 보유중인 포탑의 수 : {turretAmount[mainTurretIndex]}");
                    return;
                }
            }
            else
                Debug.Log("설치할 수 없는 구역입니다.");
        }        
    }

    public void SwapType()
    {
        if ((mainTurretIndex + 1) == turrets.Length)
        {
            mainTurretIndex = 0;
        }
        else
            mainTurretIndex++;
        Debug.Log($"현재 mainIndex : {mainTurretIndex}");
        for(int i = 0; i < turrets.Length; i++)
        {
            if(mainTurretIndex == i)
            {
                TurretImageObj[i].SetActive(true);
                TurretTextObj[i].SetActive(true);
                TextMeshPro selectText = TurretTextObj[i].GetComponent<TextMeshPro>();
                selectText.text = TurretTextMessage[i] + " " + $"{turretAmount[i]}" + "개";
            }
            else
            {
                TurretImageObj[i].SetActive(false);
                TurretTextObj[i].SetActive(false);
            }
        }
    }

    public void BuyTurret(int index)
    {
        if (turretAmount == null || index < 0 || index >= turretAmount.Length)
            return;

        turretAmount[index]++;
        Debug.Log($"구입 완료! {turrets[index]} + 1");
        TextMeshPro selectText = TurretTextObj[index].GetComponent<TextMeshPro>();
        selectText.text = TurretTextMessage[index] + " " + $"{turretAmount[index]}" + "개";
    }
}
