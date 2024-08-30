using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class WaveformMasterControl : MonoBehaviour
{
    /*
    Waveform master control:
    - Makes sure only 1 button is active at a time
    - Buttons call update function when pressed to update state of other buttons

    - OnPointerDown (Direct calls to Synth) handled by button 
    - For now, only controls visual state
    */
    public GameObject sawButton;
    public GameObject squareButton;
    public GameObject triButton;
    public GameObject sinButton;
    
    private ButtonInteraction saw;
    private ButtonInteraction square;
    private ButtonInteraction tri;
    private ButtonInteraction sin;
    public ButtonInteraction currentWave;

    [SerializeField] private int oscillator; // osc# to control, 1 or 2
    
    void Start()
    {
        saw = sawButton.GetComponent<ButtonInteraction>();
        square = squareButton.GetComponent<ButtonInteraction>();
        tri = triButton.GetComponent<ButtonInteraction>();
        sin = sinButton.GetComponent<ButtonInteraction>();


    }

    // Called when a button is SetActive/clicked
    public void UpdateState(GameObject obj) {
        // Disable currently active button
        if (obj.GetComponent<ButtonInteraction>() == currentWave) 
            return;

        currentWave.SetInactive();

        // Update the current activated button
        currentWave = obj.GetComponent<ButtonInteraction>();
    }
    
}
