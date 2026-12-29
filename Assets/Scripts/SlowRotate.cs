using UnityEngine;

public class SlowRotate : MonoBehaviour
{
    [SerializeField] private float rotationSpeed = 12f;

    void Update()
    {
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
    }
}