using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed;
    public float sprintMultiplier;
    public Rigidbody2D rb2d;
    private Vector2 moveInput;

    private bool isSprinting;


    
    void Start() 
    {
        sprintMultiplier = 1;
    }

    // Update is called once per frame
    void Update()
    {
        // Basic Movement
        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");

        moveInput.Normalize();
        if (Input.GetKeyDown(KeyCode.LeftShift)) {
            isSprinting = true;
            sprintMultiplier = 2;
        }
        else if (Input.GetKeyUp(KeyCode.LeftShift)) {
            isSprinting = false;
            sprintMultiplier = 1;
        }

        

        rb2d.velocity = moveInput * moveSpeed * sprintMultiplier; 
    }
}
