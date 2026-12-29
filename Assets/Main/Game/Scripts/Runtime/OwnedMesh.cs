using UnityEngine;

namespace Game.Runtime
{
    /// <summary>Frees a generated mesh together with its object.</summary>
    public sealed class OwnedMesh : MonoBehaviour
    {
        private void OnDestroy()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
        }
    }
}
