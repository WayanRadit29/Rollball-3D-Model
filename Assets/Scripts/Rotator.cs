using UnityEngine;

public sealed class Rotator : MonoBehaviour
{
    [SerializeField] private Vector3 degreesPerSecond = new Vector3(15f, 30f, 45f);

    private void Update()
    {
        transform.Rotate(degreesPerSecond * Time.deltaTime);
    }
}
