using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class KnobTurn : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    // Add text val?
    //public Text valueText;
    public Slider slider;
    public Text valueText;
    public float knobValue;
    [SerializeField] private float turnSpeed = 5;
    
    [SerializeField] private string RTPCParam;
    [SerializeField] private float minValue;
    [SerializeField] private float maxValue;
    [SerializeField] private float defaultValue;
    // 0 = continuous (sound-only params). Gameplay params snap to this many evenly spaced values
    [SerializeField] private int notches = 0;

    private bool isDragging = false;
    // Unsnapped position, so small drags still add up to the next notch
    private float rawValue;
    private Vector2 initialPosition;

    // Synth pass-in, 
    public GameObject gunSound;
    private soundTest synth_script;
    private Synth equippedSynth;

    void Start()
    {
        // Init synth
        synth_script = gunSound.GetComponent<soundTest>();
        equippedSynth = synth_script.equippedSynth;
        // Set slider min, max
        slider.minValue = minValue;
        slider.maxValue = maxValue;
        rawValue = defaultValue;
        knobValue = Snap(defaultValue);
        slider.value = knobValue;
        // Set text
        if (valueText != null)
        {
            valueText.text = knobValue.ToString("F2");
        }
        // Set knob value based on default synth
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isDragging = true;
        initialPosition = eventData.position;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isDragging = false;
    }

    public void OnDrag(PointerEventData eventData) {
        // Add boolean condition for only dragging if UI is up 
        if (isDragging) {
            Vector2 currentPosition = eventData.position;
            float deltaY = currentPosition.y - initialPosition.y;

            //If shift is held, increment less
            if (Input.GetKey(KeyCode.LeftShift)) {
                deltaY *= 0.1f;
            }

            float deltaKnob = rawValue + deltaY * turnSpeed * Time.deltaTime * maxValue; 
            // Clamp within min-max to get num between 0 - 1, then multiply by max
            rawValue = Mathf.Clamp(deltaKnob, minValue, maxValue);
            knobValue = Snap(rawValue);
            slider.value = knobValue;
            
            // Call RTPC change
            // List:           FreqRTCP, FreqModMix,
            //                 Osc1_Volume, Osc2_Volume,
            //                 Osc1_Waveform, Osc2_Waveform,
            //                 Osc1_Fine, Osc2_Fine, 
            //                 Osc1_PWM, Osc2_PWM, 
            equippedSynth.SetRTPCValue(RTPCParam, knobValue);


            // Update initial position 
            initialPosition = currentPosition;
            // Update Text 
            if (valueText != null)
            {
                valueText.text = knobValue.ToString("F2");
            }
        }
    }

    float Snap(float value) {
        if (notches < 2)
            return value;
        float step = (maxValue - minValue) / (notches - 1);
        return minValue + Mathf.Round((value - minValue) / step) * step;
    }
}
