using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ButtonInteraction : MonoBehaviour, IPointerDownHandler
{
    // Synth refs
    public GameObject gunSound;
    private soundTest synth_script;
    private Synth equippedSynth;

    // Waveform Master refs, if button is active these will be initialized to values
    [SerializeField] private bool isWaveformButton;
    public GameObject waveformSelect;
    private WaveformMasterControl waveformMasterControl;

    [SerializeField] private int oscillator; // which osc to call, 1 or 2
    [SerializeField] private string RTPCParam;
    [SerializeField] private float value; // 0-Sin, 25-Tri, 50-Square, 75-Saw
    private bool isPressed;
    [SerializeField] private Sprite pressed;
    [SerializeField] private Sprite unpressed;

    void Start()
    {
        // Set default img
        GetComponent<Image>().sprite = unpressed;
        // Init synth
        synth_script = gunSound.GetComponent<soundTest>();
        equippedSynth = synth_script.equippedSynth;
        
        isPressed = false;
        // Get master control for button update calls
        if (isWaveformButton) {
            waveformMasterControl = waveformSelect.GetComponent<WaveformMasterControl>();
            if (IsActiveWaveform()) {
                waveformMasterControl.currentWave = gameObject.GetComponent<ButtonInteraction>();
                SetActive();
            }
                
        }
            
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        SetActive();
    }

    public void SetActive() {
        if (isPressed) 
            return;

        isPressed = true;
        equippedSynth.SetRTPCValue(RTPCParam, value);
        
        // Waveform update call to disable other waveform buttons
        if (isWaveformButton) 
            waveformMasterControl.UpdateState(gameObject);

        // Update sprite
        GetComponent<Image>().sprite = pressed;
    }

    public void SetInactive() {
        if (!isPressed)
            return;
        isPressed = false;
        // Update sprite
        GetComponent<Image>().sprite = unpressed;
    }

    

    // For waveform defaults
    // default setup for returning if button is active, move to control by waveform master
    public bool IsActiveWaveform() {
        float initialWaveform = 0;
        
        switch (oscillator) {
            case 1:
                initialWaveform = equippedSynth.Osc1_Waveform;
                break;
            case 2: 
                initialWaveform = equippedSynth.Osc2_Waveform;
                break;
            default:
                Debug.Log("ERROR:" + gameObject.name + "->Synth->isActiveWaveform: Oscillator # was invalid (" + oscillator + ")");
                break;
        }

        // Then set isPressed T/F based on val
        if (initialWaveform == value) {
            return true;
        }
        else {
            return false;
        }
    }
}
