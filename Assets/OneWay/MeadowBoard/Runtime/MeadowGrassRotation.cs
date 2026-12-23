using UnityEngine;

namespace OneWay.Meadow
{
    [DisallowMultipleComponent]
    public sealed class MeadowGrassRotation : MonoBehaviour
    {
        public float Angle => transform.localEulerAngles.y;

        public void RotateByDegrees(float degrees)
        {
            transform.Rotate(Vector3.up, degrees, Space.Self);
        }

        public void SetAngle(float degrees)
        {
            transform.localRotation = Quaternion.Euler(0f, degrees, 0f);
        }
    }
}

