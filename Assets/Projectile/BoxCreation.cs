using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BoxCreation : MonoBehaviour
{
    public GameObject destructiblePrefab;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Mouse1)) {
            // Get mouseposition, create box
            Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            mousePosition.z = 0;
            var box = Instantiate(destructiblePrefab, mousePosition, Quaternion.identity);
            box.GetComponent<DestructibleObjectOLD>().UpdateText();
        }
    }
}
