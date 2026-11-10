using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SnowRolling : MonoBehaviour
{
    [SerializeField] float rollingResistance = 1.5f;
    Rigidbody rb;
    bool onSnow;

    void Awake() => rb = GetComponent<Rigidbody>();

    void OnCollisionStay(Collision c) {
        if (c.collider.CompareTag("Snow")) onSnow = true;
    }

    void FixedUpdate() {
        if (onSnow) 
            rb.AddForce(-rb.linearVelocity * rollingResistance, ForceMode.Acceleration);
        onSnow = false;
    }

}
