using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class DestructibleObjectOLD : MonoBehaviour
{
    public float life = 300;
    public int hitCount = 0;
    public GameObject textObj;
    private TextMeshPro text;

    void OnCollisionEnter2D(Collision2D collision) {
        Projectile projectileScript = collision.gameObject.GetComponent<Projectile>();
        if (projectileScript == null) {
            Debug.Log("ERROR: projectileScript null");
            return;
        }
     
        float damage = projectileScript.damage;
        hitCount++;
        life -= damage;
        UpdateText();

        Debug.Log("Box Hit, life = " + life + "  HitCount = " + hitCount + " projDamage = " + damage);
        if (life <= 0) {
            Destroy(gameObject);
        }
    }

    public void UpdateText() {
        text = textObj.GetComponent<TextMeshPro>();
        textObj.transform.position = gameObject.transform.position;
        text.text = life.ToString();
    }
}
