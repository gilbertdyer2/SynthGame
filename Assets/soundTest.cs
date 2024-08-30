using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class soundTest : MonoBehaviour
{
    

    // Synth fields
    public float fineDiff;
    public float fineDiffPerf;
    float Volume_Level = 50f;
    float Frequency = 750f;
    float minFreq = 50;
    float maxFreq = 1000;

    [SerializeField] private float TESTFreq = 500;
    [SerializeField] private float TESTOsc1Vol = 50;
    [SerializeField] private float TESTOsc2Vol = 50;
    [SerializeField] private string TESTOsc1Wave = "Sin";
    [SerializeField] private string TESTOsc2Wave = "Saw";
    [SerializeField] private float TESTFine1 = 7200;
    [SerializeField] private float TESTFine2 = 7200;
    [SerializeField] private float TESTPWM1 = 50;
    [SerializeField] private float TESTPWM2 = 50;
    [SerializeField] private float TEST_FM = 50;

    // Public synth access, initialize synth based on default vals
    public Synth equippedSynth = new Synth(500, 50, 50, 
                                    "Sin", "Saw", 7200, 7200, 
                                    50, 50, 50);
    public bool synthEquipped = true;

    // Projectile Fields
    public Transform projectileSpawnPoint;
    public float projectileSpeed = 10;
    public GameObject projectilePrefab;

    void Start()
    {
        SetVolume(Volume_Level);
        SetFreq(Frequency);
    }

    
    void Update()
    {      
        // SYNTH DEBUG TEST
        if (Input.GetKeyDown(KeyCode.F)) {
            equippedSynth = new Synth(TESTFreq, TESTOsc1Vol, TESTOsc2Vol, 
                                    TESTOsc1Wave, TESTOsc2Wave, TESTFine1, TESTFine2, 
                                    TESTPWM1, TESTPWM2, TEST_FM);
            equippedSynth.equip();
        }

        // Random synth
        if (Input.GetKeyDown(KeyCode.G)) {
            string[] waveforms = {"Sin", "Tri", "Square", "Saw"};
            //TESTFreq = UnityEngine.Random.Range(50f,1000f);
            TESTFreq = 450;
            TESTOsc1Vol = 50;
            TESTOsc2Vol = 50;
            TESTOsc1Wave = waveforms[UnityEngine.Random.Range(0,3)];
            TESTOsc2Wave = waveforms[UnityEngine.Random.Range(0,3)];
            TESTFine1 = UnityEngine.Random.Range(3600f,10800f);
            TESTFine2 = UnityEngine.Random.Range(3600f,10800f);
            TESTPWM1 = UnityEngine.Random.Range(0f,100f);
            TESTPWM2 = UnityEngine.Random.Range(0f,100f);
            TEST_FM = UnityEngine.Random.Range(0f,100f);
            equippedSynth = new Synth(TESTFreq, TESTOsc1Vol, TESTOsc2Vol, 
                                    TESTOsc1Wave, TESTOsc2Wave, TESTFine1, TESTFine2, 
                                    TESTPWM1, TESTPWM2, TEST_FM);
            equippedSynth.equip();
            
            // Debug - display fine values, diff between fines according to 12-tone scale
            fineDiff = Math.Abs(TESTFine1 - TESTFine2);
            fineDiffPerf = fineDiff % 1200;
        }

        // Icicle shoot test
        if (Input.GetKeyDown(KeyCode.Space)) {
            AkSoundEngine.PostEvent("Icicle_Shoot", gameObject);
            Debug.Log("Icicle_Shoot");
        }

        // Shooting controls
        if (Input.GetKeyDown(KeyCode.Mouse0) && !Input.GetKey(KeyCode.Tab)) {
            if (!synthEquipped)
                return;
                
            // Stop current sound, then play new
            AkSoundEngine.PostEvent("Synth_Stop", gameObject);
            AkSoundEngine.PostEvent("Synth_Play", gameObject);

            shootProjectile(equippedSynth);
        }
        // Tool to stop synth sound
        else if (Input.GetKeyDown(KeyCode.P)) {
            AkSoundEngine.PostEvent("Synth_Stop", gameObject);
            Debug.Log("Synth_Stop");
        }

        // Loops sounds debug
        if (Input.GetKeyDown(KeyCode.V)) {
            InvokeRepeating("PlayLoop", 0.5f, 1);
        }
        if (Input.GetKeyDown(KeyCode.B)) {
            CancelInvoke();
        }

    }

    // Debug to play synth sound every second
    void PlayLoop() {
        AkSoundEngine.PostEvent("Synth_Stop", gameObject);
        AkSoundEngine.PostEvent("Synth_Play", gameObject);
        shootProjectile(equippedSynth);
    }

    // Public Setter Functions
    // - Must have 1+ parameter to interact with buttons
    public void SetVolume(float value) {
        if (value >= 0 && value <= 100 ) {
            //equippedSynth.Volume = value;
            AkSoundEngine.SetRTPCValue("Synth_VolumeRTCP", value);
            AkSoundEngine.SetRTPCValue("Projectile_VolumeRTCP", value);
            
            Debug.Log("Synth_Volume set to:" + value);
        }
    }

    public void SetFreq(float value) {
        if (value >= minFreq && value <= maxFreq ) {
            equippedSynth.Synth_Freq = value;
            AkSoundEngine.SetRTPCValue("Synth_FreqRTCP", value);
            AkSoundEngine.SetRTPCValue("Projectile_FreqRTCP", value);

            Debug.Log("Synth_Freq set to: " + value);
        }
    }
    

    private void shootProjectile(Synth passSynth) {
        Vector3 mousePosition = Input.mousePosition;
        mousePosition = Camera.main.ScreenToWorldPoint(mousePosition);

        Vector2 direction = new Vector2(mousePosition.x - transform.position.x, mousePosition.y - transform.position.y);
        transform.up = direction;
        //Debug.Log("trPos: " + transform.position + " prsPos: " + projectileSpawnPoint.position);
        var projectile = Instantiate(projectilePrefab, projectileSpawnPoint.position, projectileSpawnPoint.rotation);

        // Pass synth & Damage calculations
        projectile.GetComponent<Projectile>().projectileSynth = passSynth;
        projectile.GetComponent<Projectile>().damage = passSynth.calcDamage();
        projectile.GetComponent<Rigidbody2D>().velocity = projectileSpawnPoint.up * projectileSpeed;

        // after setting values, fire
        projectile.GetComponent<Projectile>().Initialize();
    }
    
}
