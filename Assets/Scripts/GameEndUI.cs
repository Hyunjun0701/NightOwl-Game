using TMPro;
using UnityEngine;

public class GameEndUI : MonoBehaviour
{
    [SerializeField] GameObject gameStartPanel;
    [SerializeField] GameObject gameEndPanel;
    [SerializeField] TextMeshProUGUI gameEndText;
    [SerializeField] TextMeshProUGUI playTimeText;

    public void OnPanel(string endText, int playTime)
    {
        if (gameEndPanel != null && gameEndPanel.activeSelf == true)
            return;

        Debug.Log("들");
        string min = (playTime / 60).ToString();
        if (int.Parse(min) < 10) min = "0" + min;
        string sec = (playTime % 60).ToString();
        if(int.Parse(sec) < 10) sec = "0" + sec;
        if (playTimeText != null)
            playTimeText.text = $"총 소요 시간 : {min}분 {sec}초";

        if (gameEndText != null)
        {
            gameEndText.text = endText;
            gameEndText.color = Color.red;
        }

        if (gameEndPanel != null)
            gameEndPanel.SetActive(true);

        Time.timeScale = 0f; // 시간을 멈춥니다.
        Cursor.lockState = CursorLockMode.None; // 마우스 커서를 화면 중앙에서 해제합니다.
        Cursor.visible = true; // 마우스를 보이게 설정합니다.
    }

    public void OnClickLobby()
    {
        if (gameStartPanel != null)
        {
            gameStartPanel.SetActive(true);
            if (gameStartPanel.TryGetComponent(out MainTitleUI mainTitleUI))
                mainTitleUI.OffPanel();
        }

        if (gameEndPanel != null)
            gameEndPanel.SetActive(false);
    }

}
