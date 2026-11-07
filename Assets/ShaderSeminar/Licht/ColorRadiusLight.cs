using UnityEngine;


[ExecuteAlways]
public class ColorRadiusLight : MonoBehaviour
{
    [Min(0f)] public float radius = 6f;      
    [Min(0.01f)] public float softness = 4f; 

    static readonly int LightPositionId = Shader.PropertyToID("_ColorLightPosition");
    static readonly int RadiusId = Shader.PropertyToID("_ColorRadius");
    static readonly int SoftnessId = Shader.PropertyToID("_ColorSoftness");

    void OnEnable() => Apply();
    void OnValidate() => Apply();
    void Update() => Apply();

    void Apply()
    {
        Shader.SetGlobalVector(LightPositionId, transform.position);
        Shader.SetGlobalFloat(RadiusId, radius);
        Shader.SetGlobalFloat(SoftnessId, softness);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, radius);
        Gizmos.color = new Color(1f, 0.6f, 0f);
        Gizmos.DrawWireSphere(transform.position, radius + softness);
    }
}
