using UnityEngine;


[ExecuteAlways]
public class DissolveController : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float dissolve;

    void OnValidate() { 
        SetDissolveValue(); 
    }

    void Update() { 
        SetDissolveValue(); 
    }

    void SetDissolveValue()
    {
        foreach (var renderer in GetComponentsInChildren<Renderer>())
            renderer.sharedMaterial.SetFloat("_Dissolve", dissolve);
    }
}