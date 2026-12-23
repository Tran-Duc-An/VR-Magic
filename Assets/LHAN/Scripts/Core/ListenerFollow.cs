using UnityEngine;

namespace LHAN.Core
{
    /// <summary>The single AudioListener lives in Boot and follows the content scene's camera.</summary>
    public sealed class ListenerFollow : MonoBehaviour
    {
        private void LateUpdate()
        {
            var view = Camera.main;
            if (view != null) transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
        }
    }
}
