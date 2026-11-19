using UnityEngine;

namespace Snowrail.TrainVisuals
{
    /// <summary>Keeps the moving consist framed in the standalone train scene.</summary>
    public sealed class TrainOverviewCamera : MonoBehaviour
    {
        [SerializeField] private TrainFollower _train;
        [SerializeField] private Vector3 _offset = new Vector3(22f, 19f, -28f);

        public void Configure(TrainFollower train) => _train = train;

        private void LateUpdate()
        {
            if (_train == null) return;
            Vector3 target = _train.Center + Vector3.up * 1.7f;
            transform.SetPositionAndRotation(target + _offset,
                Quaternion.LookRotation(-_offset, Vector3.up));
        }
    }
}
