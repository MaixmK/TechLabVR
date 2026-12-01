using UnityEngine;

public class PartAnimation : MonoBehaviour
{
    public float rotationSpeed = 75f;
    public float amplitude = 0.15f;
    public float frequency = 2f;
    private Vector3 start;

    void Start() { start = transform.localPosition; }

    void Update()
    {
        transform.Rotate(0, rotationSpeed * Time.deltaTime, 0, Space.Self);
        transform.localPosition = start + Vector3.up * (Mathf.Sin(Time.time * frequency) * amplitude);
    }
}
