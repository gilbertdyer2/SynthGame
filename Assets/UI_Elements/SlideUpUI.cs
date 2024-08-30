using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SlideUpUI : MonoBehaviour
{
    [SerializeField] private float UISpeed = 10;
    private Vector2 UIUpTarget;
    private Vector2 UIRestTarget;
    public RectTransform originalRef;
    // Start is called before the first frame update
    void Start()
    {
        UIRestTarget = originalRef.anchoredPosition;
        // Up target is positive (* -1 ) y coord
        UIUpTarget = new Vector2(originalRef.anchoredPosition.x, originalRef.anchoredPosition.y * - 1);
       
    }

    // Update is called once per frame
    void Update()
    {
        int UIHeight = 200;
        // Logic for UI sliding up
        if (Input.GetKey(KeyCode.Tab)) {
            float step = UISpeed * Time.deltaTime; 
            originalRef.anchoredPosition = Vector2.MoveTowards(originalRef.anchoredPosition, UIUpTarget, step);
        }
        // Whenever tab not held down, return to rest position
        else {
            float step = UISpeed * Time.deltaTime;
            originalRef.anchoredPosition = Vector3.MoveTowards(originalRef.anchoredPosition, UIRestTarget, step);
        }
    }
}
