using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class EventTextUI : MonoBehaviour
{
    [SerializeField] GameObject EventTextObj;
    [SerializeField] TextMeshProUGUI EventText;

    public void OnEventPanel(string Text)
    {
        EventText.text = Text;
        EventTextObj.SetActive(true);

        Invoke("OffPanel", 1f);
    }

    private void OffPanel()
    {
        EventTextObj.SetActive (false);
    }
}
