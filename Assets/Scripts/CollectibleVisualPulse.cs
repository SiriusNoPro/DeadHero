using UnityEngine;

public class CollectibleVisualPulse : MonoBehaviour
{
    [SerializeField] private float pulseAmplitude = 0.12f;
    [SerializeField] private float pulseSpeed = 3.2f;
    [SerializeField] private float bobAmplitude = 0.08f;
    [SerializeField] private float bobSpeed = 2.4f;

    private Vector3 baseScale;
    private Vector3 baseLocalPosition;
    private float phase;

    void OnEnable()
    {
        baseScale = transform.localScale;
        baseLocalPosition = transform.localPosition;
        phase = Random.Range(0f, 6.28f);
    }

    void Update()
    {
        float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed + phase) * pulseAmplitude;
        float bob = Mathf.Sin(Time.time * bobSpeed + phase) * bobAmplitude;
        transform.localScale = baseScale * pulse;
        transform.localPosition = baseLocalPosition + new Vector3(0f, bob, 0f);
    }
}
