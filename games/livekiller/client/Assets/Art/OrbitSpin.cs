using UnityEngine;

public sealed class OrbitSpin : MonoBehaviour
{
    public float speed;
    void Update() => transform.Rotate(Vector3.forward,speed*Time.deltaTime);
}
