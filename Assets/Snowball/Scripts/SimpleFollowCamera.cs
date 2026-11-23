using UnityEngine;

// Minimale Kamera, die dem Schneeball mit festem Abstand folgt.
public class SimpleFollowCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 2.5f, -5f);
    public float smoothing = 5f;

    void LateUpdate()
    {
        if (target == null) return;
        Vector3 wanted = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, wanted, smoothing * Time.deltaTime);
        transform.LookAt(target.position);
    }
}
