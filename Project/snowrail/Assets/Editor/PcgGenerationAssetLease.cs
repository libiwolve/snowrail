using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // AssetDatabase refresh/scene replacement may unload assets held only on the execution stack.
    internal sealed class PcgGenerationAssetLease : IDisposable
    {
        static readonly List<UnityEngine.Object> retained = new List<UnityEngine.Object>();
        UnityEngine.Object asset;
        public PcgGenerationAssetLease(UnityEngine.Object source)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            asset = source; retained.Add(source);
        }
        public void Dispose()
        {
            if (ReferenceEquals(asset, null)) return;
            retained.Remove(asset); asset = null;
        }
    }
}
