using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    [RequireComponent(typeof(Camera))]
    public sealed class BoardFraming : MonoBehaviour
    {
        [Min(0)] public float minimumWidth;
        Camera view;
        float designSize;

        void Awake()
        {
            view = GetComponent<Camera>();
            designSize = view.orthographicSize;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (view.aspect > 0)
                view.orthographicSize = Mathf.Max(designSize, minimumWidth / (2 * view.aspect));
        }
    }
}
