using UnityEngine;
using UnityEngine.InputSystem;

namespace VfxSeminar
{
    // Kugel im Game View mit der linken Maustaste greifen und durch das Feuer ziehen.
    // Die Position kommt per VFX Property Binder (Sphere Collider Binder) im Graph an.
    [RequireComponent(typeof(Collider))]
    public class ObstacleDrag : MonoBehaviour
    {
        Camera cam;
        Collider col;
        bool dragging;
        Vector3 grabOffset;

        void Awake()
        {
            cam = Camera.main;
            col = GetComponent<Collider>();
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || cam == null) return;

            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(Vector3.forward, new Vector3(0, 0, transform.position.z));

            if (mouse.leftButton.wasPressedThisFrame && col.Raycast(ray, out _, 100f))
            {
                dragging = true;
                if (plane.Raycast(ray, out float d)) grabOffset = transform.position - ray.GetPoint(d);
            }
            if (mouse.leftButton.wasReleasedThisFrame) dragging = false;

            if (dragging && plane.Raycast(ray, out float t))
                transform.position = ray.GetPoint(t) + grabOffset;
        }
    }
}
