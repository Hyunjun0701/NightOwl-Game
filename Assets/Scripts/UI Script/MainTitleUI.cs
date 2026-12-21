using UnityEngine;

public class MainTitleUI : MonoBehaviour
{
    [SerializeField] GameObject inGamePanel;
    [SerializeField] GameObject mainPanel;
    [SerializeField] Player player;

    [SerializeField] GameObject[] onObject;
    private void Start()
    {
        Debug.Log("들어옴");

        Time.timeScale = 0f; // 시간을 멈춥니다.
        Cursor.lockState = CursorLockMode.None; // 마우스 커서를 화면 중앙에서 해제합니다.
        Cursor.visible = true; // 마우스를 보이게 설정합니다.
        if (inGamePanel != null)
            inGamePanel.SetActive(false);
    }

    public void OnClickStartButton()
    {
        Debug.Log("들어옴");
        Time.timeScale = 1f; // 시간을 정상 속도로 돌립니다.
        Cursor.lockState = CursorLockMode.Locked; // 마우스 커서를 화면 중앙에 고정합니다.
        Cursor.visible = false; // 마우스를 숨깁니다.
        if (mainPanel != null)
            mainPanel.SetActive(false);

        if (inGamePanel != null)
            inGamePanel.SetActive(true);

        foreach (GameObject obj in onObject)
        {
            if (obj != null)
                obj.SetActive(true);
        }
    }

    public void OffPanel()
    {
        foreach (GameObject obj in onObject)
        {
            if (obj != null)
                obj.SetActive(false);
        }
    }
}
