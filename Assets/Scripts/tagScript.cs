using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class tagScript : MonoBehaviour
{
    [SerializeField] GameObject enviromentObj;

    private void Start()
    {
        Transform[] enviromentChild = enviromentObj.GetComponentsInChildren<Transform>();

        foreach (Transform t in enviromentChild)
        {
            t.gameObject.tag = "Floor";
        }
    }
}
