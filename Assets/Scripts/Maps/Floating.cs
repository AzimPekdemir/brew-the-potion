using UnityEngine;

// Schwebende Deko (Bücher im Turm): sanft auf und ab, langsam drehen.
public class Floating : MonoBehaviour
{
    public float height = 0.08f;
    public float speed = 1.3f;
    public float spin = 10f;

    Vector3 origin;
    float phase;

    void Awake()
    {
        origin = transform.position;
        phase = Random.value * 10f;
    }

    void Update()
    {
        transform.position = origin + Vector3.up * (Mathf.Sin(Time.time * speed + phase) * height);
        transform.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
    }
}
