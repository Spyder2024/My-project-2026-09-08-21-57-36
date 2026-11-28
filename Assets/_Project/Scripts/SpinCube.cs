namespace TransformerXR;

using UnityEngine;

public class SpinCube : MonoBehaviour
{
    [SerializeField]
    private Vector3 rotationAxis = new Vector3(15f, 30f, 45f);

    private void Update()
    {
        transform.Rotate(rotationAxis * Time.deltaTime);
    }
}
